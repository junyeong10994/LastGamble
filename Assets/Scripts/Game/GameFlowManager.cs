using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Presentation;
using LastGamble.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastGamble.Game
{
    /// <summary>게임 진행 상태 (CLAUDE.md 2장).</summary>
    public enum GameFlowState
    {
        Starting,
        Intro,
        Match,

        /// <summary>이긴 직후: 진 상대가 어둠 속으로 끌려가고 다음 상대가 앉는다.</summary>
        Transition,
        GameOver,
        Ending,
        Finished,
    }

    /// <summary>
    /// 게임 전체 흐름 (CLAUDE.md 2장): 인트로 → [승부: 플레이어 2] → [플레이어 3] → [플레이어 4] → [사신] → 엔딩 → 타이틀.
    /// 이기면 승리 문구·로비 없이 진 상대가 어둠 속으로 끌려가고 곧바로 다음 상대와 승부한다 (플레이테스트 피드백).
    /// 승부에서 지면 게임오버 → "다시 도전"으로 같은 상대와 처음부터 다시 한다.
    /// 캐릭터 소개는 타이틀 화면에서 본다 (이긴 상대는 SaveData에 기록되어 열린다).
    /// </summary>
    public sealed class GameFlowManager : MonoBehaviour
    {
        /// <summary>연전 순서.</summary>
        public static readonly OpponentId[] Gauntlet = { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper };

        private static readonly Color EndingTextColor = new Color(0.12f, 0.1f, 0.1f);

        [SerializeField] private MatchController matchController;
        [SerializeField] private BettingUI betting;
        [Tooltip("아이템 칸이 꽉 찼을 때 바꾸기/받지 않기 버튼")]
        [SerializeField] private ItemSwapUI itemSwap;
        [Tooltip("쇼다운에서 이겼을 때 장전 수(1~6발)·각성제 버튼")]
        [SerializeField] private FireUI fireUI;
        [SerializeField] private HUD hud;
        [SerializeField] private SubtitleUI subtitle;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private ChoicePanel choicePanel;
        [Tooltip("캐릭터 소개 (Assets/Data/Characters). 엔딩 뒤 주인공의 사연을 보여 줄 때 쓴다")]
        [SerializeField] private CharacterProfile[] profiles;
        [SerializeField] private TextAsset introText;
        [SerializeField] private TextAsset endingText;
        [SerializeField] private CameraDirector cameraDirector;
        [Tooltip("엔딩 마지막 정지 장면의 카메라 위치")]
        [SerializeField] private Transform endingAnchor;
        [SerializeField] private float endingFogDensity = 0.12f;
        [Tooltip("상대별 AI 성향 (Assets/Data/AI)")]
        [SerializeField] private AIProfile[] aiProfiles;
        [Tooltip("아이템 지급 확률·보유 한도 (Assets/Data/ItemConfig.asset)")]
        [SerializeField] private ItemConfigAsset itemConfig;
        [Tooltip("촛불 수·총알 지급량·레이즈 한도 (Assets/Data/RuleConfig.asset)")]
        [SerializeField] private RuleConfigAsset ruleConfig;
        [Tooltip("켜면 주인공도 AI가 대신 둔다 (테스트용)")]
        [SerializeField] private bool autoPlay;
        [Tooltip("AI 결정 근거(추정 승률)를 콘솔에 남긴다")]
        [SerializeField] private bool logAIDecisions = true;

        private readonly List<OpponentId> _defeated = new List<OpponentId>();
        private bool _auto;

        /// <summary>테스트에서 씬을 열기 전에 설정한다.</summary>
        public static TestOptions Test { get; set; }

        public MatchController MatchController => matchController;

        public GameFlowState State { get; private set; } = GameFlowState.Starting;

        public bool IsFinished => State == GameFlowState.Finished;

        /// <summary>이긴 상대 (캐릭터 소개 해금용).</summary>
        public IReadOnlyList<OpponentId> Defeated => _defeated;

        /// <summary>이번 실행의 랜덤 시드 (버그 재현용으로 로그에 남긴다).</summary>
        public int Seed { get; private set; }

        /// <summary>승부가 끝날 때마다 (상대, 결과).</summary>
        public event Action<OpponentId, MatchOutcome> MatchFinished;

        /// <summary>연출 단계 알림 (테스트 캡처용): IntroAwake, EndingStill.</summary>
        public event Action<string> FlowStep;

        private IEnumerator Start()
        {
            Seed = Test?.Seed ?? Environment.TickCount;
            var random = new GameRandom(Seed);
            Debug.Log("[GameFlow] 시드 " + Seed);

            _auto = autoPlay || (Test != null && Test.AutoPlay) || LaunchOptions.AutoPlay;
            SaveData.Enabled = Test == null && !LaunchOptions.AutoPlay; // 자동 진행은 실제 해금 기록을 건드리지 않는다
            if (Test != null && Test.Pace > 0f)
            {
                matchController.Pace = Test.Pace;
            }

            if (LaunchOptions.AutoPlay)
            {
                Time.timeScale = LaunchOptions.TimeScale;
            }

            matchController.PlayerDecider = _auto
                ? new AIBetDecider(null, random, new AIPersonality(0.35, 0.6, 0.1, 1, 1, true))
                : (IBetDecider)new HumanBetDecider(betting, itemSwap, fireUI);
            var opponentAI = new AIBetDecider(aiProfiles, random);
            if (logAIDecisions)
            {
                opponentAI.Decided += LogDecision;
                opponentAI.ItemChosen += (context, item, equity) =>
                    Debug.Log("[AI] " + OpponentInfo.ShortName(context.Opponent) + " 아이템 " + item.ToKoreanName() + " (승률 " + equity.ToString("0.00") + ", 촛불 " + context.MyCandles + ")");
                opponentAI.ShotChosen += (context, choice) =>
                    Debug.Log("[AI] " + OpponentInfo.ShortName(context.Opponent) + " 장전 " + choice + " (총알 " + context.Bullets + ", 상대 촛불 " + context.TargetCandles + ")");
            }

            matchController.OpponentDecider = opponentAI;
            matchController.ItemConfig = itemConfig != null ? itemConfig.ToConfig() : ItemConfig.Default;
            matchController.Rules = ruleConfig != null ? ruleConfig.ToConfig() : RuleConfig.Default;
            Debug.Log("[GameFlow] 규칙 " + matchController.Rules);

            hud.Clear();
            betting.Hide();
            choicePanel.Hide();
            fader.SetColor(Color.black);
            fader.SetAlpha(1f);

            int startIndex = Test != null ? Mathf.Max(0, Array.IndexOf(Gauntlet, Test.StartAt)) : 0;
            yield return Intro(Gauntlet[startIndex]);

            for (int i = startIndex; i < Gauntlet.Length; i++)
            {
                OpponentId opponent = Gauntlet[i];
                MatchOutcome outcome = MatchOutcome.InProgress;
                bool retrying = false;
                while (outcome != MatchOutcome.PlayerWon)
                {
                    State = GameFlowState.Match;
                    // 다시 도전할 때는 사신의 시작 대사를 생략한다 (플레이테스트 2차 의견)
                    yield return matchController.RunMatch(opponent, random, result => outcome = result, retrying);
                    MatchFinished?.Invoke(opponent, outcome);
                    if (outcome != MatchOutcome.PlayerWon)
                    {
                        bool retry = true;
                        yield return GameOver(opponent, choice => retry = choice);
                        if (!retry)
                        {
                            yield break;
                        }

                        retrying = true;
                    }
                }

                _defeated.Add(opponent);
                SaveData.MarkDefeated(opponent);
                if (i < Gauntlet.Length - 1)
                {
                    yield return NextOpponent(Gauntlet[i + 1]);
                }
            }

            yield return Ending();
        }

        // ------------------------------------------------------------------ 단계

        private IEnumerator Intro(OpponentId first)
        {
            State = GameFlowState.Intro;
            matchController.PrepareTable(first);
            hud.SetVisible(false);
            if (cameraDirector != null)
            {
                cameraDirector.PrepareWakeUp();
            }

            // 1. 검은 화면에 자막 몇 줄
            foreach (string line in StoryText.From(introText).GetAll("line"))
            {
                yield return subtitle.Say(line, 2.8f);
            }

            // 2. 테이블에서 눈을 뜬다: 화면이 밝아지며 고개가 천천히 들리고 조명이 켜진다
            StartCoroutine(fader.FadeTo(0f, 2.2f));
            if (cameraDirector != null)
            {
                yield return cameraDirector.WakeUp(3.4f);
            }
            else
            {
                yield return new WaitForSeconds(2.2f);
            }

            FlowStep?.Invoke("IntroAwake");

            // 3. 사신의 대사 → 곧바로 첫 승부
            yield return matchController.SayDealer(matchController.Lines.Get("intro_dealer", "살고 싶다면, 이기면 된다."), 3f);
            hud.SetVisible(true);
        }

        /// <summary>
        /// 이긴 직후 (플레이테스트 피드백): 승리 문구·사신 대사·로비 없이, 진 상대가 의자째 어둠 속으로 끌려가 사라진다.
        /// 조명이 깜빡이며 꺼진 사이에 테이블이 정리되고, 다음 상대가 어둠 속에서 다가와 앉으면 조명이 다시 켜진다.
        /// </summary>
        private IEnumerator NextOpponent(OpponentId next)
        {
            State = GameFlowState.Transition;
            yield return matchController.TakeDefeatedOpponent();
            FlowStep?.Invoke("OpponentTaken");

            if (cameraDirector != null)
            {
                yield return cameraDirector.FadeLamp(0.05f, 0.9f, true);
            }

            yield return matchController.BringOpponent(next);
            if (cameraDirector != null)
            {
                yield return cameraDirector.FadeLamp(1f, 1.2f, true);
            }
        }

        private IEnumerator GameOver(OpponentId opponent, Action<bool> onRetry)
        {
            // 쓰러져 암전된 화면 위로 사신의 목소리 (MatchController가 쓰러짐·암전까지 연출한다)
            State = GameFlowState.GameOver;
            yield return matchController.SayDealer(matchController.Lines.Get("player_lost_match", "여기까지다."), 2f);
            string body = "마지막 촛불이 꺼졌다.\n\n다시 도전하면 같은 상대와 처음부터 겨룬다.\n상대: " + OpponentInfo.DisplayName(opponent);
            int choice = 0;
            yield return choicePanel.Show("여기까지다.", body, new[] { "다시 도전", "타이틀로" }, index => choice = index, _auto ? 1.5f : -1f);
            if (choice == 1)
            {
                onRetry(false);
                PauseMenu.GoToTitle();
                yield break;
            }

            onRetry(true);
            fader.SetColor(Color.black);
            yield return fader.FadeTo(1f, 0.6f);
            if (cameraDirector != null)
            {
                cameraDirector.ReturnToSeat(); // 테이블 위로 쓰러졌던 시점을 자리로
            }

            matchController.PrepareTable(opponent);
            hud.SetVisible(true);
            yield return fader.FadeTo(0f, 0.8f);
        }

        private IEnumerator Ending()
        {
            State = GameFlowState.Ending;
            yield return matchController.SayDealer(matchController.Lines.Get("reaper_defeated", "…이기는군. 돌아가라."), 2.2f);

            // 1. 화면이 하얗게 번진다 (테이블의 소리가 멎고 병원 심전도 소리만 남는다)
            hud.SetVisible(false);
            if (matchController.Audio != null)
            {
                matchController.Audio.EnterHospital();
            }

            fader.SetColor(Color.white);
            yield return fader.FadeTo(1f, 2.5f);

            // 2~3. 자막: 병원 → 기억 → 절망 → 자신감
            StoryText story = StoryText.From(endingText);
            subtitle.SetTextColor(EndingTextColor);
            foreach (string line in story.GetAll("line"))
            {
                yield return subtitle.Say(line, 3.1f);
            }

            // 4. 다시 도박하러 걸어가는 뒷모습 (정지 장면) → 페이드 아웃
            yield return fader.ColorTo(Color.black, 2f);
            subtitle.SetTextColor(new Color(0.9f, 0.86f, 0.8f));
            if (cameraDirector != null && endingAnchor != null)
            {
                matchController.Table.DestroyCards();
                RenderSettings.fogDensity = endingFogDensity;
                cameraDirector.CutTo(endingAnchor);
                yield return fader.FadeTo(0f, 2.5f);
                FlowStep?.Invoke("EndingStill");
                yield return subtitle.Say(story.Get("final", "그는 다시 걸어 나갔다."), 3f);
                yield return new WaitForSeconds(1f);
                yield return fader.FadeTo(1f, 2.5f);
            }
            else
            {
                yield return subtitle.Say(story.Get("final", "그는 다시 걸어 나갔다."), 2.8f);
            }

            if (matchController.Audio != null)
            {
                matchController.Audio.StopAll();
            }

            // 주인공의 사연은 엔딩 후에 열린다 (CLAUDE.md 2장). 타이틀의 캐릭터 소개에서도 모두 열린다
            SaveData.MarkEndingSeen();
            CharacterProfile protagonist = FindProfile(CharacterId.Protagonist);
            if (protagonist != null)
            {
                yield return choicePanel.Show(protagonist.Title, protagonist.Story, new[] { "계속" }, null, _auto ? 1.5f : -1f);
            }

            yield return choicePanel.Show("Last Gamble", "끝까지 함께해 주셔서 고맙습니다.\n캐릭터 소개가 모두 열렸다.", new[] { "타이틀로" }, null, _auto ? 1f : -1f);
            State = GameFlowState.Finished;
            Debug.Log("[GameFlow] 엔딩 완료");

            if (LaunchOptions.AutoPlay && !Application.isEditor)
            {
                Application.Quit(0);
                yield break;
            }

            if (Test == null)
            {
                PauseMenu.GoToTitle();
            }
        }

        private CharacterProfile FindProfile(CharacterId id)
        {
            if (profiles == null)
            {
                return null;
            }

            foreach (CharacterProfile profile in profiles)
            {
                if (profile != null && profile.Id == id)
                {
                    return profile;
                }
            }

            return null;
        }

        private static void LogDecision(BetDecisionContext context, AIDecision decision)
        {
            Debug.Log("[AI] " + OpponentInfo.ShortName(context.Opponent) + " " + (context.BettingRoundIndex + 1) + "번째 베팅 · " + decision);
        }

        public sealed class TestOptions
        {
            public bool AutoPlay = true;
            public int? Seed;

            /// <summary>연출 대기 시간 배율 (0 이하면 기본값).</summary>
            public float Pace;

            /// <summary>연전을 이 상대부터 시작한다.</summary>
            public OpponentId StartAt = OpponentId.Player2;
        }
    }
}

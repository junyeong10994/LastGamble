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
    public enum GameFlowState
    {
        Starting,
        Intro,
        Match,

        Transition,
        GameOver,
        Ending,
        Finished,
    }

    public sealed class GameFlowManager : MonoBehaviour
    {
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

        public static TestOptions Test { get; set; }

        public MatchController MatchController => matchController;

        public GameFlowState State { get; private set; } = GameFlowState.Starting;

        public bool IsFinished => State == GameFlowState.Finished;

        public IReadOnlyList<OpponentId> Defeated => _defeated;

        public int Seed { get; private set; }

        public event Action<OpponentId, MatchOutcome> MatchFinished;

        public event Action<string> FlowStep;

        private IEnumerator Start()
        {
            Seed = Test?.Seed ?? LaunchOptions.Seed ?? Environment.TickCount;
            var random = new GameRandom(Seed);
            Debug.Log("[GameFlow] 시드 " + Seed);

            _auto = autoPlay || (Test != null && Test.AutoPlay) || LaunchOptions.AutoPlay;
            SaveData.Enabled = Test == null && !LaunchOptions.AutoPlay;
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

            int startIndex = Test != null ? Mathf.Max(0, Array.IndexOf(Gauntlet, Test.StartAt))
                : LaunchOptions.StartAt.HasValue ? Mathf.Max(0, Array.IndexOf(Gauntlet, LaunchOptions.StartAt.Value)) : 0;
            yield return Intro(Gauntlet[startIndex]);

            for (int i = startIndex; i < Gauntlet.Length; i++)
            {
                OpponentId opponent = Gauntlet[i];
                MatchOutcome outcome = MatchOutcome.InProgress;
                bool retrying = false;
                while (outcome != MatchOutcome.PlayerWon)
                {
                    State = GameFlowState.Match;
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


        private IEnumerator Intro(OpponentId first)
        {
            State = GameFlowState.Intro;
            matchController.PrepareTable(first);
            hud.SetVisible(false);
            if (cameraDirector != null)
            {
                cameraDirector.PrepareWakeUp();
            }

            foreach (string line in StoryText.From(introText).GetAll("line"))
            {
                yield return subtitle.Say(line, 2.8f);
            }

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

            yield return matchController.SayDealer(matchController.Lines.Get("intro_dealer", "살고 싶다면, 이기면 된다."), 3f);
            hud.SetVisible(true);
        }

        private IEnumerator NextOpponent(OpponentId next)
        {
            State = GameFlowState.Transition;
            AudioDirector audio = matchController.Audio;
            bool enteringReaper = next == OpponentId.Reaper;
            audio?.PlayMatchWin();
            if (enteringReaper)
            {
                audio?.BeginReaperTransition();
            }

            yield return matchController.TakeDefeatedOpponent(enteringReaper);
            FlowStep?.Invoke("OpponentTaken");

            if (cameraDirector != null)
            {
                yield return cameraDirector.FadeLamp(0.05f, 0.9f, true);
            }

            yield return matchController.BringOpponent(next);
            if (enteringReaper)
            {
                audio?.RevealReaper();
            }

            if (cameraDirector != null)
            {
                yield return cameraDirector.FadeLamp(1f, 1.2f, true);
            }

            if (enteringReaper)
            {
                audio?.CompleteReaperTransition();
            }
        }

        private IEnumerator GameOver(OpponentId opponent, Action<bool> onRetry)
        {
            State = GameFlowState.GameOver;
            matchController.Audio?.PlayMatchLose();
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
                cameraDirector.ReturnToSeat();
            }

            matchController.PrepareTable(opponent);
            hud.SetVisible(true);
            yield return fader.FadeTo(0f, 0.8f);
        }

        private IEnumerator Ending()
        {
            State = GameFlowState.Ending;
            yield return matchController.SayDealer(matchController.Lines.Get("reaper_defeated", "…이기는군. 돌아가라."), 2.2f);

            hud.SetVisible(false);
            if (matchController.Audio != null)
            {
                matchController.Audio.EnterHospital();
            }

            fader.SetColor(Color.white);
            yield return fader.FadeTo(1f, 2.5f);

            StoryText story = StoryText.From(endingText);
            subtitle.SetTextColor(EndingTextColor);
            foreach (string line in story.GetAll("line"))
            {
                yield return subtitle.Say(line, 3.1f);
            }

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

            SaveData.MarkEndingSeen();
            yield return choicePanel.Show("Last Gamble", "끝까지 함께해 주셔서 고맙습니다.", new[] { "타이틀로" }, null, _auto ? 1f : -1f);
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

        private static void LogDecision(BetDecisionContext context, AIDecision decision)
        {
            Debug.Log("[AI] " + OpponentInfo.ShortName(context.Opponent) + " " + (context.BettingRoundIndex + 1) + "번째 베팅 · " + decision);
        }

        public sealed class TestOptions
        {
            public bool AutoPlay = true;
            public int? Seed;

            public float Pace;

            public OpponentId StartAt = OpponentId.Player2;
        }
    }
}

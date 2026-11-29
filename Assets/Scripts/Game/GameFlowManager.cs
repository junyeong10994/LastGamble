using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.UI;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>게임 진행 상태 (CLAUDE.md 2장).</summary>
    public enum GameFlowState
    {
        Starting,
        Intro,
        Match,
        Lobby,
        GameOver,
        Ending,
        Finished,
    }

    /// <summary>
    /// 게임 전체 흐름 (CLAUDE.md 2장): 인트로 → [승부: 플레이어 2] → 로비 → [플레이어 3] → 로비 → [플레이어 4] → 로비 → [사신] → 엔딩.
    /// 승부에서 지면 게임오버 → "다시 도전"으로 같은 상대와 처음부터 다시 한다.
    /// </summary>
    public sealed class GameFlowManager : MonoBehaviour
    {
        /// <summary>연전 순서.</summary>
        public static readonly OpponentId[] Gauntlet = { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper };

        [SerializeField] private MatchController matchController;
        [SerializeField] private BettingUI betting;
        [SerializeField] private HUD hud;
        [SerializeField] private SubtitleUI subtitle;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private ChoicePanel choicePanel;
        [Tooltip("상대별 AI 성향 (Assets/Data/AI)")]
        [SerializeField] private AIProfile[] aiProfiles;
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

        private IEnumerator Start()
        {
            Seed = Test?.Seed ?? Environment.TickCount;
            var random = new GameRandom(Seed);
            Debug.Log("[GameFlow] 시드 " + Seed);

            _auto = autoPlay || (Test != null && Test.AutoPlay);
            if (Test != null && Test.Pace > 0f)
            {
                matchController.Pace = Test.Pace;
            }

            matchController.PlayerDecider = _auto
                ? new AIBetDecider(null, random, new AIPersonality(0.35, 0.6, 0.1))
                : (IBetDecider)new HumanBetDecider(betting);
            var opponentAI = new AIBetDecider(aiProfiles, random);
            if (logAIDecisions)
            {
                opponentAI.Decided += LogDecision;
            }

            matchController.OpponentDecider = opponentAI;

            hud.Clear();
            betting.Hide();
            choicePanel.Hide();
            fader.SetAlpha(1f);

            int startIndex = Test != null ? Array.IndexOf(Gauntlet, Test.StartAt) : 0;
            yield return Intro(Gauntlet[Mathf.Max(0, startIndex)]);

            for (int i = Mathf.Max(0, startIndex); i < Gauntlet.Length; i++)
            {
                OpponentId opponent = Gauntlet[i];
                MatchOutcome outcome = MatchOutcome.InProgress;
                while (outcome != MatchOutcome.PlayerWon)
                {
                    State = GameFlowState.Match;
                    yield return matchController.RunMatch(opponent, random, result => outcome = result);
                    MatchFinished?.Invoke(opponent, outcome);
                    if (outcome != MatchOutcome.PlayerWon)
                    {
                        yield return GameOver(opponent);
                    }
                }

                _defeated.Add(opponent);
                yield return subtitle.Say(matchController.Lines.Get("player_won_match", "운이 좋군. 다음은 어떨까."), 2.2f);
                if (i < Gauntlet.Length - 1)
                {
                    yield return Lobby(opponent, Gauntlet[i + 1]);
                }
            }

            yield return Ending();
            State = GameFlowState.Finished;
        }

        // ------------------------------------------------------------------ 단계

        private IEnumerator Intro(OpponentId first)
        {
            State = GameFlowState.Intro;
            matchController.PrepareTable(first);
            yield return fader.FadeTo(0f, 1.5f);
            yield return subtitle.Say(matchController.Lines.Get("intro_dealer", "살고 싶다면, 이기면 된다."), 2.4f);
        }

        private IEnumerator Lobby(OpponentId defeated, OpponentId next)
        {
            State = GameFlowState.Lobby;
            string body = OpponentInfo.DisplayName(defeated) + "의 촛불이 모두 꺼졌다.\n\n다음 상대: " + OpponentInfo.DisplayName(next);
            if (next == OpponentId.Reaper)
            {
                body += "\n사신전 규칙: 공용 카드는 두 번째 베팅이 끝난 뒤에 공개된다.";
            }

            yield return choicePanel.Show("살아남았다", body, new[] { "다음 승부" }, null, _auto ? 1.5f : -1f);
            yield return fader.FadeTo(1f, 0.6f);
            matchController.PrepareTable(next);
            yield return fader.FadeTo(0f, 0.8f);
        }

        private IEnumerator GameOver(OpponentId opponent)
        {
            State = GameFlowState.GameOver;
            yield return subtitle.Say(matchController.Lines.Get("player_lost_match", "여기까지다."), 2f);
            string body = "내 촛불이 모두 꺼졌다.\n\n다시 도전하면 같은 상대와 처음부터 겨룬다.\n상대: " + OpponentInfo.DisplayName(opponent);
            yield return choicePanel.Show("여기까지다.", body, new[] { "다시 도전" }, null, _auto ? 1.5f : -1f);
            yield return fader.FadeTo(1f, 0.6f);
            matchController.PrepareTable(opponent);
            yield return fader.FadeTo(0f, 0.8f);
        }

        private IEnumerator Ending()
        {
            State = GameFlowState.Ending;
            hud.SetVisible(false);
            fader.SetColor(Color.white);
            yield return fader.FadeTo(1f, 2.5f);
            yield return choicePanel.Show("Last Gamble", "사신의 촛불이 모두 꺼졌다.", new[] { "끝" }, null, _auto ? 1.5f : -1f);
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

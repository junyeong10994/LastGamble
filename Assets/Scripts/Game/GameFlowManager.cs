using System;
using System.Collections;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.UI;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 게임 전체 흐름 (CLAUDE.md 2장). P0-4 단계: 플레이어 2(AI)와의 한 승부를 처음부터 끝까지 진행한다.
    /// </summary>
    public sealed class GameFlowManager : MonoBehaviour
    {
        [SerializeField] private MatchController matchController;
        [SerializeField] private BettingUI betting;
        [SerializeField] private HUD hud;
        [SerializeField] private SubtitleUI subtitle;
        [SerializeField] private ScreenFader fader;
        [Tooltip("상대별 AI 성향 (Assets/Data/AI)")]
        [SerializeField] private AIProfile[] aiProfiles;
        [Tooltip("켜면 주인공도 AI가 대신 둔다 (테스트용)")]
        [SerializeField] private bool autoPlay;
        [Tooltip("AI 결정 근거(추정 승률)를 콘솔에 남긴다")]
        [SerializeField] private bool logAIDecisions = true;

        /// <summary>테스트에서 씬을 열기 전에 설정한다.</summary>
        public static TestOptions Test { get; set; }

        public MatchController MatchController => matchController;

        public bool IsFinished { get; private set; }

        public MatchOutcome? LastOutcome { get; private set; }

        /// <summary>이번 실행의 랜덤 시드 (버그 재현용으로 로그에 남긴다).</summary>
        public int Seed { get; private set; }

        private IEnumerator Start()
        {
            Seed = Test?.Seed ?? Environment.TickCount;
            var random = new GameRandom(Seed);
            Debug.Log("[GameFlow] 시드 " + Seed);

            bool auto = autoPlay || (Test != null && Test.AutoPlay);
            matchController.PlayerDecider = auto
                ? new AIBetDecider(null, random, new AIPersonality(0.35, 0.62, 0.1))
                : (IBetDecider)new HumanBetDecider(betting);
            var opponentAI = new AIBetDecider(aiProfiles, random);
            if (logAIDecisions)
            {
                opponentAI.Decided += LogDecision;
            }

            matchController.OpponentDecider = opponentAI;

            hud.Clear();
            betting.Hide();
            fader.SetAlpha(1f);
            matchController.PrepareTable(OpponentId.Player2);
            yield return fader.FadeTo(0f, 1.2f);

            yield return matchController.RunMatch(OpponentId.Player2, random, outcome => LastOutcome = outcome);
            string line = LastOutcome == MatchOutcome.PlayerWon
                ? matchController.Lines.Get("player_won_match", "운이 좋군. 다음은 어떨까.")
                : matchController.Lines.Get("player_lost_match", "여기까지다.");
            yield return subtitle.Say(line, 2.5f);
            IsFinished = true;
        }

        private static void LogDecision(BetDecisionContext context, AIDecision decision)
        {
            Debug.Log("[AI] " + OpponentInfo.ShortName(context.Opponent) + " " + (context.BettingRoundIndex + 1) + "번째 베팅 · " + decision);
        }

        public sealed class TestOptions
        {
            public bool AutoPlay = true;
            public int? Seed;
        }
    }
}

using System;
using System.Collections;
using LastGamble.Core;
using LastGamble.UI;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 게임 전체 흐름 (CLAUDE.md 2장). P0-3 단계: 플레이어 2와의 한 승부를 처음부터 끝까지 진행한다.
    /// </summary>
    public sealed class GameFlowManager : MonoBehaviour
    {
        [SerializeField] private MatchController matchController;
        [SerializeField] private BettingUI betting;
        [SerializeField] private HUD hud;
        [SerializeField] private SubtitleUI subtitle;
        [SerializeField] private ScreenFader fader;
        [Tooltip("켜면 주인공도 자동으로 둔다 (테스트용)")]
        [SerializeField] private bool autoPlay;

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
            matchController.PlayerDecider = auto ? new SimpleBetDecider(random, 0.2f, 0.4f) : (IBetDecider)new HumanBetDecider(betting);
            matchController.OpponentDecider = new SimpleBetDecider(random, 0.8f, 1.5f);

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

        public sealed class TestOptions
        {
            public bool AutoPlay = true;
            public int? Seed;
        }
    }
}

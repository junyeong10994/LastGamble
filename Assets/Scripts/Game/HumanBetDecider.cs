using System;
using System.Collections;
using LastGamble.UI;

namespace LastGamble.Game
{
    /// <summary>주인공: 베팅·아이템 버튼으로 결정한다.</summary>
    public sealed class HumanBetDecider : IBetDecider
    {
        private readonly BettingUI _ui;

        public HumanBetDecider(BettingUI ui)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        public IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided)
        {
            return _ui.WaitForChoice(context.LegalActions, context.FacingRaise, BuildPrompt(context), context.HeldItems, context.UsableItems, onDecided);
        }

        private static string BuildPrompt(BetDecisionContext context)
        {
            string round = context.BettingRoundIndex == 0 ? "첫 번째 베팅" : "두 번째 베팅";
            if (context.FacingRaise)
            {
                return round + " · 상대가 레이즈했다";
            }

            if (context.LegalActions.Count == 1)
            {
                return round + " · 촛불이 바닥나 체크만 할 수 있다";
            }

            return round + " · 당신의 차례";
        }
    }
}

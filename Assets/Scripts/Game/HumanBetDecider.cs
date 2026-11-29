using System;
using System.Collections;
using LastGamble.Core;
using LastGamble.UI;

namespace LastGamble.Game
{
    /// <summary>주인공: 베팅·아이템 버튼으로 결정한다. 아이템 칸이 꽉 찼을 때는 바꾸기/받지 않기, 이겼을 때는 장전 버튼.</summary>
    public sealed class HumanBetDecider : IBetDecider
    {
        private readonly BettingUI _ui;
        private readonly ItemSwapUI _swapUI;
        private readonly FireUI _fireUI;

        public HumanBetDecider(BettingUI ui, ItemSwapUI swapUI, FireUI fireUI)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _swapUI = swapUI;
            _fireUI = fireUI;
        }

        public IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided)
        {
            return _ui.WaitForChoice(context, BuildPrompt(context), onDecided);
        }

        public IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen)
        {
            if (_swapUI == null)
            {
                onChosen(null);
                return Empty();
            }

            return _swapUI.WaitForChoice(context.Incoming, context.Options, context.Held.Count, onChosen);
        }

        public IEnumerator ChooseShot(ShotContext context, Action<ShotChoice> onChosen)
        {
            if (_fireUI == null)
            {
                onChosen(new ShotChoice(context.MaxLoad, context.CanUseStimulant));
                return Empty();
            }

            if (context.IsFoldShot)
            {
                return _fireUI.WaitForFoldShot(context.MaxLoad, context.Bullets, context.TargetCandles, onChosen);
            }

            return _fireUI.WaitForChoice(context.MaxLoad, context.Bullets, context.CanUseStimulant, context.TargetCandles, onChosen);
        }

        private static IEnumerator Empty()
        {
            yield break;
        }

        private static string BuildPrompt(BetDecisionContext context)
        {
            string round = context.BettingRoundIndex == 0 ? "첫 번째 베팅" : "두 번째 베팅";
            string bullets = " · 내 총알 " + context.MyBullets + "발 · 판돈 " + context.PotBullets + "발";
            if (context.FacingRaise)
            {
                return round + " · 상대가 레이즈했다" + bullets;
            }

            return round + " · 당신의 차례" + bullets;
        }
    }
}

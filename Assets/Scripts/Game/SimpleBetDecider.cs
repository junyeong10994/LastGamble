using System;
using System.Collections;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 카드를 보지 않는 단순 결정 (테스트용). 대부분 체크/콜, 가끔 레이즈, 레이즈를 받으면 가끔 포기. 아이템은 쓰지 않고,
    /// 이기면 무작위 수를 장전한다.
    /// </summary>
    public sealed class SimpleBetDecider : IBetDecider
    {
        private readonly IRandom _random;
        private readonly float _minDelay;
        private readonly float _maxDelay;

        public SimpleBetDecider(IRandom random, float minDelay, float maxDelay)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _minDelay = minDelay;
            _maxDelay = maxDelay;
        }

        public IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided)
        {
            yield return Delay();
            double roll = _random.NextDouble();
            if (context.FacingRaise && context.IsLegal(BetAction.Fold) && roll < 0.2)
            {
                onDecided(TurnChoice.Bet(BetAction.Fold));
            }
            else if (!context.FacingRaise && context.IsLegal(BetAction.Raise) && roll < 0.25)
            {
                onDecided(TurnChoice.Bet(BetAction.Raise));
            }
            else
            {
                onDecided(TurnChoice.Bet(BetAction.CheckCall));
            }
        }

        public IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen)
        {
            onChosen(null); // 아이템은 쓰지 않으므로 받지 않는다
            yield break;
        }

        public IEnumerator ChooseShot(ShotContext context, Action<ShotChoice> onChosen)
        {
            yield return Delay();
            if (context.IsFoldShot && _random.Next(2) == 0)
            {
                onChosen(ShotChoice.Decline);
                yield break;
            }

            onChosen(new ShotChoice(1 + _random.Next(Mathf.Max(1, context.MaxLoad)), false));
        }

        private IEnumerator Delay()
        {
            float delay = _minDelay + (float)_random.NextDouble() * (_maxDelay - _minDelay);
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }
        }
    }
}

using System;
using System.Collections;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 카드를 보지 않는 단순 결정 (테스트·자동 진행용). 대부분 체크/콜, 가끔 레이즈, 레이즈를 받으면 가끔 포기.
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

        public IEnumerator Decide(BetDecisionContext context, Action<BetAction> onDecided)
        {
            float delay = _minDelay + (float)_random.NextDouble() * (_maxDelay - _minDelay);
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            double roll = _random.NextDouble();
            if (context.FacingRaise && context.IsLegal(BetAction.Fold) && roll < 0.2)
            {
                onDecided(BetAction.Fold);
            }
            else if (!context.FacingRaise && context.IsLegal(BetAction.Raise) && roll < 0.25)
            {
                onDecided(BetAction.Raise);
            }
            else
            {
                onDecided(BetAction.CheckCall);
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using UnityEngine;

namespace LastGamble.Game
{
    /// <summary>
    /// 상대 AI: 몬테카를로 추정 승률 + 성향 수치로 결정하고, 0.8~1.5초 생각하는 연출을 한다 (CLAUDE.md 5-1).
    /// 아이템은 행동 직전에 5-3 기준으로 쓴다. 담배로 엿본 카드는 승률 계산에 확정 정보로 반영한다.
    /// 결정 정보(BetDecisionContext)에는 주인공의 비공개 카드가 없으므로 반칙할 수 없다.
    /// </summary>
    public sealed class AIBetDecider : IBetDecider
    {
        private readonly IReadOnlyList<AIProfile> _profiles;
        private readonly IRandom _random;
        private readonly AIPersonality? _overridePersonality;

        /// <param name="profiles">상대별 성향 에셋. 상대에 맞는 것이 없으면 기획서 초기값을 쓴다.</param>
        public AIBetDecider(IReadOnlyList<AIProfile> profiles, IRandom random, AIPersonality? overridePersonality = null)
        {
            _profiles = profiles ?? Array.Empty<AIProfile>();
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _overridePersonality = overridePersonality;
        }

        /// <summary>베팅을 결정할 때마다 (밸런스 기록용).</summary>
        public event Action<BetDecisionContext, AIDecision> Decided;

        /// <summary>아이템을 쓰기로 했을 때 (상황, 아이템, 그때의 승률).</summary>
        public event Action<BetDecisionContext, ItemType, double> ItemChosen;

        public IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided)
        {
            AIProfile profile = Find(context.Opponent);
            AIPersonality personality = _overridePersonality ?? (profile != null ? profile.Personality : AIPersonality.Default(context.Opponent));
            int iterations = profile != null ? profile.Iterations : HandStrengthEstimator.DefaultIterations;
            float minThink = profile != null ? profile.MinThinkSeconds : AIProfile.DefaultMinThink;
            float maxThink = profile != null ? profile.MaxThinkSeconds : AIProfile.DefaultMaxThink;

            float started = Time.time;
            double equity = HandStrengthEstimator.Estimate(context.HoleCards, context.Community, context.PeekedCard, _random, iterations);

            TurnChoice choice;
            ItemType? item = context.ItemUsedThisHand ? null : AIBrain.ChooseItem(context.UsableItems, context.MyCandles, equity, personality, _random);
            if (item.HasValue)
            {
                ItemChosen?.Invoke(context, item.Value, equity);
                choice = TurnChoice.Use(item.Value);
            }
            else
            {
                AIDecision decision = AIBrain.Choose(equity, context.FacingRaise, context.LegalActions, personality, _random);
                Decided?.Invoke(context, decision);
                choice = TurnChoice.Bet(decision.Action);
            }

            float think = minThink + (float)_random.NextDouble() * Mathf.Max(0f, maxThink - minThink);
            if (context.ItemUsedThisHand)
            {
                think *= 0.5f; // 아이템을 쓴 직후에는 짧게
            }

            float remaining = think - (Time.time - started);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            onDecided(choice);
        }

        /// <summary>아이템 칸이 꽉 찼을 때 바꿀지 (AIBrain.ChooseSwap). 잠깐 생각하는 연출.</summary>
        public IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen)
        {
            ItemType? discard = AIBrain.ChooseSwap(context.Held, context.Options, context.Incoming, context.OwnedCandles, context.StartingCandles);
            yield return new WaitForSeconds(0.6f + (float)_random.NextDouble() * 0.6f);
            onChosen(discard);
        }

        private AIProfile Find(OpponentId opponent)
        {
            foreach (AIProfile profile in _profiles)
            {
                if (profile != null && profile.Opponent == opponent)
                {
                    return profile;
                }
            }

            return null;
        }
    }
}

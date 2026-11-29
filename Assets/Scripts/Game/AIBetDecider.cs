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

        /// <summary>마지막 결정 (디버그 표시·테스트용).</summary>
        public AIDecision LastDecision { get; private set; }

        /// <summary>결정할 때마다 (밸런스 기록용).</summary>
        public event Action<BetDecisionContext, AIDecision> Decided;

        /// <summary>담배로 엿본 주인공 카드 (P1 아이템). 없으면 null.</summary>
        public Card PeekedCard { get; set; }

        public IEnumerator Decide(BetDecisionContext context, Action<BetAction> onDecided)
        {
            AIProfile profile = Find(context.Opponent);
            AIPersonality personality = _overridePersonality ?? (profile != null ? profile.Personality : AIPersonality.Default(context.Opponent));
            int iterations = profile != null ? profile.Iterations : HandStrengthEstimator.DefaultIterations;
            float minThink = profile != null ? profile.MinThinkSeconds : 0.8f;
            float maxThink = profile != null ? profile.MaxThinkSeconds : 1.5f;

            float started = Time.time;
            AIDecision decision = AIBrain.Decide(context.HoleCards, context.Community, PeekedCard, context.FacingRaise, context.LegalActions, personality, _random, iterations);
            LastDecision = decision;
            Decided?.Invoke(context, decision);

            float think = minThink + (float)_random.NextDouble() * Mathf.Max(0f, maxThink - minThink);
            float remaining = think - (Time.time - started);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            onDecided(decision.Action);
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

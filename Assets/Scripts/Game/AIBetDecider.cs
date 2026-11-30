using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using UnityEngine;

namespace LastGamble.Game
{
    public sealed class AIBetDecider : IBetDecider
    {
        private readonly IReadOnlyList<AIProfile> _profiles;
        private readonly IRandom _random;
        private readonly AIPersonality? _overridePersonality;

        public AIBetDecider(IReadOnlyList<AIProfile> profiles, IRandom random, AIPersonality? overridePersonality = null)
        {
            _profiles = profiles ?? Array.Empty<AIProfile>();
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _overridePersonality = overridePersonality;
        }

        public event Action<BetDecisionContext, AIDecision> Decided;

        public event Action<BetDecisionContext, ItemType, double> ItemChosen;

        public event Action<ShotContext, ShotChoice> ShotChosen;

        public IEnumerator Decide(BetDecisionContext context, Action<TurnChoice> onDecided)
        {
            AIProfile profile = Find(context.Opponent);
            AIPersonality personality = GetPersonality(profile, context.Opponent);
            int iterations = profile != null ? profile.Iterations : HandStrengthEstimator.DefaultIterations;

            float started = Time.time;
            double equity = HandStrengthEstimator.Estimate(context.HoleCards, context.Community, context.PeekedCard, _random, iterations);

            TurnChoice choice;
            ItemType? item = AIBrain.ChooseItem(context.UsableItems, context.MyCandles, equity, personality, context.PeekedCard != null);
            if (item.HasValue)
            {
                ItemChosen?.Invoke(context, item.Value, equity);
                choice = TurnChoice.Use(item.Value);
            }
            else
            {
                AIDecision decision = AIBrain.Choose(equity, context.FacingRaise, context.LegalActions, personality, _random, context.PotBullets);
                Decided?.Invoke(context, decision);
                choice = TurnChoice.Bet(decision.Action);
            }

            yield return Think(profile, context.ItemUsedThisHand ? 0.5f : 1f, started);
            onDecided(choice);
        }

        public IEnumerator ChooseSwap(ItemSwapContext context, Action<ItemType?> onChosen)
        {
            ItemType? discard = AIBrain.ChooseSwap(context.Held, context.Options, context.Incoming, context.Candles, context.StartingCandles);
            yield return new WaitForSeconds(0.6f + (float)_random.NextDouble() * 0.6f);
            onChosen(discard);
        }

        public IEnumerator ChooseShot(ShotContext context, Action<ShotChoice> onChosen)
        {
            AIProfile profile = Find(context.Opponent);
            AIPersonality personality = GetPersonality(profile, context.Opponent);
            float started = Time.time;
            ShotChoice choice;
            if (context.IsFoldShot)
            {
                int foldLoad = AIBrain.ChooseFoldShot(context.Bullets, context.MaxLoad, context.TargetCandles, personality);
                choice = foldLoad > 0 ? new ShotChoice(foldLoad, false) : ShotChoice.Decline;
            }
            else
            {
                int load = Mathf.Clamp(AIBrain.ChooseLoad(context.Bullets, context.TargetCandles, personality, _random), 1, Mathf.Max(1, context.MaxLoad));
                choice = new ShotChoice(load, AIBrain.ChooseStimulant(load, context.CanUseStimulant, personality));
            }

            ShotChosen?.Invoke(context, choice);
            yield return Think(profile, 0.8f, started);
            onChosen(choice);
        }

        private AIPersonality GetPersonality(AIProfile profile, OpponentId opponent)
        {
            return _overridePersonality ?? (profile != null ? profile.Personality : AIPersonality.Default(opponent));
        }

        private IEnumerator Think(AIProfile profile, float scale, float started)
        {
            float minThink = profile != null ? profile.MinThinkSeconds : AIProfile.DefaultMinThink;
            float maxThink = profile != null ? profile.MaxThinkSeconds : AIProfile.DefaultMaxThink;
            float think = (minThink + (float)_random.NextDouble() * Mathf.Max(0f, maxThink - minThink)) * scale;
            float remaining = think - (Time.time - started);
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }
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

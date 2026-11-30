using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    public readonly struct AIPersonality
    {
        public const double DefaultPotFoldStep = 0.015;
        public const double DefaultPotFoldMax = 0.12;
        public const double DefaultReRaiseMargin = 0.10;
        public const int DefaultLighterMaxCandles = 2;
        public const int DefaultStimulantMinLoad = 3;

        public AIPersonality(
            double foldThreshold,
            double raiseThreshold,
            double bluffProbability,
            int reserveMin = 0,
            int reserveMax = 0,
            bool finishWhenTargetLow = false,
            double potFoldStep = DefaultPotFoldStep,
            double potFoldMax = DefaultPotFoldMax,
            double reRaiseMargin = DefaultReRaiseMargin,
            int lighterMaxCandles = DefaultLighterMaxCandles,
            int stimulantMinLoad = DefaultStimulantMinLoad)
        {
            FoldThreshold = foldThreshold;
            RaiseThreshold = raiseThreshold;
            BluffProbability = bluffProbability;
            ReserveMin = Math.Max(0, Math.Min(reserveMin, reserveMax));
            ReserveMax = Math.Max(0, Math.Max(reserveMin, reserveMax));
            FinishWhenTargetLow = finishWhenTargetLow;
            PotFoldStep = potFoldStep;
            PotFoldMax = potFoldMax;
            ReRaiseMargin = reRaiseMargin;
            LighterMaxCandles = lighterMaxCandles;
            StimulantMinLoad = stimulantMinLoad;
        }

        public double FoldThreshold { get; }

        public double RaiseThreshold { get; }

        public double BluffProbability { get; }

        public int ReserveMin { get; }

        public int ReserveMax { get; }

        public bool FinishWhenTargetLow { get; }

        public double PotFoldStep { get; }

        public double PotFoldMax { get; }

        public double ReRaiseMargin { get; }

        public int LighterMaxCandles { get; }

        public int StimulantMinLoad { get; }

        public static AIPersonality Default(OpponentId opponent)
        {
            switch (opponent)
            {
                case OpponentId.Player2:
                    return new AIPersonality(0.40, 0.75, 0.03, 2, 2, false);
                case OpponentId.Player3:
                    return new AIPersonality(0.25, 0.50, 0.30, 0, 0, true);
                case OpponentId.Player4:
                    return new AIPersonality(0.35, 0.65, 0.12, 1, 1, true);
                default:
                    return new AIPersonality(0.30, 0.60, 0.18, 0, 1, true);
            }
        }

        public override string ToString()
        {
            return "포기<" + FoldThreshold.ToString("0.00") + " 레이즈≥" + RaiseThreshold.ToString("0.00") + " 블러핑 " + BluffProbability.ToString("0.00")
                + " 남김 " + ReserveMin + "~" + ReserveMax + (FinishWhenTargetLow ? " 끝내기" : string.Empty);
        }
    }

    public readonly struct AIDecision
    {
        public AIDecision(BetAction action, double equity, bool isBluff)
        {
            Action = action;
            Equity = equity;
            IsBluff = isBluff;
        }

        public BetAction Action { get; }

        public double Equity { get; }

        public bool IsBluff { get; }

        public override string ToString()
        {
            return Action + " (승률 " + Equity.ToString("0.00") + (IsBluff ? ", 블러핑" : string.Empty) + ")";
        }
    }

    public static class AIBrain
    {
        public static AIDecision Decide(
            IReadOnlyList<Card> myHole,
            Card community,
            Card knownOpponentCard,
            bool facingRaise,
            IReadOnlyList<BetAction> legalActions,
            AIPersonality personality,
            IRandom random,
            int potBullets = 0,
            int iterations = HandStrengthEstimator.DefaultIterations)
        {
            double equity = HandStrengthEstimator.Estimate(myHole, community, knownOpponentCard, random, iterations);
            return Choose(equity, facingRaise, legalActions, personality, random, potBullets);
        }

        public static double FoldLine(AIPersonality personality, int potBullets)
        {
            double bonus = Math.Min(personality.PotFoldMax, Math.Max(0, potBullets) * personality.PotFoldStep);
            return personality.FoldThreshold + bonus;
        }

        public static AIDecision Choose(double equity, bool facingRaise, IReadOnlyList<BetAction> legalActions, AIPersonality personality, IRandom random, int potBullets = 0)
        {
            if (legalActions == null || legalActions.Count == 0)
            {
                throw new ArgumentException("가능한 행동이 없다.", nameof(legalActions));
            }

            bool canRaise = Contains(legalActions, BetAction.Raise);
            bool canFold = Contains(legalActions, BetAction.Fold);
            bool canCall = Contains(legalActions, BetAction.CheckCall);

            if (facingRaise)
            {
                if ((equity < FoldLine(personality, potBullets) || !canCall) && canFold)
                {
                    return new AIDecision(BetAction.Fold, equity, false);
                }

                if (canRaise && equity >= personality.RaiseThreshold + personality.ReRaiseMargin)
                {
                    return new AIDecision(BetAction.Raise, equity, false);
                }

                return new AIDecision(canCall ? BetAction.CheckCall : legalActions[0], equity, false);
            }

            if (canRaise && equity >= personality.RaiseThreshold)
            {
                return new AIDecision(BetAction.Raise, equity, false);
            }

            if (canRaise && equity < personality.FoldThreshold && random.NextDouble() < personality.BluffProbability)
            {
                return new AIDecision(BetAction.Raise, equity, true);
            }

            return new AIDecision(canCall ? BetAction.CheckCall : legalActions[0], equity, false);
        }


        public const double CigaretteMinEquity = 0.40;
        public const double CigaretteMaxEquity = 0.60;

        public static ItemType? ChooseItem(IReadOnlyList<ItemType> usable, int myCandles, double equity, AIPersonality personality, bool alreadyPeeked = false)
        {
            if (usable == null || usable.Count == 0)
            {
                return null;
            }

            if (ContainsItem(usable, ItemType.Lighter) && myCandles <= personality.LighterMaxCandles)
            {
                return ItemType.Lighter;
            }

            if (!alreadyPeeked && ContainsItem(usable, ItemType.Cigarette) && equity >= CigaretteMinEquity && equity <= CigaretteMaxEquity)
            {
                return ItemType.Cigarette;
            }

            return null;
        }

        public static int ChooseLoad(int bullets, int targetCandles, AIPersonality personality, IRandom random)
        {
            int max = Math.Min(Revolver.Chambers, bullets);
            if (max <= 1)
            {
                return Math.Max(0, max);
            }

            if (personality.FinishWhenTargetLow && targetCandles <= 1)
            {
                return max;
            }

            int reserve = personality.ReserveMin;
            if (personality.ReserveMax > personality.ReserveMin)
            {
                reserve += random.Next(personality.ReserveMax - personality.ReserveMin + 1);
            }

            return Math.Max(1, Math.Min(max, bullets - reserve));
        }

        public static int ChooseFoldShot(int bullets, int maxLoad, int targetCandles, AIPersonality personality)
        {
            int max = Math.Min(maxLoad, bullets);
            if (max <= 0)
            {
                return 0;
            }

            if (personality.FinishWhenTargetLow && targetCandles <= 1)
            {
                return max;
            }

            int load = Math.Min(max, bullets - personality.ReserveMin);
            return load >= 1 ? load : 0;
        }

        public static bool ChooseStimulant(int load, bool canUse, AIPersonality personality)
        {
            return canUse && load >= personality.StimulantMinLoad;
        }

        public static ItemType? ChooseSwap(IReadOnlyList<ItemType> held, IReadOnlyList<ItemType> options, ItemType incoming, int candles, int startingCandles)
        {
            if (options == null || options.Count == 0 || held == null)
            {
                return null;
            }

            int Count(ItemType kind)
            {
                int count = 0;
                for (int i = 0; i < held.Count; i++)
                {
                    if (held[i] == kind)
                    {
                        count++;
                    }
                }

                return count;
            }

            if (Count(incoming) == 0)
            {
                ItemType? most = null;
                int mostCount = 1;
                foreach (ItemType option in options)
                {
                    int count = Count(option);
                    if (count > mostCount)
                    {
                        most = option;
                        mostCount = count;
                    }
                }

                if (most.HasValue)
                {
                    return most;
                }
            }

            if (incoming == ItemType.Lighter && candles < startingCandles && Count(ItemType.Lighter) == 0)
            {
                return ContainsItem(options, ItemType.Cigarette) ? ItemType.Cigarette : options[0];
            }

            return null;
        }

        private static bool ContainsItem(IReadOnlyList<ItemType> list, ItemType item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Contains(IReadOnlyList<BetAction> list, BetAction action)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == action)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

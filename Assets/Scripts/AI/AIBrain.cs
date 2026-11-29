using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    /// <summary>상대 성향 수치 (CLAUDE.md 5-2). 플레이테스트로 조정한다.</summary>
    public readonly struct AIPersonality
    {
        public AIPersonality(double foldThreshold, double raiseThreshold, double bluffProbability, bool bacchusAsBluff = false)
        {
            FoldThreshold = foldThreshold;
            RaiseThreshold = raiseThreshold;
            BluffProbability = bluffProbability;
            BacchusAsBluff = bacchusAsBluff;
        }

        /// <summary>박카스를 블러핑 확률만큼 승률과 무관하게 쓰는지 (플레이어 3, CLAUDE.md 5-3).</summary>
        public bool BacchusAsBluff { get; }

        /// <summary>레이즈를 받았을 때 추정 승률이 이 값 미만이면 포기한다.</summary>
        public double FoldThreshold { get; }

        /// <summary>추정 승률이 이 값 이상이면 레이즈한다.</summary>
        public double RaiseThreshold { get; }

        /// <summary>승률이 포기 기준 미만이어도 이 확률로 레이즈한다 (블러핑).</summary>
        public double BluffProbability { get; }

        /// <summary>기획서 5-2의 초기값.</summary>
        public static AIPersonality Default(OpponentId opponent)
        {
            switch (opponent)
            {
                case OpponentId.Player2:
                    return new AIPersonality(0.40, 0.75, 0.03); // 신중함
                case OpponentId.Player3:
                    return new AIPersonality(0.25, 0.50, 0.30, true); // 공격적, 박카스도 블러핑에 씀
                case OpponentId.Player4:
                    return new AIPersonality(0.35, 0.65, 0.12); // 계산적
                default:
                    return new AIPersonality(0.30, 0.60, 0.18); // 사신
            }
        }

        public override string ToString()
        {
            return "포기<" + FoldThreshold.ToString("0.00") + " 레이즈≥" + RaiseThreshold.ToString("0.00") + " 블러핑 " + BluffProbability.ToString("0.00");
        }
    }

    /// <summary>AI의 결정과 그 근거 (로그·밸런스 기록용).</summary>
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

    /// <summary>
    /// 추정 승률과 성향 수치로 행동을 고른다 (CLAUDE.md 5-1, 5-2).
    /// <list type="bullet">
    /// <item>레이즈를 받았을 때: 승률 &lt; 포기 기준이면 포기, 아니면 콜</item>
    /// <item>레이즈를 받지 않았을 때: 승률 ≥ 레이즈 기준이면 레이즈, 승률 &lt; 포기 기준이면 블러핑 확률만큼 레이즈, 나머지는 체크</item>
    /// </list>
    /// 레이즈가 없는 상황에서의 포기는 공짜 체크보다 항상 손해이므로 하지 않는다 (DEVLOG 해석 메모 참고).
    /// </summary>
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
            int iterations = HandStrengthEstimator.DefaultIterations)
        {
            double equity = HandStrengthEstimator.Estimate(myHole, community, knownOpponentCard, random, iterations);
            return Choose(equity, facingRaise, legalActions, personality, random);
        }

        /// <summary>승률이 정해진 상태에서 행동만 고른다 (테스트용으로 분리).</summary>
        public static AIDecision Choose(double equity, bool facingRaise, IReadOnlyList<BetAction> legalActions, AIPersonality personality, IRandom random)
        {
            if (legalActions == null || legalActions.Count == 0)
            {
                throw new ArgumentException("가능한 행동이 없다.", nameof(legalActions));
            }

            bool canRaise = Contains(legalActions, BetAction.Raise);
            bool canFold = Contains(legalActions, BetAction.Fold);

            if (facingRaise)
            {
                if (equity < personality.FoldThreshold && canFold)
                {
                    return new AIDecision(BetAction.Fold, equity, false);
                }

                return new AIDecision(BetAction.CheckCall, equity, false);
            }

            if (canRaise && equity >= personality.RaiseThreshold)
            {
                return new AIDecision(BetAction.Raise, equity, false);
            }

            if (canRaise && equity < personality.FoldThreshold && random.NextDouble() < personality.BluffProbability)
            {
                return new AIDecision(BetAction.Raise, equity, true);
            }

            return new AIDecision(BetAction.CheckCall, equity, false);
        }

        /// <summary>담배를 쓰는 애매한 승률 구간 (CLAUDE.md 5-3).</summary>
        public const double CigaretteMinEquity = 0.40;
        public const double CigaretteMaxEquity = 0.60;

        /// <summary>박카스를 쓰는 승률 (CLAUDE.md 5-3).</summary>
        public const double BacchusMinEquity = 0.75;

        /// <summary>라이터를 쓰는 촛불 수 (이하).</summary>
        public const int LighterMaxCandles = 2;

        /// <summary>
        /// 아이템 사용 판단 (CLAUDE.md 5-3). 한 판에 하나, 행동 직전에만 호출한다.
        /// 라이터: 내 촛불이 2개 이하면 가장 먼저. 담배: 승률 0.40~0.60. 박카스: 승률 0.75 이상,
        /// 또는 BacchusAsBluff면 블러핑 확률만큼 승률과 무관하게.
        /// 그 밖에 라이터를 쓸 수 있으면 쓴다 (잃은 촛불을 되살릴 뿐 손해가 없으므로 아껴 둘 이유가 없다).
        /// </summary>
        /// <param name="usable">지금 쓸 수 있는 아이템 (라이터는 촛불이 처음 개수보다 적을 때만 들어 있다)</param>
        public static ItemType? ChooseItem(IReadOnlyList<ItemType> usable, int myCandles, double equity, AIPersonality personality, IRandom random)
        {
            if (usable == null || usable.Count == 0)
            {
                return null;
            }

            bool hasLighter = ContainsItem(usable, ItemType.Lighter);
            if (hasLighter && myCandles <= LighterMaxCandles)
            {
                return ItemType.Lighter;
            }

            if (ContainsItem(usable, ItemType.Cigarette) && equity >= CigaretteMinEquity && equity <= CigaretteMaxEquity)
            {
                return ItemType.Cigarette;
            }

            if (ContainsItem(usable, ItemType.Bacchus))
            {
                if (equity >= BacchusMinEquity)
                {
                    return ItemType.Bacchus;
                }

                if (personality.BacchusAsBluff && random.NextDouble() < personality.BluffProbability)
                {
                    return ItemType.Bacchus;
                }
            }

            return hasLighter ? ItemType.Lighter : (ItemType?)null;
        }

        /// <summary>
        /// 아이템 칸이 꽉 찼을 때 새 아이템과 바꿀지 (플레이테스트 후 추가). 버릴 아이템을 돌려주고, 받지 않으면 null.
        /// 1. 새 종류이고 같은 종류를 2개 이상 들고 있으면 → 가장 많이 겹치는 것을 버린다 (여러 종류를 고루 갖는다).
        /// 2. 다쳤는데(촛불이 처음보다 적은데) 라이터가 없을 때 라이터가 오면 → 담배, 없으면 박카스를 버린다.
        /// 3. 그 밖에는 받지 않는다.
        /// </summary>
        /// <param name="options">바꿀 수 있는 가진 아이템 종류 (ItemInventory.GetSwapOptions)</param>
        public static ItemType? ChooseSwap(IReadOnlyList<ItemType> held, IReadOnlyList<ItemType> options, ItemType incoming, int ownedCandles, int startingCandles)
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

            if (incoming == ItemType.Lighter && ownedCandles < startingCandles && Count(ItemType.Lighter) == 0)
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

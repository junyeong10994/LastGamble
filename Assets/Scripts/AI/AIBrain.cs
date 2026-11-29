using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    /// <summary>상대 성향 수치 (CLAUDE.md 5-2, 5-3). 플레이테스트로 조정한다.</summary>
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

        /// <summary>레이즈를 받았을 때 추정 승률이 이 값(+ 판돈 보정) 미만이면 포기한다.</summary>
        public double FoldThreshold { get; }

        /// <summary>추정 승률이 이 값 이상이면 레이즈한다.</summary>
        public double RaiseThreshold { get; }

        /// <summary>승률이 포기 기준 미만이어도 이 확률로 레이즈한다 (블러핑).</summary>
        public double BluffProbability { get; }

        /// <summary>이겨서 쏠 때 다음 베팅용으로 남길 총알의 최소·최대 (그 사이에서 무작위).</summary>
        public int ReserveMin { get; }

        public int ReserveMax { get; }

        /// <summary>상대 촛불이 1개면 남기지 않고 최대한 넣는다 (끝내기).</summary>
        public bool FinishWhenTargetLow { get; }

        /// <summary>판에 걸린 총알 1발당 포기 기준을 올리는 양 (걸린 총알이 많을수록 상대가 쏠 총알도 많다).</summary>
        public double PotFoldStep { get; }

        /// <summary>판돈 보정의 최대치.</summary>
        public double PotFoldMax { get; }

        /// <summary>레이즈를 받았을 때 승률 ≥ 레이즈 기준 + 이 값이면 리레이즈한다.</summary>
        public double ReRaiseMargin { get; }

        /// <summary>내 촛불이 이 수 이하일 때 라이터를 쓴다.</summary>
        public int LighterMaxCandles { get; }

        /// <summary>장전이 이 수 이상일 때 각성제를 쓴다.</summary>
        public int StimulantMinLoad { get; }

        /// <summary>
        /// 기획서 5-2의 초기값. 베팅 기준은 원래 표 그대로, 장전 성향은 총알 룰렛 변경 때 추가:
        /// 주부(신중) 2발 남김, 건달(공격) 최대한, 사업가(계산) 1발 남김 + 끝내기, 사신(섞음) 0~1발 남김 + 끝내기.
        /// </summary>
        public static AIPersonality Default(OpponentId opponent)
        {
            switch (opponent)
            {
                case OpponentId.Player2:
                    return new AIPersonality(0.40, 0.75, 0.03, 2, 2, false); // 신중함
                case OpponentId.Player3:
                    return new AIPersonality(0.25, 0.50, 0.30, 0, 0, true); // 공격적
                case OpponentId.Player4:
                    return new AIPersonality(0.35, 0.65, 0.12, 1, 1, true); // 계산적
                default:
                    return new AIPersonality(0.30, 0.60, 0.18, 0, 1, true); // 사신
            }
        }

        public override string ToString()
        {
            return "포기<" + FoldThreshold.ToString("0.00") + " 레이즈≥" + RaiseThreshold.ToString("0.00") + " 블러핑 " + BluffProbability.ToString("0.00")
                + " 남김 " + ReserveMin + "~" + ReserveMax + (FinishWhenTargetLow ? " 끝내기" : string.Empty);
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
    /// <item>레이즈를 받았을 때: 승률 &lt; 포기 기준 + 판돈 보정이면 포기, 승률 ≥ 레이즈 기준 + 0.10이면 리레이즈, 나머지는 콜</item>
    /// <item>레이즈를 받지 않았을 때: 승률 ≥ 레이즈 기준이면 레이즈, 승률 &lt; 포기 기준이면 블러핑 확률만큼 레이즈, 나머지는 체크</item>
    /// </list>
    /// 레이즈가 없는 상황에서는 포기하지 않는다 (포기해도 얻는 것이 없고, 다음 판 총알 지급만 줄어든다).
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
            int potBullets = 0,
            int iterations = HandStrengthEstimator.DefaultIterations)
        {
            double equity = HandStrengthEstimator.Estimate(myHole, community, knownOpponentCard, random, iterations);
            return Choose(equity, facingRaise, legalActions, personality, random, potBullets);
        }

        /// <summary>레이즈를 받았을 때의 포기 기준 = 성향의 포기 기준 + 판에 걸린 총알 × 1발당 보정 (최대치까지).</summary>
        public static double FoldLine(AIPersonality personality, int potBullets)
        {
            double bonus = Math.Min(personality.PotFoldMax, Math.Max(0, potBullets) * personality.PotFoldStep);
            return personality.FoldThreshold + bonus;
        }

        /// <summary>승률이 정해진 상태에서 행동만 고른다 (테스트용으로 분리).</summary>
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

        // ------------------------------------------------------------------ 아이템 (CLAUDE.md 5-3)

        /// <summary>담배를 쓰는 애매한 승률 구간.</summary>
        public const double CigaretteMinEquity = 0.40;
        public const double CigaretteMaxEquity = 0.60;

        /// <summary>
        /// 베팅 차례의 아이템 판단. 한 번에 하나를 고르고, 쓴 뒤 다시 부르면 다른 종류를 더 쓸 수 있다.
        /// 라이터: 내 촛불이 2개 이하(꺼진 촛불이 있어야 usable에 들어 있다). 담배: 승률 0.40~0.60이고 아직 엿본 카드가 없을 때.
        /// 각성제는 여기서 고르지 않는다 (발사 직전에 ChooseStimulant).
        /// </summary>
        /// <param name="usable">지금 쓸 수 있는 아이템</param>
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

        /// <summary>
        /// 이겨서 쏠 때 장전 수 (CLAUDE.md 5-2): 남길 총알(성향 범위에서 무작위)을 빼고 나머지, 최소 1발·최대 6발(가진 만큼).
        /// 끝내기 성향이면 상대 촛불이 1개일 때 남기지 않고 최대한 넣는다.
        /// </summary>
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

        /// <summary>
        /// 상대가 포기했을 때 쏠지 (최대 2발, CLAUDE.md 5-2): 남길 총알(성향의 최소치)을 빼고 넣을 수 있는 만큼 (최대 maxLoad발) 넣는다.
        /// 한 발도 못 넣으면 쏘지 않는다. 끝내기 성향이면 상대 촛불이 1개일 때 남기지 않고 최대한 넣는다.
        /// 쏘면 넣을 수, 안 쏘면 0을 돌려준다.
        /// </summary>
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

        /// <summary>각성제: 장전이 3발 이상일 때 쓴다 (CLAUDE.md 5-3).</summary>
        public static bool ChooseStimulant(int load, bool canUse, AIPersonality personality)
        {
            return canUse && load >= personality.StimulantMinLoad;
        }

        /// <summary>
        /// 아이템 칸이 꽉 찼을 때 새 아이템과 바꿀지. 버릴 아이템을 돌려주고, 받지 않으면 null.
        /// 1. 새 종류이고 같은 종류를 2개 이상 들고 있으면 → 가장 많이 겹치는 것을 버린다 (여러 종류를 고루 갖는다).
        /// 2. 다쳤는데(촛불이 처음보다 적은데) 라이터가 없을 때 라이터가 오면 → 담배, 없으면 첫 번째 것을 버린다.
        /// 3. 그 밖에는 받지 않는다.
        /// </summary>
        /// <param name="options">바꿀 수 있는 가진 아이템 종류 (ItemInventory.GetSwapOptions)</param>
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

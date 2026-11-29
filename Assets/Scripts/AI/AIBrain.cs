using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    /// <summary>상대 성향 수치 (CLAUDE.md 5-2). 플레이테스트로 조정한다.</summary>
    public readonly struct AIPersonality
    {
        public AIPersonality(double foldThreshold, double raiseThreshold, double bluffProbability)
        {
            FoldThreshold = foldThreshold;
            RaiseThreshold = raiseThreshold;
            BluffProbability = bluffProbability;
        }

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
                    return new AIPersonality(0.25, 0.50, 0.30); // 공격적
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

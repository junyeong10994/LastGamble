using System;
using System.Collections.Generic;
using LastGamble.AI;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class AITests
    {
        private static readonly BetAction[] AllActions = { BetAction.CheckCall, BetAction.Raise, BetAction.Fold };
        private static readonly BetAction[] FacingRaiseActions = { BetAction.CheckCall, BetAction.Fold };
        private static readonly BetAction[] CheckOnly = { BetAction.CheckCall };

        // ---------------------------------------------------------------
        // 몬테카를로 승률 추정
        // ---------------------------------------------------------------

        [Test]
        public void Estimate_UnbeatableHand_IsOne()
        {
            // 사신 + 흰10, 공용 검10 → 사신의 패(합 30). 남은 카드로는 이길 수도 비길 수도 없다.
            double equity = HandStrengthEstimator.Estimate(new[] { Card.Reaper(0), Card.White(10) }, Card.Black(10), null, new GameRandom(1));

            Assert.That(equity, Is.EqualTo(1.0));
        }

        [Test]
        public void Estimate_WeakHand_IsLow()
        {
            double equity = HandStrengthEstimator.Estimate(new[] { Card.White(1), Card.Black(4) }, Card.White(8), null, new GameRandom(2), 2000);

            Assert.That(equity, Is.LessThan(0.3));
        }

        [Test]
        public void Estimate_IsBetweenZeroAndOne_AndReproducibleWithSeed()
        {
            Card[] hole = { Card.White(6), Card.Black(7) };
            double a = HandStrengthEstimator.Estimate(hole, null, null, new GameRandom(42));
            double b = HandStrengthEstimator.Estimate(hole, null, null, new GameRandom(42));

            Assert.That(a, Is.InRange(0.0, 1.0));
            Assert.That(b, Is.EqualTo(a));
        }

        [Test]
        public void Estimate_StrongerHand_HasHigherEquity()
        {
            var random = new GameRandom(3);
            double pairOfTens = HandStrengthEstimator.Estimate(new[] { Card.White(10), Card.Black(10) }, null, null, random, 3000);
            double junk = HandStrengthEstimator.Estimate(new[] { Card.White(1), Card.Black(5) }, null, null, random, 3000);

            Assert.That(pairOfTens, Is.GreaterThan(junk + 0.2));
        }

        [Test]
        public void Estimate_KnownOpponentCard_IsUsedAsFact()
        {
            // 상대 카드 중 사신 카드 2장을 이미 알고 있다면(엿봄) 내 승률은 크게 떨어진다
            Card[] hole = { Card.White(9), Card.Black(9) };
            double unknown = HandStrengthEstimator.Estimate(hole, Card.White(2), null, new GameRandom(4), 3000);
            double peeked = HandStrengthEstimator.Estimate(hole, Card.White(2), Card.Reaper(0), new GameRandom(4), 3000);

            Assert.That(peeked, Is.LessThan(unknown));
        }

        [Test]
        public void Estimate_InvalidInput_Throws()
        {
            Assert.Throws<ArgumentException>(() => HandStrengthEstimator.Estimate(new[] { Card.White(1) }, null, null, new GameRandom(1)));
            Assert.Throws<ArgumentNullException>(() => HandStrengthEstimator.Estimate(new[] { Card.White(1), Card.White(2) }, null, null, null));
        }

        [Test]
        public void Estimate_500Iterations_RunsFast()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            HandStrengthEstimator.Estimate(new[] { Card.Reaper(0), Card.Reaper(1) }, null, null, new GameRandom(5));
            watch.Stop();

            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(200), "최악(사신 2장)에서도 한 번 결정이 0.2초 안에 끝나야 한다");
        }

        // ---------------------------------------------------------------
        // 성향 수치 (CLAUDE.md 5-2)
        // ---------------------------------------------------------------

        [TestCase(OpponentId.Player2, 0.40, 0.75, 0.03)]
        [TestCase(OpponentId.Player3, 0.25, 0.50, 0.30)]
        [TestCase(OpponentId.Player4, 0.35, 0.65, 0.12)]
        [TestCase(OpponentId.Reaper, 0.30, 0.60, 0.18)]
        public void DefaultPersonality_MatchesDesignTable(OpponentId opponent, double fold, double raise, double bluff)
        {
            AIPersonality personality = AIPersonality.Default(opponent);

            Assert.That(personality.FoldThreshold, Is.EqualTo(fold));
            Assert.That(personality.RaiseThreshold, Is.EqualTo(raise));
            Assert.That(personality.BluffProbability, Is.EqualTo(bluff));
        }

        // ---------------------------------------------------------------
        // 행동 선택
        // ---------------------------------------------------------------

        [Test]
        public void FacingRaise_WeakHand_Folds()
        {
            AIDecision decision = AIBrain.Choose(0.2, true, FacingRaiseActions, AIPersonality.Default(OpponentId.Player2), new GameRandom(1));

            Assert.That(decision.Action, Is.EqualTo(BetAction.Fold));
        }

        [Test]
        public void FacingRaise_OkHand_Calls()
        {
            AIDecision decision = AIBrain.Choose(0.5, true, FacingRaiseActions, AIPersonality.Default(OpponentId.Player2), new GameRandom(1));

            Assert.That(decision.Action, Is.EqualTo(BetAction.CheckCall));
        }

        [Test]
        public void StrongHand_Raises()
        {
            AIDecision decision = AIBrain.Choose(0.8, false, AllActions, AIPersonality.Default(OpponentId.Player2), new GameRandom(1));

            Assert.That(decision.Action, Is.EqualTo(BetAction.Raise));
            Assert.That(decision.IsBluff, Is.False);
        }

        [Test]
        public void MediumHand_Checks()
        {
            AIDecision decision = AIBrain.Choose(0.55, false, AllActions, AIPersonality.Default(OpponentId.Player2), new GameRandom(1));

            Assert.That(decision.Action, Is.EqualTo(BetAction.CheckCall));
        }

        [Test]
        public void WeakHand_NotFacingRaise_NeverFolds_ChecksOrBluffs()
        {
            var random = new GameRandom(7);
            for (int i = 0; i < 200; i++)
            {
                AIDecision decision = AIBrain.Choose(0.1, false, AllActions, AIPersonality.Default(OpponentId.Player3), random);

                Assert.That(decision.Action, Is.Not.EqualTo(BetAction.Fold));
            }
        }

        [TestCase(OpponentId.Player2)]
        [TestCase(OpponentId.Player3)]
        [TestCase(OpponentId.Player4)]
        [TestCase(OpponentId.Reaper)]
        public void BluffRate_MatchesBluffProbability(OpponentId opponent)
        {
            AIPersonality personality = AIPersonality.Default(opponent);
            var random = new GameRandom(11);
            const int trials = 5000;
            int bluffs = 0;
            for (int i = 0; i < trials; i++)
            {
                AIDecision decision = AIBrain.Choose(0.05, false, AllActions, personality, random);
                if (decision.Action == BetAction.Raise)
                {
                    Assert.That(decision.IsBluff, Is.True);
                    bluffs++;
                }
            }

            Assert.That(bluffs / (double)trials, Is.EqualTo(personality.BluffProbability).Within(0.02));
        }

        [Test]
        public void AllIn_OnlyCheckIsChosen()
        {
            AIDecision strong = AIBrain.Choose(0.95, false, CheckOnly, AIPersonality.Default(OpponentId.Player3), new GameRandom(1));
            AIDecision weak = AIBrain.Choose(0.05, false, CheckOnly, AIPersonality.Default(OpponentId.Player3), new GameRandom(1));

            Assert.That(strong.Action, Is.EqualTo(BetAction.CheckCall));
            Assert.That(weak.Action, Is.EqualTo(BetAction.CheckCall));
        }

        // ---------------------------------------------------------------
        // 총알 룰렛 (CLAUDE.md 5-2): 판돈 보정, 리레이즈, 장전 수
        // ---------------------------------------------------------------

        [Test]
        public void FacingRaise_MoreBulletsInPot_FoldsMoreEasily()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player4); // 포기 기준 0.35

            Assert.That(AIBrain.FoldLine(personality, 0), Is.EqualTo(0.35).Within(1e-9));
            Assert.That(AIBrain.FoldLine(personality, 4), Is.EqualTo(0.41).Within(1e-9));
            Assert.That(AIBrain.FoldLine(personality, 20), Is.EqualTo(0.47).Within(1e-9), "최대 +0.12");
            Assert.That(AIBrain.Choose(0.38, true, AllActions, personality, new GameRandom(1), 0).Action, Is.EqualTo(BetAction.CheckCall));
            Assert.That(AIBrain.Choose(0.38, true, AllActions, personality, new GameRandom(1), 4).Action, Is.EqualTo(BetAction.Fold));
        }

        [Test]
        public void FacingRaise_VeryStrong_ReRaises()
        {
            AIPersonality personality = AIPersonality.Default(OpponentId.Player4); // 레이즈 0.65 → 리레이즈 0.75

            Assert.That(AIBrain.Choose(0.80, true, AllActions, personality, new GameRandom(1)).Action, Is.EqualTo(BetAction.Raise));
            Assert.That(AIBrain.Choose(0.70, true, AllActions, personality, new GameRandom(1)).Action, Is.EqualTo(BetAction.CheckCall));
            Assert.That(AIBrain.Choose(0.80, true, FacingRaiseActions, personality, new GameRandom(1)).Action, Is.EqualTo(BetAction.CheckCall), "한도가 차면 콜");
        }

        [Test]
        public void ChooseLoad_CautiousKeepsTwo_AggressiveLoadsMax()
        {
            var random = new GameRandom(1);

            Assert.That(AIBrain.ChooseLoad(5, 4, AIPersonality.Default(OpponentId.Player2), random), Is.EqualTo(3), "주부: 2발 남김");
            Assert.That(AIBrain.ChooseLoad(9, 4, AIPersonality.Default(OpponentId.Player2), random), Is.EqualTo(6), "최대 6발");
            Assert.That(AIBrain.ChooseLoad(2, 4, AIPersonality.Default(OpponentId.Player2), random), Is.EqualTo(1), "최소 1발");
            Assert.That(AIBrain.ChooseLoad(5, 4, AIPersonality.Default(OpponentId.Player3), random), Is.EqualTo(5), "건달: 최대한");
            Assert.That(AIBrain.ChooseLoad(5, 4, AIPersonality.Default(OpponentId.Player4), random), Is.EqualTo(4), "사업가: 1발 남김");
            Assert.That(AIBrain.ChooseLoad(5, 1, AIPersonality.Default(OpponentId.Player4), random), Is.EqualTo(5), "사업가: 상대 촛불 1개면 끝내기");
            Assert.That(AIBrain.ChooseLoad(5, 1, AIPersonality.Default(OpponentId.Player2), random), Is.EqualTo(3), "주부는 끝내기를 하지 않는다");
            Assert.That(AIBrain.ChooseLoad(1, 4, AIPersonality.Default(OpponentId.Player2), random), Is.EqualTo(1));
        }

        [Test]
        public void ChooseFoldShot_ShootsUnlessItEatsTheReserve()
        {
            AIPersonality housewife = AIPersonality.Default(OpponentId.Player2); // 2발 남김, 끝내기 없음
            AIPersonality thug = AIPersonality.Default(OpponentId.Player3); // 남김 0
            AIPersonality businessman = AIPersonality.Default(OpponentId.Player4); // 1발 남김, 끝내기

            Assert.That(AIBrain.ChooseFoldShot(3, 1, 4, housewife), Is.EqualTo(1), "1발 쓰고도 2발이 남는다");
            Assert.That(AIBrain.ChooseFoldShot(2, 1, 4, housewife), Is.EqualTo(0), "남길 총알을 깎으면 쏘지 않는다");
            Assert.That(AIBrain.ChooseFoldShot(2, 1, 1, housewife), Is.EqualTo(0), "주부는 끝내기를 하지 않는다");
            Assert.That(AIBrain.ChooseFoldShot(1, 1, 4, thug), Is.EqualTo(1));
            Assert.That(AIBrain.ChooseFoldShot(1, 1, 4, businessman), Is.EqualTo(0));
            Assert.That(AIBrain.ChooseFoldShot(1, 1, 1, businessman), Is.EqualTo(1), "상대 촛불 1개면 끝내기");
            Assert.That(AIBrain.ChooseFoldShot(5, 0, 4, thug), Is.EqualTo(0), "규칙상 쏠 수 없으면 0");
            Assert.That(AIBrain.ChooseFoldShot(0, 1, 1, thug), Is.EqualTo(0), "총알이 없으면 0");

            // 최대 2발 (기본 규칙)
            Assert.That(AIBrain.ChooseFoldShot(5, 2, 4, thug), Is.EqualTo(2));
            Assert.That(AIBrain.ChooseFoldShot(4, 2, 4, housewife), Is.EqualTo(2), "2발 쓰고 2발 남김");
            Assert.That(AIBrain.ChooseFoldShot(3, 2, 4, housewife), Is.EqualTo(1), "남길 2발을 빼면 1발만");
            Assert.That(AIBrain.ChooseFoldShot(2, 2, 4, businessman), Is.EqualTo(1));
            Assert.That(AIBrain.ChooseFoldShot(2, 2, 1, businessman), Is.EqualTo(2), "끝내기면 최대한");
        }

        [Test]
        public void ChooseLoad_ReaperMixesZeroOrOneReserve()
        {
            var random = new GameRandom(5);
            var seen = new HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                int load = AIBrain.ChooseLoad(5, 4, AIPersonality.Default(OpponentId.Reaper), random);
                Assert.That(load, Is.InRange(4, 5));
                seen.Add(load);
            }

            Assert.That(seen.Count, Is.EqualTo(2), "0발 또는 1발을 남긴다");
        }

        [Test]
        public void AggressiveOpponent_RaisesMoreOften_ThanCautiousOne()
        {
            // 같은 무작위 패들로 플레이어 3(공격적)과 플레이어 2(신중함)의 첫 행동을 비교
            int cautiousRaises = CountRaises(AIPersonality.Default(OpponentId.Player2));
            int aggressiveRaises = CountRaises(AIPersonality.Default(OpponentId.Player3));

            Assert.That(aggressiveRaises, Is.GreaterThan(cautiousRaises * 2));
        }

        [Test]
        public void Simulator_RunsMatchesToTheEnd_AndCountsAreConsistent()
        {
            SimulationSummary summary = MatchSimulator.RunMany("test", MatchConfig.For(OpponentId.Player3), new AIPersonality(0.35, 0.6, 0.1), AIPersonality.Default(OpponentId.Player3), 10, 77, 60);

            Assert.That(summary.Matches, Is.EqualTo(10));
            Assert.That(summary.PlayerWinRate, Is.InRange(0.0, 1.0));
            Assert.That(summary.AverageHands, Is.GreaterThan(0));
            Assert.That(summary.ItemsPerHand(Seat.Opponent), Is.GreaterThan(0), "아이템이 쓰여야 한다");
            Assert.That(summary.ShotsPerHand, Is.GreaterThan(0), "쇼다운 승자는 쏜다");
            Assert.That(summary.AverageLoad(Seat.Opponent), Is.InRange(1.0, 6.0));
            StringAssert.StartsWith("test,10,", summary.ToCsv());
        }

        [Test]
        public void Simulator_SameSeed_SameResult()
        {
            SimulationSummary a = MatchSimulator.RunMany("a", MatchConfig.For(OpponentId.Player2), new AIPersonality(0.35, 0.6, 0.1), AIPersonality.Default(OpponentId.Player2), 5, 5, 60);
            SimulationSummary b = MatchSimulator.RunMany("a", MatchConfig.For(OpponentId.Player2), new AIPersonality(0.35, 0.6, 0.1), AIPersonality.Default(OpponentId.Player2), 5, 5, 60);

            Assert.That(b.ToCsv(), Is.EqualTo(a.ToCsv()));
        }

        private static int CountRaises(AIPersonality personality)
        {
            var deckRandom = new GameRandom(99);
            var choiceRandom = new GameRandom(100);
            int raises = 0;
            for (int i = 0; i < 200; i++)
            {
                Deck deck = Deck.CreateShuffled(deckRandom);
                var hole = new List<Card> { deck.Draw(), deck.Draw() };
                AIDecision decision = AIBrain.Decide(hole, null, null, false, AllActions, personality, choiceRandom, potBullets: 0, iterations: 200);
                if (decision.Action == BetAction.Raise)
                {
                    raises++;
                }
            }

            return raises;
        }
    }
}

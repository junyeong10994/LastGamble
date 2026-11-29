using System;
using System.Collections.Generic;
using System.Text;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class HandEvaluatorTests
    {
        private const int TotalCombinations = 1540; // C(22, 3)

        private static Card W(int number) => Card.White(number);

        private static Card B(int number) => Card.Black(number);

        private static Card R(int index = 0) => Card.Reaper(index);

        // ---------------------------------------------------------------
        // CLAUDE.md 4-7: 22장에서 3장을 뽑는 1,540가지 조합 전체의 족보 개수
        // ---------------------------------------------------------------

        [TestCase(HandRank.Trips, 40)]
        [TestCase(HandRank.StraightFlush, 84)]
        [TestCase(HandRank.Straight, 116)]
        [TestCase(HandRank.Flush, 336)]
        [TestCase(HandRank.Pair, 292)]
        [TestCase(HandRank.None, 672)]
        public void AllCombinations_RankCount_MatchesDesignTable(HandRank rank, int expected)
        {
            Dictionary<HandRank, int> counts = CountAllCombinations();

            Assert.That(counts[rank], Is.EqualTo(expected));
        }

        [Test]
        public void AllCombinations_Total_Is1540_AndPrintsTable()
        {
            Dictionary<HandRank, int> counts = CountAllCombinations();

            int total = 0;
            var table = new StringBuilder();
            table.AppendLine("족보 | 조합 수 | 확률");
            foreach (HandRank rank in new[] { HandRank.Trips, HandRank.StraightFlush, HandRank.Straight, HandRank.Flush, HandRank.Pair, HandRank.None })
            {
                total += counts[rank];
                table.AppendLine(rank.ToKoreanName() + " | " + counts[rank] + " | " + (100.0 * counts[rank] / TotalCombinations).ToString("F2") + "%");
            }

            table.AppendLine("합계 | " + total);
            TestContext.WriteLine(table.ToString());

            Assert.That(total, Is.EqualTo(TotalCombinations));
        }

        // ---------------------------------------------------------------
        // 사신 카드 없는 기본 족보
        // ---------------------------------------------------------------

        [Test]
        public void ConsecutiveSameColor_IsStraightFlush()
        {
            HandValue value = HandEvaluator.Evaluate(W(3), W(4), W(5));

            Assert.That(value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(value.Sum, Is.EqualTo(12));
        }

        [Test]
        public void ConsecutiveMixedColors_IsStraight()
        {
            HandValue value = HandEvaluator.Evaluate(W(3), B(4), W(5));

            Assert.That(value.Rank, Is.EqualTo(HandRank.Straight));
        }

        [Test]
        public void SameColor_NotConsecutive_IsFlush()
        {
            HandValue value = HandEvaluator.Evaluate(B(1), B(5), B(9));

            Assert.That(value.Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(value.Sum, Is.EqualTo(15));
        }

        [Test]
        public void TwoSameNumbers_IsPair()
        {
            HandValue value = HandEvaluator.Evaluate(W(7), B(7), W(2));

            Assert.That(value.Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(value.Sum, Is.EqualTo(16));
        }

        [Test]
        public void NothingMatches_IsNone()
        {
            HandValue value = HandEvaluator.Evaluate(W(1), B(5), W(9));

            Assert.That(value.Rank, Is.EqualTo(HandRank.None));
            Assert.That(value.Sum, Is.EqualTo(15));
        }

        [Test]
        public void Straight_DoesNotWrapAround()
        {
            // 9-10-1은 행렬이 아니다
            Assert.That(HandEvaluator.Evaluate(W(9), B(10), W(1)).Rank, Is.EqualTo(HandRank.None));
            Assert.That(HandEvaluator.Evaluate(W(9), W(10), W(1)).Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(HandEvaluator.Evaluate(B(10), W(1), B(2)).Rank, Is.EqualTo(HandRank.None));
        }

        [Test]
        public void CardOrder_DoesNotChangeResult()
        {
            HandValue a = HandEvaluator.Evaluate(W(5), B(3), W(4));
            HandValue b = HandEvaluator.Evaluate(W(4), W(5), B(3));

            Assert.That(a.Rank, Is.EqualTo(HandRank.Straight));
            Assert.That(b.Rank, Is.EqualTo(a.Rank));
            Assert.That(b.Sum, Is.EqualTo(a.Sum));
        }

        // ---------------------------------------------------------------
        // 사신 카드 (와일드): (족보, 합)이 가장 높은 경우로 판정
        // ---------------------------------------------------------------

        [Test]
        public void Reaper_WithPair_MakesTrips()
        {
            HandValue value = HandEvaluator.Evaluate(R(), W(5), B(5));

            Assert.That(value.Rank, Is.EqualTo(HandRank.Trips));
            Assert.That(value.Sum, Is.EqualTo(15));
            Assert.That(value.Faces[0].Number, Is.EqualTo(5));
        }

        [Test]
        public void TwoReapers_AlwaysMakeTripsOfTheThirdCard()
        {
            HandValue low = HandEvaluator.Evaluate(R(0), R(1), W(3));
            HandValue high = HandEvaluator.Evaluate(R(0), R(1), B(10));

            Assert.That(low.Rank, Is.EqualTo(HandRank.Trips));
            Assert.That(low.Sum, Is.EqualTo(9));
            Assert.That(high.Rank, Is.EqualTo(HandRank.Trips));
            Assert.That(high.Sum, Is.EqualTo(30));
        }

        [Test]
        public void Reaper_ExtendsRunUpward_ForHigherSum()
        {
            // W3 W4 + 사신 → W2(합 9)가 아니라 W5(합 12)
            HandValue value = HandEvaluator.Evaluate(W(3), W(4), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(value.Sum, Is.EqualTo(12));
            Assert.That(value.Faces[2], Is.EqualTo(new CardFace(5, CardColor.White)));
        }

        [Test]
        public void Reaper_ExtendsRunDownward_WhenTopIsTen()
        {
            HandValue value = HandEvaluator.Evaluate(W(9), W(10), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(value.Sum, Is.EqualTo(27));
            Assert.That(value.Faces[2], Is.EqualTo(new CardFace(8, CardColor.White)));
        }

        [Test]
        public void Reaper_FillsGap_InRun()
        {
            HandValue value = HandEvaluator.Evaluate(B(3), R(), B(5));

            Assert.That(value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(value.Faces[1], Is.EqualTo(new CardFace(4, CardColor.Black)));
        }

        [Test]
        public void Reaper_MixedColorRun_IsStraight()
        {
            HandValue value = HandEvaluator.Evaluate(W(3), B(4), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.Straight));
            Assert.That(value.Sum, Is.EqualTo(12));
        }

        [Test]
        public void Reaper_SameColorFarApart_IsFlushWithTen()
        {
            // 동색(2) > 쌍(1). 사신은 같은 색 10으로 대입돼 합이 최대.
            HandValue value = HandEvaluator.Evaluate(W(1), W(7), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(value.Sum, Is.EqualTo(18));
        }

        [Test]
        public void Reaper_MixedColorFarApart_PairsWithHigherCard()
        {
            HandValue value = HandEvaluator.Evaluate(W(1), B(7), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(value.Sum, Is.EqualTo(15));
        }

        [Test]
        public void Reaper_MayCopyCardAlreadyInHand()
        {
            // 사신 카드는 이미 나온 카드(W10, B10)와 같은 숫자·색이어도 된다
            HandValue value = HandEvaluator.Evaluate(W(10), B(10), R());

            Assert.That(value.Rank, Is.EqualTo(HandRank.Trips));
            Assert.That(value.Sum, Is.EqualTo(30));
        }

        // ---------------------------------------------------------------
        // 비교와 동점 처리
        // ---------------------------------------------------------------

        [Test]
        public void RankOrder_IsTripsStraightFlushStraightFlushPairNone()
        {
            Assert.That(HandRank.Trips, Is.GreaterThan(HandRank.StraightFlush));
            Assert.That(HandRank.StraightFlush, Is.GreaterThan(HandRank.Straight));
            Assert.That(HandRank.Straight, Is.GreaterThan(HandRank.Flush));
            Assert.That(HandRank.Flush, Is.GreaterThan(HandRank.Pair));
            Assert.That(HandRank.Pair, Is.GreaterThan(HandRank.None));
        }

        [Test]
        public void HigherRank_Wins_RegardlessOfSum()
        {
            HandValue lowFlush = HandEvaluator.Evaluate(W(1), W(3), W(5));   // 동색, 합 9
            HandValue highPair = HandEvaluator.Evaluate(W(10), B(10), W(9)); // 쌍, 합 29

            Assert.That(HandEvaluator.Compare(lowFlush, highPair), Is.GreaterThan(0));
            Assert.That(lowFlush > highPair, Is.True);
        }

        [Test]
        public void SameRank_HigherSumWins()
        {
            HandValue low = HandEvaluator.Evaluate(W(2), W(3), W(4));
            HandValue high = HandEvaluator.Evaluate(B(3), B(4), B(5));

            Assert.That(HandEvaluator.Compare(low, high), Is.LessThan(0));
            Assert.That(HandEvaluator.Compare(high, low), Is.GreaterThan(0));
        }

        [Test]
        public void SameRankAndSum_IsTie()
        {
            HandValue a = HandEvaluator.Evaluate(W(2), B(3), W(4));
            HandValue b = HandEvaluator.Evaluate(B(2), W(3), B(4));

            Assert.That(HandEvaluator.Compare(a, b), Is.EqualTo(0));
        }

        [Test]
        public void TieBreak_UsesSubstitutedReaperNumber()
        {
            // 사신 + W1 + B7 = 쌍(7), 합 15  vs  W7 + B7 + W1 = 쌍(7), 합 15 → 동점
            HandValue withReaper = HandEvaluator.Evaluate(R(), W(1), B(7));
            HandValue natural = HandEvaluator.Evaluate(W(7), B(7), Card.Black(1));

            Assert.That(HandEvaluator.Compare(withReaper, natural), Is.EqualTo(0));
        }

        // ---------------------------------------------------------------
        // 잘못된 입력
        // ---------------------------------------------------------------

        [Test]
        public void DuplicateCard_Throws()
        {
            Assert.Throws<ArgumentException>(() => HandEvaluator.Evaluate(W(3), W(3), B(5)));
        }

        [Test]
        public void WrongCardCount_Throws()
        {
            Assert.Throws<ArgumentException>(() => HandEvaluator.Evaluate(new List<Card> { W(1), W(2) }));
        }

        [Test]
        public void KoreanNames_MatchDesign()
        {
            Assert.That(HandRank.Trips.ToKoreanName(), Is.EqualTo("사신의 패"));
            Assert.That(HandRank.StraightFlush.ToKoreanName(), Is.EqualTo("촛불 행렬"));
            Assert.That(HandRank.Straight.ToKoreanName(), Is.EqualTo("행렬"));
            Assert.That(HandRank.Flush.ToKoreanName(), Is.EqualTo("동색"));
            Assert.That(HandRank.Pair.ToKoreanName(), Is.EqualTo("쌍"));
            Assert.That(HandRank.None.ToKoreanName(), Is.EqualTo("없음"));
        }

        private static Dictionary<HandRank, int> CountAllCombinations()
        {
            var counts = new Dictionary<HandRank, int>();
            foreach (HandRank rank in Enum.GetValues(typeof(HandRank)))
            {
                counts[rank] = 0;
            }

            IReadOnlyList<Card> all = Card.All;
            for (int i = 0; i < all.Count; i++)
            {
                for (int j = i + 1; j < all.Count; j++)
                {
                    for (int k = j + 1; k < all.Count; k++)
                    {
                        counts[HandEvaluator.Evaluate(all[i], all[j], all[k]).Rank]++;
                    }
                }
            }

            return counts;
        }
    }
}

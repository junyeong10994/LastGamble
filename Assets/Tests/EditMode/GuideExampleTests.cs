using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    /// <summary>
    /// 타이틀 "게임 설명"(Assets/Data/Story/Guide.txt)의 족보 예시가 실제 판정과 같은지 확인한다.
    /// 설명 문구를 고치면 이 테스트도 함께 고친다.
    /// </summary>
    public class GuideExampleTests
    {
        private static HandValue Eval(Card a, Card b, Card community)
        {
            return HandEvaluator.Evaluate(a, b, community);
        }

        [Test]
        public void Page8_RankExamples()
        {
            Assert.That(Eval(Card.White(4), Card.White(5), Card.White(6)).Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(Eval(Card.White(4), Card.Black(5), Card.White(6)).Rank, Is.EqualTo(HandRank.Straight));
            Assert.That(Eval(Card.White(1), Card.White(3), Card.White(8)).Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(Eval(Card.White(7), Card.Black(7), Card.White(2)).Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(Eval(Card.White(9), Card.White(10), Card.Black(1)).Rank, Is.EqualTo(HandRank.None), "9-10-1은 연속이 아니다");
        }

        [Test]
        public void Example1_BiggerSumStillLoses_RankComesFirst()
        {
            Card community = Card.White(5);
            HandValue opponent = Eval(Card.White(1), Card.White(3), community);
            HandValue me = Eval(Card.Black(3), Card.Black(7), community);

            Assert.That(opponent.Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(opponent.Sum, Is.EqualTo(9));
            Assert.That(me.Rank, Is.EqualTo(HandRank.None));
            Assert.That(me.Sum, Is.EqualTo(15));
            Assert.That(opponent.CompareTo(me), Is.GreaterThan(0), "합이 작아도 동색이 없음을 이긴다");

            HandValue meAllWhite = Eval(Card.White(4), Card.White(7), community);
            Assert.That(meAllWhite.Rank, Is.EqualTo(HandRank.Flush));
            Assert.That(meAllWhite.Sum, Is.EqualTo(16));
            Assert.That(meAllWhite.CompareTo(opponent), Is.GreaterThan(0), "족보가 같으면 합이 큰 쪽");
        }

        [Test]
        public void Example2_SameSum_PairBeatsNone()
        {
            Card community = Card.Black(6);
            HandValue me = Eval(Card.White(2), Card.White(7), community);
            HandValue opponent = Eval(Card.White(6), Card.White(3), community);

            Assert.That(me.Rank, Is.EqualTo(HandRank.None));
            Assert.That(me.Sum, Is.EqualTo(15));
            Assert.That(opponent.Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(opponent.Sum, Is.EqualTo(15));
            Assert.That(opponent.CompareTo(me), Is.GreaterThan(0));
        }

        [Test]
        public void Example2_SameRank_SumDecides_AndTie()
        {
            HandValue me = Eval(Card.Black(9), Card.White(2), Card.White(9));
            HandValue opponent = Eval(Card.White(4), Card.Black(4), Card.White(9));
            Assert.That(me.Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(me.Sum, Is.EqualTo(20));
            Assert.That(opponent.Rank, Is.EqualTo(HandRank.Pair));
            Assert.That(opponent.Sum, Is.EqualTo(17));
            Assert.That(me.CompareTo(opponent), Is.GreaterThan(0));

            HandValue tieMe = Eval(Card.White(2), Card.Black(3), Card.White(4));
            HandValue tieOpponent = Eval(Card.Black(2), Card.White(3), Card.White(4));
            Assert.That(tieMe.Rank, Is.EqualTo(HandRank.Straight));
            Assert.That(tieOpponent.Rank, Is.EqualTo(HandRank.Straight));
            Assert.That(tieMe.CompareTo(tieOpponent), Is.EqualTo(0), "족보도 합도 같으면 무승부");
        }

        [Test]
        public void ColorDoesNotChangeNumberValue()
        {
            HandValue white = Eval(Card.White(7), Card.Black(2), Card.White(9));
            HandValue black = Eval(Card.Black(7), Card.White(2), Card.Black(9));

            Assert.That(white.Rank, Is.EqualTo(HandRank.None));
            Assert.That(black.Rank, Is.EqualTo(HandRank.None));
            Assert.That(white.CompareTo(black), Is.EqualTo(0), "흰 7과 검 7은 크기가 같다");
        }
    }
}

using System;
using System.Collections.Generic;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class HandStateTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        /// <summary>
        /// 선=주인공일 때 배분 순서: 주인공, 상대, 주인공, 상대, 그다음 공용 카드.
        /// </summary>
        private static HandState NewHand(Seat first, bool reaperRule, params Card[] deckTopFirst)
        {
            var candles = new CandleLedger(5, 5);
            return new HandState(first, candles, Deck.FromTopDown(deckTopFirst), reaperRule);
        }

        private static void CheckCheck(HandState hand)
        {
            hand.Bet(hand.First, BetAction.CheckCall);
            hand.Bet(hand.Second, BetAction.CheckCall);
        }

        [Test]
        public void Ante_EachPaysOne()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.White(5));

            hand.Advance();

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Deal));
            Assert.That(hand.Candles.Pot, Is.EqualTo(2));
            Assert.That(hand.Candles.Get(P), Is.EqualTo(4));
            Assert.That(hand.Candles.Get(O), Is.EqualTo(4));
        }

        [Test]
        public void Deal_AlternatesFirstSecondFirstSecond()
        {
            Card c0 = Card.White(1), c1 = Card.Black(2), c2 = Card.White(3), c3 = Card.Black(4);
            HandState hand = NewHand(O, false, c0, c1, c2, c3, Card.White(9));

            hand.Advance(); // 참가비
            hand.Advance(); // 배분

            Assert.That(hand.Phase, Is.EqualTo(HandPhase.FirstBetting));
            Assert.That(hand.GetHoleCards(O), Is.EqualTo(new[] { c0, c2 }));
            Assert.That(hand.GetHoleCards(P), Is.EqualTo(new[] { c1, c3 }));
            var seats = new List<Seat>();
            foreach (DealtCard dealt in hand.DealOrder)
            {
                seats.Add(dealt.Seat);
            }

            Assert.That(seats, Is.EqualTo(new[] { O, P, O, P }));
            Assert.That(hand.CurrentRound.First, Is.EqualTo(O));
        }

        [Test]
        public void NormalRule_PhaseOrder_CommunityBeforeSecondBetting()
        {
            Card community = Card.Black(9);
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), community);
            hand.Advance();
            hand.Advance();

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.RevealCommunity));
            Assert.That(hand.Community, Is.Null);

            hand.Advance();
            Assert.That(hand.Community, Is.EqualTo(community));
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.SecondBetting));
            Assert.That(hand.CurrentRound, Is.SameAs(hand.SecondRound));
            Assert.That(hand.SecondRound.First, Is.EqualTo(P));

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Showdown));

            hand.Advance();
            Assert.That(hand.IsComplete, Is.True);
            Assert.That(hand.Result.Reason, Is.EqualTo(HandEndReason.Showdown));
        }

        [Test]
        public void ReaperRule_CommunityRevealedAfterSecondBetting()
        {
            HandState hand = NewHand(P, true, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();
            hand.Advance();

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.SecondBetting));
            Assert.That(hand.Community, Is.Null);

            CheckCheck(hand);
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.RevealCommunity));
            Assert.That(hand.Community, Is.Null);

            hand.Advance();
            Assert.That(hand.Community, Is.EqualTo(Card.Black(9)));
            Assert.That(hand.Phase, Is.EqualTo(HandPhase.Showdown));

            hand.Advance();
            Assert.That(hand.IsComplete, Is.True);
        }

        [Test]
        public void Fold_EndsImmediately_WinnerTakesPot_NoReveal()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();
            hand.Advance();

            hand.Bet(P, BetAction.Raise);
            hand.Bet(O, BetAction.Fold);

            Assert.That(hand.IsComplete, Is.True);
            Assert.That(hand.Community, Is.Null);
            Assert.That(hand.Result.Reason, Is.EqualTo(HandEndReason.Fold));
            Assert.That(hand.Result.Winner, Is.EqualTo(P));
            Assert.That(hand.Result.FoldedBy, Is.EqualTo(O));
            Assert.That(hand.Result.Pot, Is.EqualTo(3));
            Assert.That(hand.Result.PlayerHand, Is.Null);
            Assert.That(hand.Result.OpponentHand, Is.Null);
            Assert.That(hand.Candles.Get(P), Is.EqualTo(6)); // 5 - 1 - 1 + 3
            Assert.That(hand.Candles.Get(O), Is.EqualTo(4));
            Assert.That(hand.Candles.Pot, Is.EqualTo(0));
        }

        [Test]
        public void Fold_InSecondBetting_EndsWithoutShowdown()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();
            hand.Advance();
            CheckCheck(hand);
            hand.Advance(); // 공용 카드

            hand.Bet(P, BetAction.CheckCall);
            hand.Bet(O, BetAction.Fold);

            Assert.That(hand.Result.Reason, Is.EqualTo(HandEndReason.Fold));
            Assert.That(hand.Result.Winner, Is.EqualTo(P));
        }

        [Test]
        public void Showdown_StrongerHandTakesPot()
        {
            // 선=주인공: 주인공 W3, W4 / 상대 B1, B8 / 공용 W5
            // 주인공 = 촛불 행렬, 상대 = 없음
            HandState hand = NewHand(P, false, Card.White(3), Card.Black(1), Card.White(4), Card.Black(8), Card.White(5));
            hand.Advance();
            hand.Advance();
            hand.Bet(P, BetAction.Raise);
            hand.Bet(O, BetAction.CheckCall);
            hand.Advance();
            CheckCheck(hand);
            hand.Advance();

            Assert.That(hand.Result.Winner, Is.EqualTo(P));
            Assert.That(hand.Result.Pot, Is.EqualTo(4));
            Assert.That(hand.Result.PlayerHand.Value.Rank, Is.EqualTo(HandRank.StraightFlush));
            Assert.That(hand.Result.OpponentHand.Value.Rank, Is.EqualTo(HandRank.None));
            Assert.That(hand.Candles.Get(P), Is.EqualTo(7));
            Assert.That(hand.Candles.Get(O), Is.EqualTo(3));
        }

        [Test]
        public void Showdown_Tie_SplitsPotEvenly()
        {
            // 주인공 W2, B3 / 상대 B2, W3 / 공용 W4 → 둘 다 행렬, 합 9
            HandState hand = NewHand(P, false, Card.White(2), Card.Black(2), Card.Black(3), Card.White(3), Card.White(4));
            hand.Advance();
            hand.Advance();
            CheckCheck(hand);
            hand.Advance();
            hand.Bet(P, BetAction.CheckCall);
            hand.Bet(O, BetAction.Raise);
            hand.Bet(P, BetAction.CheckCall);
            hand.Advance();

            Assert.That(hand.Result.IsSplit, Is.True);
            Assert.That(hand.Result.Winner, Is.Null);
            Assert.That(hand.Result.Pot, Is.EqualTo(4));
            Assert.That(hand.Candles.Get(P), Is.EqualTo(5));
            Assert.That(hand.Candles.Get(O), Is.EqualTo(5));
        }

        [Test]
        public void Advance_DuringBetting_Throws()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));
            hand.Advance();
            hand.Advance();

            Assert.Throws<InvalidOperationException>(() => hand.Advance());
        }

        [Test]
        public void Bet_OutsideBetting_Throws()
        {
            HandState hand = NewHand(P, false, Card.White(1), Card.White(2), Card.White(3), Card.White(4), Card.Black(9));

            Assert.Throws<InvalidOperationException>(() => hand.Bet(P, BetAction.CheckCall));
        }

        [Test]
        public void NewHand_WithUnsettledPot_Throws()
        {
            var candles = new CandleLedger(5, 5);
            candles.Bet(P, 1);

            Assert.Throws<InvalidOperationException>(() => new HandState(P, candles, Deck.CreateShuffled(new GameRandom(1)), false));
        }
    }
}

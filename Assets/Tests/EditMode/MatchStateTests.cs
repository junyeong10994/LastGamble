using System;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class MatchStateTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        [TestCase(OpponentId.Player2)]
        [TestCase(OpponentId.Player3)]
        [TestCase(OpponentId.Player4)]
        public void NormalOpponents_FiveVsFive_NormalRule(OpponentId opponent)
        {
            MatchConfig config = MatchConfig.For(opponent);

            Assert.That(config.PlayerStartingCandles, Is.EqualTo(5));
            Assert.That(config.OpponentStartingCandles, Is.EqualTo(5));
            Assert.That(config.CommunityAfterSecondBetting, Is.False);
        }

        [Test]
        public void Reaper_FiveVsSeven_SpecialRule()
        {
            MatchConfig config = MatchConfig.For(OpponentId.Reaper);

            Assert.That(config.PlayerStartingCandles, Is.EqualTo(5));
            Assert.That(config.OpponentStartingCandles, Is.EqualTo(7));
            Assert.That(config.CommunityAfterSecondBetting, Is.True);
        }

        [Test]
        public void StartNextHand_BeforeTurnOrder_Throws()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(1));

            Assert.Throws<InvalidOperationException>(() => match.StartNextHand());
        }

        [Test]
        public void DecideTurnOrder_OnlyOnce()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(1));
            match.DecideTurnOrder();

            Assert.Throws<InvalidOperationException>(() => match.DecideTurnOrder());
        }

        [Test]
        public void FirstSeat_AlternatesBetweenHands()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(42));
            Seat matchFirst = match.DecideTurnOrder().First;

            HandState hand1 = match.StartNextHand();
            FoldImmediately(hand1);
            HandState hand2 = match.StartNextHand();
            FoldImmediately(hand2);
            HandState hand3 = match.StartNextHand();

            Assert.That(hand1.First, Is.EqualTo(matchFirst));
            Assert.That(hand2.First, Is.EqualTo(matchFirst.Other()));
            Assert.That(hand3.First, Is.EqualTo(matchFirst));
            Assert.That(match.HandsStarted, Is.EqualTo(3));
        }

        [Test]
        public void StartNextHand_WhileHandInProgress_Throws()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(1));
            match.DecideTurnOrder();
            match.StartNextHand();

            Assert.Throws<InvalidOperationException>(() => match.StartNextHand());
        }

        [Test]
        public void PlayerLosesAllCandles_PlayerLost()
        {
            // 매 판 체크만 하고 쇼다운에서 상대가 이기도록 덱을 지정 → 주인공이 참가비 1개씩 잃는다.
            // 마지막 판은 참가비를 내면 주인공 촛불이 0개(올인)가 되어 체크만 가능하다.
            MatchState match = null;
            match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(7),
                () => DeckWhereWinnerIs(O, match.GetFirstSeatForHand(match.HandsStarted)));
            match.DecideTurnOrder();

            for (int i = 0; i < 5; i++)
            {
                Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.InProgress));
                HandState hand = match.StartNextHand();
                PlayCheckingToShowdown(hand);
                Assert.That(hand.Result.Winner, Is.EqualTo(O));
            }

            Assert.That(match.Candles.Get(P), Is.EqualTo(0));
            Assert.That(match.Candles.Get(O), Is.EqualTo(10));
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.PlayerLost));
            Assert.That(match.IsOver, Is.True);
            Assert.Throws<InvalidOperationException>(() => match.StartNextHand());
        }

        [Test]
        public void ReaperLosesAllCandles_PlayerWon()
        {
            MatchState match = null;
            match = new MatchState(MatchConfig.For(OpponentId.Reaper), new GameRandom(7),
                () => DeckWhereWinnerIs(P, match.GetFirstSeatForHand(match.HandsStarted)));
            match.DecideTurnOrder();

            for (int i = 0; i < 7; i++)
            {
                Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.InProgress));
                HandState hand = match.StartNextHand();
                PlayCheckingToShowdown(hand);
                Assert.That(hand.Result.Winner, Is.EqualTo(P));
            }

            Assert.That(match.Candles.Get(O), Is.EqualTo(0));
            Assert.That(match.Candles.Get(P), Is.EqualTo(12));
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.PlayerWon));
        }

        [Test]
        public void ZeroCandlesDuringHand_IsStillInProgress()
        {
            // 주인공 촛불 1개: 참가비를 내면 0개(올인)지만 판이 끝나기 전에는 패배가 아니다
            var match = new MatchState(new MatchConfig(1, 5, false), new GameRandom(3));
            match.DecideTurnOrder();
            HandState hand = match.StartNextHand();
            hand.Advance();
            hand.Advance();

            Assert.That(match.Candles.Get(P), Is.EqualTo(0));
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(hand.CurrentRound.IsAllIn, Is.True);
        }

        [Test]
        public void EachHand_UsesFreshFullDeck()
        {
            int decksMade = 0;
            var random = new GameRandom(5);
            var match = new MatchState(MatchConfig.For(OpponentId.Player3), random, () =>
            {
                decksMade++;
                return Deck.CreateShuffled(random);
            });
            match.DecideTurnOrder();

            FoldImmediately(match.StartNextHand());
            FoldImmediately(match.StartNextHand());

            Assert.That(decksMade, Is.EqualTo(2));
        }

        [Test]
        public void RandomFullMatches_CandlesConserved_AndAlwaysFinish()
        {
            // 무작위 행동으로 승부를 끝까지 돌려도 촛불 총합이 보존되고, 반드시 승패가 난다
            for (int seed = 0; seed < 50; seed++)
            {
                var random = new GameRandom(seed);
                OpponentId opponent = (OpponentId)(seed % 4);
                var match = new MatchState(MatchConfig.For(opponent), random);
                int total = match.Candles.Total;
                match.DecideTurnOrder();

                int guard = 0;
                while (!match.IsOver)
                {
                    Assert.That(++guard, Is.LessThan(10000), "seed " + seed + ": 승부가 끝나지 않음");
                    HandState hand = match.StartNextHand();
                    while (!hand.IsComplete)
                    {
                        if (hand.IsBetting)
                        {
                            BettingRound round = hand.CurrentRound;
                            var legal = round.GetLegalActions();
                            hand.Bet(round.CurrentActor, legal[random.Next(legal.Count)]);
                        }
                        else
                        {
                            hand.Advance();
                        }

                        Assert.That(match.Candles.Total, Is.EqualTo(total), "seed " + seed);
                    }
                }

                Assert.That(match.Candles.Pot, Is.EqualTo(0));
                Assert.That(match.Candles.Get(P) == 0 || match.Candles.Get(O) == 0, Is.True);
            }
        }

        private static void FoldImmediately(HandState hand)
        {
            hand.Advance();
            hand.Advance();
            hand.Bet(hand.First, BetAction.Fold);
        }

        /// <summary>모든 베팅을 체크로 넘기고 쇼다운까지 진행한다.</summary>
        private static void PlayCheckingToShowdown(HandState hand)
        {
            while (!hand.IsComplete)
            {
                if (hand.IsBetting)
                {
                    hand.Bet(hand.CurrentRound.CurrentActor, BetAction.CheckCall);
                }
                else
                {
                    hand.Advance();
                }
            }

            Assert.That(hand.Result.Reason, Is.EqualTo(HandEndReason.Showdown));
        }

        /// <summary>
        /// winner가 촛불 행렬(W3 W4 + 공용 W5), 반대쪽이 없음(B1 B8)이 되도록 배분 순서(선 → 후 → 선 → 후 → 공용)를 맞춘 덱.
        /// </summary>
        private static Deck DeckWhereWinnerIs(Seat winner, Seat first)
        {
            Card[] winnerCards = { Card.White(3), Card.White(4) };
            Card[] loserCards = { Card.Black(1), Card.Black(8) };
            Card[] firstCards = first == winner ? winnerCards : loserCards;
            Card[] secondCards = first == winner ? loserCards : winnerCards;
            return Deck.FromTopDown(new[] { firstCards[0], secondCards[0], firstCards[1], secondCards[1], Card.White(5) });
        }
    }
}

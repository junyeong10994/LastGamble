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
        public void NormalOpponents_FourVsFour_NormalRule_Items(OpponentId opponent)
        {
            MatchConfig config = MatchConfig.For(opponent);

            Assert.That(config.PlayerStartingCandles, Is.EqualTo(4));
            Assert.That(config.OpponentStartingCandles, Is.EqualTo(4));
            Assert.That(config.CommunityAfterSecondBetting, Is.False);
            Assert.That(config.ItemsEnabled, Is.True, "아이템은 첫 승부부터");
        }

        [Test]
        public void Reaper_FourVsFive_SpecialRule()
        {
            MatchConfig config = MatchConfig.For(OpponentId.Reaper);

            Assert.That(config.PlayerStartingCandles, Is.EqualTo(4));
            Assert.That(config.OpponentStartingCandles, Is.EqualTo(5));
            Assert.That(config.CommunityAfterSecondBetting, Is.True);
        }

        [Test]
        public void RuleConfig_ChangesCandlesAndBullets()
        {
            var rules = new RuleConfig(playerCandles: 3, opponentCandles: 6, reaperCandles: 8, startingBullets: 4);
            var match = new MatchState(MatchConfig.For(OpponentId.Reaper, rules), new GameRandom(1));

            Assert.That(match.Candles.Get(P), Is.EqualTo(3));
            Assert.That(match.Candles.Get(O), Is.EqualTo(8));
            Assert.That(match.Bullets.Get(P), Is.EqualTo(4));
            Assert.That(match.Bullets.Get(O), Is.EqualTo(4));
        }

        [Test]
        public void Match_StartsWithTwoBulletsEach()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(1));

            Assert.That(match.Bullets.Get(P), Is.EqualTo(2));
            Assert.That(match.Bullets.Get(O), Is.EqualTo(2));
            Assert.That(match.Candles.Get(P), Is.EqualTo(4));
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
        public void BulletsCarryOver_PlusThreePerHand_PlusTwoForFolder()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(42));
            match.DecideTurnOrder();

            HandState hand = match.StartNextHand();
            Seat folder = hand.First;
            FoldImmediately(hand);

            Assert.That(match.Bullets.Get(folder), Is.EqualTo(2 + 2));
            Assert.That(match.Bullets.Get(folder.Other()), Is.EqualTo(2 + 3));

            HandState next = match.StartNextHand();
            next.Advance();
            Assert.That(next.Bullets.Get(folder), Is.EqualTo(4), "쓰지 않은 총알은 이월된다");
        }

        [Test]
        public void ThreeFoldsInARow_NotAllowed_ResetsAfterPlayingAHand()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(42));
            match.DecideTurnOrder();

            FoldBy(match.StartNextHand(), P);
            FoldBy(match.StartNextHand(), P);
            HandState third = match.StartNextHand();

            Assert.That(match.GetConsecutiveFolds(P), Is.EqualTo(2));
            Assert.That(third.IsFoldAllowed(P), Is.False, "세 판 연속으로는 포기할 수 없다");
            Assert.That(third.IsFoldAllowed(O), Is.True);
            third.Advance();
            if (third.CurrentRound.CurrentActor == O)
            {
                third.Bet(O, BetAction.CheckCall);
            }

            Assert.That(third.CurrentRound.GetLegalActions(), Has.No.Member(BetAction.Fold));
            FinishByChecking(third);

            HandState fourth = match.StartNextHand();
            Assert.That(match.GetConsecutiveFolds(P), Is.EqualTo(0), "포기하지 않은 판이 나오면 다시 0");
            Assert.That(fourth.IsFoldAllowed(P), Is.True);
        }

        [Test]
        public void ConsecutiveFoldLimit_ZeroMeansUnlimited()
        {
            var match = new MatchState(MatchConfig.For(OpponentId.Player2, new RuleConfig(maxConsecutiveFolds: 0)), new GameRandom(42));
            match.DecideTurnOrder();
            for (int i = 0; i < 4; i++)
            {
                FoldBy(match.StartNextHand(), P);
            }

            Assert.That(match.StartNextHand().IsFoldAllowed(P), Is.True);
        }

        private static void FoldBy(HandState hand, Seat seat)
        {
            hand.Advance();
            if (hand.CurrentRound.CurrentActor != seat)
            {
                hand.Bet(hand.CurrentRound.CurrentActor, BetAction.CheckCall);
            }

            hand.Bet(seat, BetAction.Fold);
            if (hand.IsAwaitingShot)
            {
                hand.DeclineShot();
            }
        }

        private static void FinishByChecking(HandState hand)
        {
            while (!hand.IsComplete)
            {
                if (hand.IsBetting)
                {
                    hand.Bet(hand.CurrentRound.CurrentActor, BetAction.CheckCall);
                }
                else if (hand.IsAwaitingShot)
                {
                    hand.Fire(1, new GameRandom(1));
                }
                else
                {
                    hand.Advance();
                }
            }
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
        public void StartNextHand_WhileAwaitingShot_Throws()
        {
            MatchState match = null;
            match = new MatchState(MatchConfig.For(OpponentId.Player2, null), new GameRandom(7),
                () => DeckWhereWinnerIs(P, match.GetFirstSeatForHand(match.HandsStarted)));
            match.DecideTurnOrder();
            HandState hand = match.StartNextHand();
            PlayCheckingToShowdown(hand);

            Assert.That(hand.IsAwaitingShot, Is.True);
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.Throws<InvalidOperationException>(() => match.StartNextHand());
        }

        [Test]
        public void PlayerShotUntilNoCandles_PlayerLost()
        {
            MatchState match = null;
            match = new MatchState(MatchConfig.For(OpponentId.Player2), new GameRandom(7),
                () => DeckWhereWinnerIs(O, match.GetFirstSeatForHand(match.HandsStarted)));
            match.DecideTurnOrder();

            int guard = 0;
            int lost = 0;
            while (!match.IsOver)
            {
                Assert.That(++guard, Is.LessThan(50));
                HandState hand = match.StartNextHand();
                PlayCheckingToShowdown(hand);
                Assert.That(hand.Shooter, Is.EqualTo(O));
                lost += hand.Fire(hand.MaxLoad, new GameRandom(100 + guard)).CandlesLost;
            }

            Assert.That(lost, Is.EqualTo(4));

            Assert.That(match.Candles.Get(P), Is.EqualTo(0));
            Assert.That(match.Candles.Get(O), Is.EqualTo(4));
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.PlayerLost));
            Assert.That(match.IsOver, Is.True);
            Assert.Throws<InvalidOperationException>(() => match.StartNextHand());
        }

        [Test]
        public void ReaperShotFiveTimes_PlayerWon()
        {
            MatchState match = null;
            match = new MatchState(MatchConfig.For(OpponentId.Reaper), new GameRandom(7),
                () => DeckWhereWinnerIs(P, match.GetFirstSeatForHand(match.HandsStarted)));
            match.DecideTurnOrder();

            int guard = 0;
            while (!match.IsOver)
            {
                Assert.That(++guard, Is.LessThan(50));
                HandState hand = match.StartNextHand();
                PlayCheckingToShowdown(hand);
                Assert.That(hand.Shooter, Is.EqualTo(P));
                hand.Fire(hand.MaxLoad, new GameRandom(guard));
            }

            Assert.That(match.Candles.Get(O), Is.EqualTo(0));
            Assert.That(match.Candles.Get(P), Is.EqualTo(4));
            Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.PlayerWon));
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
        public void RandomFullMatches_BulletsConsistent_AndAlwaysFinish()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var random = new GameRandom(seed);
                OpponentId opponent = (OpponentId)(seed % 4);
                var match = new MatchState(MatchConfig.For(opponent), random);
                match.DecideTurnOrder();

                int guard = 0;
                while (!match.IsOver)
                {
                    Assert.That(++guard, Is.LessThan(2000), "seed " + seed + ": 승부가 끝나지 않음");
                    HandState hand = match.StartNextHand();
                    int before = match.Bullets.Get(P) + match.Bullets.Get(O);
                    int spent = 0;
                    while (!hand.IsComplete)
                    {
                        if (hand.IsBetting)
                        {
                            BettingRound round = hand.CurrentRound;
                            var legal = round.GetLegalActions();
                            hand.Bet(round.CurrentActor, legal[random.Next(legal.Count)]);
                        }
                        else if (hand.IsAwaitingShot)
                        {
                            if (hand.IsFoldShot && random.Next(2) == 0)
                            {
                                hand.DeclineShot();
                            }
                            else
                            {
                                int load = 1 + random.Next(hand.MaxLoad);
                                Assert.That(!hand.IsFoldShot || load <= 2, Is.True, "포기한 상대에게는 최대 2발");
                                spent = load;
                                hand.Fire(load, random);
                            }
                        }
                        else
                        {
                            hand.Advance();
                        }

                        Assert.That(match.Candles.Get(P), Is.InRange(0, 4), "seed " + seed);
                    }

                    int granted = hand.Result.GetGranted(P) + hand.Result.GetGranted(O);
                    Assert.That(match.Bullets.Pot, Is.EqualTo(0));
                    Assert.That(match.Bullets.Get(P) + match.Bullets.Get(O), Is.EqualTo(before - spent + granted), "seed " + seed);
                }

                Assert.That(match.Candles.Get(P) == 0 || match.Candles.Get(O) == 0, Is.True);
            }
        }

        private static void FoldImmediately(HandState hand)
        {
            hand.Advance();
            hand.Bet(hand.First, BetAction.Fold);
            if (hand.IsAwaitingShot)
            {
                hand.DeclineShot();
            }
        }

        private static void PlayCheckingToShowdown(HandState hand)
        {
            while (!hand.IsComplete && !hand.IsAwaitingShot)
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

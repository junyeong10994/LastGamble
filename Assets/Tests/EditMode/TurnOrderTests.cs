using System;
using System.Collections.Generic;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class TurnOrderTests
    {
        private static Func<TurnOrderDraw> Scripted(params TurnOrderDraw[] draws)
        {
            var queue = new Queue<TurnOrderDraw>(draws);
            return () => queue.Dequeue();
        }

        private static TurnOrderDraw Draw(Card player, Card opponent) => new TurnOrderDraw(player, opponent);

        [Test]
        public void LowerNumber_IsFirst()
        {
            TurnOrderResult playerLow = TurnOrder.Decide(Scripted(Draw(Card.White(3), Card.Black(8))));
            TurnOrderResult opponentLow = TurnOrder.Decide(Scripted(Draw(Card.Black(9), Card.White(2))));

            Assert.That(playerLow.First, Is.EqualTo(Seat.Player));
            Assert.That(playerLow.Second, Is.EqualTo(Seat.Opponent));
            Assert.That(opponentLow.First, Is.EqualTo(Seat.Opponent));
        }

        [Test]
        public void ReaperDrawn_HolderWins_AndBecomesSecond()
        {
            // 사신 카드를 뽑은 쪽이 무조건 이긴다 → 유리한 후를 가져간다 (상대 숫자와 상관없이)
            TurnOrderResult playerReaper = TurnOrder.Decide(Scripted(Draw(Card.Reaper(), Card.White(10))));
            TurnOrderResult opponentReaper = TurnOrder.Decide(Scripted(Draw(Card.Black(1), Card.Reaper(1))));

            Assert.That(playerReaper.Draws.Count, Is.EqualTo(1), "한쪽만 사신 카드면 다시 뽑지 않는다");
            Assert.That(playerReaper.FinalDraw.ReaperHolder, Is.EqualTo(Seat.Player));
            Assert.That(playerReaper.First, Is.EqualTo(Seat.Opponent));
            Assert.That(playerReaper.Second, Is.EqualTo(Seat.Player));
            Assert.That(opponentReaper.FinalDraw.ReaperHolder, Is.EqualTo(Seat.Opponent));
            Assert.That(opponentReaper.First, Is.EqualTo(Seat.Player));
        }

        [Test]
        public void BothReaper_Redraws()
        {
            TurnOrderResult result = TurnOrder.Decide(Scripted(
                Draw(Card.Reaper(0), Card.Reaper(1)),
                Draw(Card.White(7), Card.Black(2))));

            Assert.That(result.Draws.Count, Is.EqualTo(2));
            Assert.That(result.Draws[0].NeedsRedraw, Is.True);
            Assert.That(result.Draws[0].ReaperHolder, Is.Null);
            Assert.That(result.FinalDraw.NeedsRedraw, Is.False);
            Assert.That(result.First, Is.EqualTo(Seat.Opponent));
        }

        [Test]
        public void SameNumber_Redraws_EvenWithDifferentColors()
        {
            TurnOrderResult result = TurnOrder.Decide(Scripted(
                Draw(Card.White(4), Card.Black(4)),
                Draw(Card.Reaper(0), Card.Reaper(1)),
                Draw(Card.White(1), Card.Black(6))));

            Assert.That(result.Draws.Count, Is.EqualTo(3));
            Assert.That(result.First, Is.EqualTo(Seat.Player));
        }

        [Test]
        public void NeedsRedraw_Cases()
        {
            Assert.That(TurnOrder.NeedsRedraw(Card.Reaper(), Card.White(3)), Is.False);
            Assert.That(TurnOrder.NeedsRedraw(Card.White(3), Card.Reaper()), Is.False);
            Assert.That(TurnOrder.NeedsRedraw(Card.Reaper(0), Card.Reaper(1)), Is.True);
            Assert.That(TurnOrder.NeedsRedraw(Card.White(3), Card.Black(3)), Is.True);
            Assert.That(TurnOrder.NeedsRedraw(Card.White(3), Card.White(4)), Is.False);
        }

        [Test]
        public void FirstSeat_AlternatesEveryHand()
        {
            Assert.That(TurnOrder.FirstForHand(Seat.Player, 1), Is.EqualTo(Seat.Player));
            Assert.That(TurnOrder.FirstForHand(Seat.Player, 2), Is.EqualTo(Seat.Opponent));
            Assert.That(TurnOrder.FirstForHand(Seat.Player, 3), Is.EqualTo(Seat.Player));
            Assert.That(TurnOrder.FirstForHand(Seat.Opponent, 1), Is.EqualTo(Seat.Opponent));
            Assert.That(TurnOrder.FirstForHand(Seat.Opponent, 2), Is.EqualTo(Seat.Player));
            Assert.Throws<ArgumentOutOfRangeException>(() => TurnOrder.FirstForHand(Seat.Player, 0));
        }

        [Test]
        public void RandomDecide_AlwaysEndsWithValidDraw_LowerCardOrNonReaperIsFirst()
        {
            int reaperWins = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                TurnOrderResult result = TurnOrder.Decide(new GameRandom(seed));
                TurnOrderDraw final = result.FinalDraw;

                Assert.That(final.NeedsRedraw, Is.False, "seed " + seed);
                for (int i = 0; i < result.Draws.Count - 1; i++)
                {
                    Assert.That(result.Draws[i].NeedsRedraw, Is.True, "seed " + seed);
                }

                Seat expectedFirst;
                if (final.ReaperHolder.HasValue)
                {
                    expectedFirst = final.ReaperHolder.Value.Other();
                    reaperWins++;
                }
                else
                {
                    expectedFirst = final.PlayerCard.Number < final.OpponentCard.Number ? Seat.Player : Seat.Opponent;
                }

                Assert.That(result.First, Is.EqualTo(expectedFirst), "seed " + seed);
            }

            // 한쪽만 사신 카드일 확률 = 2 × (2/22) × (20/21) ≈ 17%
            Assert.That(reaperWins, Is.InRange(25, 80));
        }

        [Test]
        public void RandomDecide_SameSeed_SameResult()
        {
            TurnOrderResult a = TurnOrder.Decide(new GameRandom(1234));
            TurnOrderResult b = TurnOrder.Decide(new GameRandom(1234));

            Assert.That(a.First, Is.EqualTo(b.First));
            Assert.That(a.Draws.Count, Is.EqualTo(b.Draws.Count));
            Assert.That(a.FinalDraw.PlayerCard, Is.EqualTo(b.FinalDraw.PlayerCard));
            Assert.That(a.FinalDraw.OpponentCard, Is.EqualTo(b.FinalDraw.OpponentCard));
        }
    }
}

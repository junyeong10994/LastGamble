using System;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    /// <summary>총알로 하는 베팅 라운드 (CLAUDE.md 4-5): 1발씩 레이즈, 리레이즈 가능, 한 라운드에 레이즈 최대 3회.</summary>
    public class BettingRoundTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        private static BettingRound NewRound(Seat first, int playerBullets = 5, int opponentBullets = 5, int maxRaises = 3)
        {
            return new BettingRound(first, new BulletLedger(playerBullets, opponentBullets), maxRaises);
        }

        [Test]
        public void CheckCheck_EndsRound_NoBullets()
        {
            var bullets = new BulletLedger(5, 5);
            var round = new BettingRound(P, bullets);

            round.Apply(P, BetAction.CheckCall);
            Assert.That(round.IsComplete, Is.False);
            Assert.That(round.CurrentActor, Is.EqualTo(O));
            round.Apply(O, BetAction.CheckCall);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(bullets.Pot, Is.EqualTo(0));
            Assert.That(round.History[0].Move, Is.EqualTo(BetMove.Check));
            Assert.That(round.History[1].Move, Is.EqualTo(BetMove.Check));
        }

        [Test]
        public void Raise_PaysOneBullet_CallMatches()
        {
            var bullets = new BulletLedger(5, 5);
            var round = new BettingRound(P, bullets);

            BetRecord raise = round.Apply(P, BetAction.Raise);
            Assert.That(raise.Paid, Is.EqualTo(1));
            Assert.That(round.IsFacingRaise, Is.True);
            Assert.That(round.ToCall, Is.EqualTo(1));
            BetRecord call = round.Apply(O, BetAction.CheckCall);

            Assert.That(call.Move, Is.EqualTo(BetMove.Call));
            Assert.That(call.Paid, Is.EqualTo(1));
            Assert.That(round.IsComplete, Is.True);
            Assert.That(bullets.Pot, Is.EqualTo(2));
            Assert.That(bullets.Get(P), Is.EqualTo(4));
            Assert.That(bullets.Get(O), Is.EqualTo(4));
        }

        [Test]
        public void ReRaise_MatchesThenAddsOne()
        {
            var bullets = new BulletLedger(5, 5);
            var round = new BettingRound(P, bullets);

            round.Apply(P, BetAction.Raise); // P 1
            BetRecord reRaise = round.Apply(O, BetAction.Raise); // O 2 (1 맞추고 1 더)

            Assert.That(reRaise.Move, Is.EqualTo(BetMove.Raise));
            Assert.That(reRaise.Paid, Is.EqualTo(2));
            Assert.That(round.CurrentActor, Is.EqualTo(P));
            Assert.That(round.ToCall, Is.EqualTo(1));
            Assert.That(round.RaiseCount, Is.EqualTo(2));
            Assert.That(round.LastRaiser, Is.EqualTo(O));

            round.Apply(P, BetAction.CheckCall);
            Assert.That(round.IsComplete, Is.True);
            Assert.That(bullets.Pot, Is.EqualTo(4));
            Assert.That(round.GetRoundBet(P), Is.EqualTo(2));
            Assert.That(round.GetRoundBet(O), Is.EqualTo(2));
        }

        [Test]
        public void MaxThreeRaisesPerRound()
        {
            var bullets = new BulletLedger(10, 10);
            var round = new BettingRound(P, bullets);

            round.Apply(P, BetAction.Raise);
            round.Apply(O, BetAction.Raise);
            round.Apply(P, BetAction.Raise);

            Assert.That(round.RaiseCount, Is.EqualTo(3));
            Assert.That(round.RaisesLeft, Is.EqualTo(0));
            Assert.That(round.CanRaise, Is.False);
            Assert.That(round.GetLegalActions(), Is.EqualTo(new[] { BetAction.CheckCall, BetAction.Fold }));
            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.Raise));

            round.Apply(O, BetAction.CheckCall);
            Assert.That(round.IsComplete, Is.True);
            Assert.That(bullets.Pot, Is.EqualTo(6), "양쪽 3발씩");
        }

        [Test]
        public void CheckThenRaiseThenReRaise_Allowed()
        {
            BettingRound round = NewRound(P);

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Raise);
            round.Apply(P, BetAction.Raise);
            Assert.That(round.CurrentActor, Is.EqualTo(O));
            round.Apply(O, BetAction.CheckCall);

            Assert.That(round.IsComplete, Is.True);
        }

        [Test]
        public void NoBullets_CannotRaise()
        {
            BettingRound round = NewRound(P, 0, 5);

            Assert.That(round.CanRaise, Is.False);
            Assert.That(round.GetLegalActions(), Is.EqualTo(new[] { BetAction.CheckCall, BetAction.Fold }));
        }

        [Test]
        public void OpponentCannotCall_CannotRaise()
        {
            BettingRound round = NewRound(P, 5, 0);

            Assert.That(round.CanRaise, Is.False, "상대가 받을 총알이 없으면 레이즈할 수 없다");
        }

        [Test]
        public void ReRaise_NeedsCallPlusOne()
        {
            // O는 2발: 1발 맞추고 1발 더 = 2발이면 리레이즈 가능, 1발이면 콜만
            BettingRound round = NewRound(P, 5, 1);
            round.Apply(P, BetAction.Raise);

            Assert.That(round.RaiseCost, Is.EqualTo(2));
            Assert.That(round.CanRaise, Is.False);
            Assert.That(round.CanCheckCall, Is.True);
        }

        [Test]
        public void ReRaise_RequiresRaiserCanCall()
        {
            // P가 1발뿐이면 P가 레이즈한 뒤 O의 리레이즈는 P가 받을 총알이 없어 불가
            BettingRound round = NewRound(P, 1, 5);
            round.Apply(P, BetAction.Raise);

            Assert.That(round.CanRaise, Is.False);
            Assert.That(round.CanCheckCall, Is.True);
        }

        [Test]
        public void Fold_AllowedWithoutRaise_EndsRound()
        {
            BettingRound round = NewRound(P);

            round.Apply(P, BetAction.Fold);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(round.FoldedBy, Is.EqualTo(P));
        }

        [Test]
        public void Fold_FacingRaise()
        {
            var bullets = new BulletLedger(5, 5);
            var round = new BettingRound(O, bullets);
            round.Apply(O, BetAction.Raise);

            round.Apply(P, BetAction.Fold);

            Assert.That(round.FoldedBy, Is.EqualTo(P));
            Assert.That(bullets.Pot, Is.EqualTo(1));
        }

        [Test]
        public void WrongActor_Throws()
        {
            BettingRound round = NewRound(P);

            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.CheckCall));
        }

        [Test]
        public void ApplyAfterComplete_Throws()
        {
            BettingRound round = NewRound(P);
            round.Apply(P, BetAction.Fold);

            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.CheckCall));
        }

        [Test]
        public void MaxRaisesZero_NoRaise()
        {
            BettingRound round = NewRound(P, 5, 5, 0);

            Assert.That(round.CanRaise, Is.False);
        }

        [Test]
        public void BothBetEqual_WhenRoundCompletesByCall()
        {
            var bullets = new BulletLedger(10, 10);
            var round = new BettingRound(P, bullets);
            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Raise);
            round.Apply(P, BetAction.Raise);
            round.Apply(O, BetAction.Raise);
            round.Apply(P, BetAction.CheckCall);

            Assert.That(round.GetRoundBet(P), Is.EqualTo(round.GetRoundBet(O)));
            Assert.That(bullets.GetCommitted(P), Is.EqualTo(3));
            Assert.That(bullets.GetCommitted(O), Is.EqualTo(3));
        }
    }
}

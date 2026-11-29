using System;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class BettingRoundTests
    {
        private const Seat P = Seat.Player;
        private const Seat O = Seat.Opponent;

        /// <summary>촛불 5/5에서 참가비 1개씩 낸 상태 (각 4개, 판돈 2).</summary>
        private static CandleLedger AfterAntes(int player = 5, int opponent = 5)
        {
            var candles = new CandleLedger(player, opponent);
            candles.Bet(P, 1);
            candles.Bet(O, 1);
            return candles;
        }

        [Test]
        public void CheckCheck_EndsRound_NoCandlesMoved()
        {
            CandleLedger candles = AfterAntes();
            var round = new BettingRound(P, candles);

            round.Apply(P, BetAction.CheckCall);
            Assert.That(round.IsComplete, Is.False);
            Assert.That(round.CurrentActor, Is.EqualTo(O));

            round.Apply(O, BetAction.CheckCall);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(round.FoldedBy, Is.Null);
            Assert.That(candles.Pot, Is.EqualTo(2));
            Assert.That(round.History[0].Move, Is.EqualTo(BetMove.Check));
            Assert.That(round.History[1].Move, Is.EqualTo(BetMove.Check));
        }

        [Test]
        public void CheckRaiseCall_EndsRound_PotGrowsByTwo()
        {
            CandleLedger candles = AfterAntes();
            var round = new BettingRound(P, candles);

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Raise);
            Assert.That(round.CurrentActor, Is.EqualTo(P));
            Assert.That(round.IsFacingRaise, Is.True);

            BetRecord call = round.Apply(P, BetAction.CheckCall);

            Assert.That(call.Move, Is.EqualTo(BetMove.Call));
            Assert.That(call.Paid, Is.EqualTo(1));
            Assert.That(round.IsComplete, Is.True);
            Assert.That(candles.Pot, Is.EqualTo(4));
            Assert.That(candles.Get(P), Is.EqualTo(3));
            Assert.That(candles.Get(O), Is.EqualTo(3));
        }

        [Test]
        public void CheckRaiseFold_FirstFolds()
        {
            CandleLedger candles = AfterAntes();
            var round = new BettingRound(P, candles);

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Raise);
            round.Apply(P, BetAction.Fold);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(round.FoldedBy, Is.EqualTo(P));
            Assert.That(candles.Pot, Is.EqualTo(3));
        }

        [Test]
        public void RaiseCall_EndsRound()
        {
            CandleLedger candles = AfterAntes();
            var round = new BettingRound(P, candles);

            round.Apply(P, BetAction.Raise);
            Assert.That(round.CurrentActor, Is.EqualTo(O));

            BetRecord call = round.Apply(O, BetAction.CheckCall);

            Assert.That(call.Move, Is.EqualTo(BetMove.Call));
            Assert.That(round.IsComplete, Is.True);
            Assert.That(candles.Pot, Is.EqualTo(4));
        }

        [Test]
        public void RaiseFold_SecondFolds()
        {
            CandleLedger candles = AfterAntes();
            var round = new BettingRound(P, candles);

            round.Apply(P, BetAction.Raise);
            round.Apply(O, BetAction.Fold);

            Assert.That(round.FoldedBy, Is.EqualTo(O));
            Assert.That(candles.Pot, Is.EqualTo(3));
        }

        [Test]
        public void Fold_WithoutRaise_IsAllowed()
        {
            var round = new BettingRound(P, AfterAntes());

            Assert.That(round.CanFold, Is.True);
            round.Apply(P, BetAction.Fold);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(round.FoldedBy, Is.EqualTo(P));
        }

        [Test]
        public void SecondCanFold_AfterCheck()
        {
            var round = new BettingRound(P, AfterAntes());

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Fold);

            Assert.That(round.FoldedBy, Is.EqualTo(O));
        }

        [Test]
        public void OnlyOneRaisePerRound_AfterFirstRaises()
        {
            var round = new BettingRound(P, AfterAntes());

            round.Apply(P, BetAction.Raise);

            Assert.That(round.CanRaise, Is.False);
            Assert.That(round.GetLegalActions(), Is.EquivalentTo(new[] { BetAction.CheckCall, BetAction.Fold }));
            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.Raise));
        }

        [Test]
        public void OnlyOneRaisePerRound_FirstCannotReRaiseAfterCheckRaise()
        {
            var round = new BettingRound(P, AfterAntes());

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.Raise);

            Assert.That(round.CanRaise, Is.False);
            Assert.Throws<InvalidOperationException>(() => round.Apply(P, BetAction.Raise));
        }

        [Test]
        public void LegalActions_AtStart_AreAllThree()
        {
            var round = new BettingRound(O, AfterAntes());

            Assert.That(round.CurrentActor, Is.EqualTo(O));
            Assert.That(round.GetLegalActions(), Is.EquivalentTo(new[] { BetAction.CheckCall, BetAction.Raise, BetAction.Fold }));
        }

        [Test]
        public void ActingOutOfTurn_Throws()
        {
            var round = new BettingRound(P, AfterAntes());

            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.CheckCall));
        }

        [Test]
        public void ActingAfterComplete_Throws()
        {
            var round = new BettingRound(P, AfterAntes());
            round.Apply(P, BetAction.Fold);

            Assert.Throws<InvalidOperationException>(() => round.Apply(O, BetAction.CheckCall));
        }

        [Test]
        public void AllIn_WhenMyCandlesAreZero_OnlyCheckAllowed()
        {
            CandleLedger candles = AfterAntes(player: 1); // 참가비 후 주인공 0개
            var round = new BettingRound(P, candles);

            Assert.That(round.IsAllIn, Is.True);
            Assert.That(round.GetLegalActions(), Is.EquivalentTo(new[] { BetAction.CheckCall }));
            Assert.Throws<InvalidOperationException>(() => round.Apply(P, BetAction.Raise));
            Assert.Throws<InvalidOperationException>(() => round.Apply(P, BetAction.Fold));

            round.Apply(P, BetAction.CheckCall);
            round.Apply(O, BetAction.CheckCall);

            Assert.That(round.IsComplete, Is.True);
            Assert.That(candles.Pot, Is.EqualTo(2));
        }

        [Test]
        public void AllIn_WhenOpponentCandlesAreZero_NoRaiseForMe()
        {
            var round = new BettingRound(P, AfterAntes(opponent: 1));

            Assert.That(round.IsAllIn, Is.True);
            Assert.That(round.CanRaise, Is.False);
        }

        [Test]
        public void RaisingWithLastCandle_NextRoundIsAllIn()
        {
            CandleLedger candles = AfterAntes(player: 2); // 참가비 후 주인공 1개
            var first = new BettingRound(P, candles);

            first.Apply(P, BetAction.Raise); // 마지막 촛불로 레이즈
            Assert.That(candles.Get(P), Is.EqualTo(0));
            Assert.That(first.GetLegalActions(), Is.EquivalentTo(new[] { BetAction.CheckCall, BetAction.Fold }));
            first.Apply(O, BetAction.CheckCall);

            var second = new BettingRound(P, candles);
            Assert.That(second.IsAllIn, Is.True);
            Assert.That(second.GetLegalActions(), Is.EquivalentTo(new[] { BetAction.CheckCall }));
        }

        [Test]
        public void CandleTotal_IsConserved()
        {
            CandleLedger candles = AfterAntes();
            int total = candles.Total;
            var round = new BettingRound(O, candles);

            round.Apply(O, BetAction.CheckCall);
            round.Apply(P, BetAction.Raise);
            round.Apply(O, BetAction.CheckCall);

            Assert.That(candles.Total, Is.EqualTo(total));
            Assert.That(candles.GetCommitted(P), Is.EqualTo(2));
            Assert.That(candles.GetCommitted(O), Is.EqualTo(2));
        }

        [Test]
        public void CandleLedger_SplitOddPot_Throws()
        {
            var candles = new CandleLedger(5, 5);
            candles.Bet(P, 1);

            Assert.Throws<InvalidOperationException>(() => candles.SplitPot());
        }

        [Test]
        public void CandleLedger_BetMoreThanStack_Throws()
        {
            var candles = new CandleLedger(1, 5);

            Assert.Throws<InvalidOperationException>(() => candles.Bet(P, 2));
        }
    }
}

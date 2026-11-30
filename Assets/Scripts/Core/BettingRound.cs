using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    public enum BetAction
    {
        CheckCall,

        Raise,

        Fold,
    }

    public enum BetMove
    {
        Check,
        Call,
        Raise,
        Fold,
    }

    public readonly struct BetRecord
    {
        public BetRecord(Seat actor, BetMove move, int paid)
        {
            Actor = actor;
            Move = move;
            Paid = paid;
        }

        public Seat Actor { get; }

        public BetMove Move { get; }

        public int Paid { get; }

        public override string ToString()
        {
            return Actor + " " + Move + (Paid > 0 ? " (+" + Paid + ")" : string.Empty);
        }
    }

    public sealed class BettingRound
    {
        public const int RaiseAmount = RuleConfig.RaiseAmount;

        private readonly BulletLedger _bullets;
        private readonly int[] _roundBet = new int[2];
        private readonly bool[] _foldAllowed = { true, true };
        private readonly List<BetRecord> _history = new List<BetRecord>(6);

        public BettingRound(Seat first, BulletLedger bullets, int maxRaises = RuleConfig.DefaultMaxRaisesPerRound, IReadOnlyList<bool> foldAllowed = null)
        {
            _bullets = bullets ?? throw new ArgumentNullException(nameof(bullets));
            if (maxRaises < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRaises));
            }

            if (foldAllowed != null)
            {
                _foldAllowed[0] = foldAllowed[0];
                _foldAllowed[1] = foldAllowed[1];
            }

            First = first;
            CurrentActor = first;
            MaxRaises = maxRaises;
        }

        public bool IsFoldAllowed(Seat seat)
        {
            return _foldAllowed[(int)seat];
        }

        public Seat First { get; }

        public Seat Second => First.Other();

        public Seat CurrentActor { get; private set; }

        public bool IsComplete { get; private set; }

        public int MaxRaises { get; }

        public int RaiseCount { get; private set; }

        public int RaisesLeft => Math.Max(0, MaxRaises - RaiseCount);

        public bool RaiseUsed => RaiseCount > 0;

        public Seat? LastRaiser { get; private set; }

        public Seat? FoldedBy { get; private set; }

        public IReadOnlyList<BetRecord> History => _history;

        public int GetRoundBet(Seat seat)
        {
            return _roundBet[(int)seat];
        }

        public int ToCall => IsComplete ? 0 : Math.Max(0, _roundBet[(int)CurrentActor.Other()] - _roundBet[(int)CurrentActor]);

        public bool IsFacingRaise => ToCall > 0;

        public int RaiseCost => ToCall + RaiseAmount;

        public bool CanCheckCall => !IsComplete && _bullets.Get(CurrentActor) >= ToCall;

        public bool CanRaise =>
            !IsComplete
            && RaiseCount < MaxRaises
            && _bullets.Get(CurrentActor) >= RaiseCost
            && _bullets.Get(CurrentActor.Other()) >= RaiseAmount;

        public bool CanFold => !IsComplete && _foldAllowed[(int)CurrentActor];

        public bool IsLegal(BetAction action)
        {
            switch (action)
            {
                case BetAction.CheckCall:
                    return CanCheckCall;
                case BetAction.Raise:
                    return CanRaise;
                case BetAction.Fold:
                    return CanFold;
                default:
                    return false;
            }
        }

        public IReadOnlyList<BetAction> GetLegalActions()
        {
            var actions = new List<BetAction>(3);
            if (CanCheckCall)
            {
                actions.Add(BetAction.CheckCall);
            }

            if (CanRaise)
            {
                actions.Add(BetAction.Raise);
            }

            if (CanFold)
            {
                actions.Add(BetAction.Fold);
            }

            return actions;
        }

        public BetRecord Apply(Seat actor, BetAction action)
        {
            if (IsComplete)
            {
                throw new InvalidOperationException("이미 끝난 베팅 라운드다.");
            }

            if (actor != CurrentActor)
            {
                throw new InvalidOperationException(actor + "의 차례가 아니다. 현재 차례: " + CurrentActor);
            }

            if (!IsLegal(action))
            {
                throw new InvalidOperationException("지금은 " + action + "을(를) 할 수 없다.");
            }

            BetRecord record;
            switch (action)
            {
                case BetAction.Fold:
                    record = new BetRecord(actor, BetMove.Fold, 0);
                    FoldedBy = actor;
                    IsComplete = true;
                    break;

                case BetAction.Raise:
                {
                    int cost = RaiseCost;
                    Pay(actor, cost);
                    record = new BetRecord(actor, BetMove.Raise, cost);
                    RaiseCount++;
                    LastRaiser = actor;
                    CurrentActor = actor.Other();
                    break;
                }

                default:
                    if (IsFacingRaise)
                    {
                        int cost = ToCall;
                        Pay(actor, cost);
                        record = new BetRecord(actor, BetMove.Call, cost);
                        IsComplete = true;
                    }
                    else
                    {
                        record = new BetRecord(actor, BetMove.Check, 0);
                        if (actor == Second)
                        {
                            IsComplete = true;
                        }
                        else
                        {
                            CurrentActor = Second;
                        }
                    }

                    break;
            }

            _history.Add(record);
            return record;
        }

        private void Pay(Seat seat, int amount)
        {
            if (amount > 0)
            {
                _bullets.Bet(seat, amount);
                _roundBet[(int)seat] += amount;
            }
        }
    }
}

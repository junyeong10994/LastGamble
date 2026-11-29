using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>베팅 버튼 입력 (CLAUDE.md 4-5).</summary>
    public enum BetAction
    {
        /// <summary>상대가 더 걸었으면 콜(맞춰 건다), 아니면 체크.</summary>
        CheckCall,

        /// <summary>상대가 건 만큼 맞춘 뒤 총알 1발을 더 건다. 한 라운드에 전체 최대 3회 (리레이즈 포함).</summary>
        Raise,

        /// <summary>포기. 즉시 판이 끝나고 걸린 총알은 상대가 가져간다. 발사는 없다.</summary>
        Fold,
    }

    /// <summary>실제로 일어난 행동 (기록·표시용). 체크와 콜을 구분한다.</summary>
    public enum BetMove
    {
        Check,
        Call,
        Raise,
        Fold,
    }

    /// <summary>베팅 기록 한 줄.</summary>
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

        /// <summary>이 행동으로 판에 건 총알 수.</summary>
        public int Paid { get; }

        public override string ToString()
        {
            return Actor + " " + Move + (Paid > 0 ? " (+" + Paid + ")" : string.Empty);
        }
    }

    /// <summary>
    /// 베팅 라운드 하나 (CLAUDE.md 4-5, 총알로 베팅). 리레이즈 가능, 한 라운드에 레이즈는 전체 최대 3회.
    /// 라운드는 다음 중 하나로 끝난다: 선 체크 → 후 체크 / 마지막 레이즈를 상대가 콜 / 누군가 포기 (레이즈가 없어도 허용).
    /// 보유 총알이 없거나, 상대가 받을(콜할) 총알이 없으면 레이즈할 수 없다. 그래서 콜에 필요한 총알은 항상 있다.
    /// 두 판 연속 포기한 자리는 이번 판에 포기할 수 없다 (세 판 연속 포기 금지, MatchState가 정해 준다).
    /// </summary>
    public sealed class BettingRound
    {
        /// <summary>레이즈 한 번에 더 거는 총알.</summary>
        public const int RaiseAmount = RuleConfig.RaiseAmount;

        private readonly BulletLedger _bullets;
        private readonly int[] _roundBet = new int[2];
        private readonly bool[] _foldAllowed = { true, true };
        private readonly List<BetRecord> _history = new List<BetRecord>(6);

        /// <param name="foldAllowed">자리별로 포기할 수 있는지 (세 판 연속 포기 금지). null이면 둘 다 가능.</param>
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

        /// <summary>이 자리가 이번 판에 포기할 수 있는지 (두 판 연속 포기했으면 이번 판은 못 한다).</summary>
        public bool IsFoldAllowed(Seat seat)
        {
            return _foldAllowed[(int)seat];
        }

        /// <summary>선 (먼저 베팅하는 자리).</summary>
        public Seat First { get; }

        /// <summary>후 (나중에 베팅하는 자리).</summary>
        public Seat Second => First.Other();

        /// <summary>지금 행동할 자리. 라운드가 끝난 뒤에는 의미 없다.</summary>
        public Seat CurrentActor { get; private set; }

        public bool IsComplete { get; private set; }

        /// <summary>이 라운드의 레이즈 한도.</summary>
        public int MaxRaises { get; }

        /// <summary>이 라운드에 나온 레이즈 수 (리레이즈 포함).</summary>
        public int RaiseCount { get; private set; }

        public int RaisesLeft => Math.Max(0, MaxRaises - RaiseCount);

        /// <summary>이번 라운드에 레이즈가 나왔는지.</summary>
        public bool RaiseUsed => RaiseCount > 0;

        /// <summary>마지막으로 레이즈한 자리 (없으면 null).</summary>
        public Seat? LastRaiser { get; private set; }

        /// <summary>포기한 자리 (없으면 null).</summary>
        public Seat? FoldedBy { get; private set; }

        public IReadOnlyList<BetRecord> History => _history;

        /// <summary>이 라운드에 이 자리가 건 총알.</summary>
        public int GetRoundBet(Seat seat)
        {
            return _roundBet[(int)seat];
        }

        /// <summary>지금 행동할 자리가 콜하려면 더 걸어야 하는 총알 (상대가 더 걸지 않았으면 0).</summary>
        public int ToCall => IsComplete ? 0 : Math.Max(0, _roundBet[(int)CurrentActor.Other()] - _roundBet[(int)CurrentActor]);

        /// <summary>지금 행동할 사람이 상대의 레이즈를 받은 상태인지 (이때 CheckCall은 콜).</summary>
        public bool IsFacingRaise => ToCall > 0;

        /// <summary>지금 레이즈하면 거는 총알 (콜할 만큼 + 1발).</summary>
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

        /// <summary>지금 가능한 행동 목록 (UI 버튼 활성화용).</summary>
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

        /// <summary>actor가 행동한다. 차례가 아니거나 할 수 없는 행동이면 예외.</summary>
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

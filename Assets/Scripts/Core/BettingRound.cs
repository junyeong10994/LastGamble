using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>베팅 버튼 입력 (CLAUDE.md 4-5).</summary>
    public enum BetAction
    {
        /// <summary>레이즈를 받은 상태면 콜, 아니면 체크.</summary>
        CheckCall,

        /// <summary>촛불 +1개. 한 라운드에 전체 1회까지.</summary>
        Raise,

        /// <summary>포기. 즉시 판이 끝나고 상대가 판돈을 가져간다.</summary>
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

        /// <summary>이 행동으로 판돈에 낸 촛불 수.</summary>
        public int Paid { get; }

        public override string ToString()
        {
            return Actor + " " + Move + (Paid > 0 ? " (+" + Paid + ")" : string.Empty);
        }
    }

    /// <summary>
    /// 베팅 라운드 하나 (CLAUDE.md 4-5). 라운드는 다음 중 하나로 끝난다.
    /// <list type="bullet">
    /// <item>선 체크 → 후 체크</item>
    /// <item>선 체크 → 후 레이즈 → 선 콜 또는 포기</item>
    /// <item>선 레이즈 → 후 콜 또는 포기</item>
    /// <item>누군가 포기 (레이즈가 없어도 허용)</item>
    /// </list>
    /// 라운드 시작 시 촛불이 0개인 사람이 있으면(올인 상태) 그 라운드는 체크만 할 수 있다.
    /// </summary>
    public sealed class BettingRound
    {
        public const int RaiseAmount = 1;

        private readonly CandleLedger _candles;
        private readonly List<BetRecord> _history = new List<BetRecord>(3);
        private Seat? _raiser;

        public BettingRound(Seat first, CandleLedger candles)
        {
            _candles = candles ?? throw new ArgumentNullException(nameof(candles));
            First = first;
            CurrentActor = first;
            IsAllIn = candles.Get(Seat.Player) == 0 || candles.Get(Seat.Opponent) == 0;
        }

        /// <summary>선 (먼저 베팅하는 자리).</summary>
        public Seat First { get; }

        /// <summary>후 (나중에 베팅하는 자리).</summary>
        public Seat Second => First.Other();

        /// <summary>지금 행동할 자리. 라운드가 끝난 뒤에는 의미 없다.</summary>
        public Seat CurrentActor { get; private set; }

        public bool IsComplete { get; private set; }

        /// <summary>라운드 시작 시 누군가 촛불이 0개였는지. 이 경우 체크만 할 수 있다.</summary>
        public bool IsAllIn { get; }

        /// <summary>이번 라운드에 레이즈가 이미 나왔는지.</summary>
        public bool RaiseUsed => _raiser.HasValue;

        /// <summary>레이즈한 자리 (없으면 null).</summary>
        public Seat? Raiser => _raiser;

        /// <summary>포기한 자리 (없으면 null).</summary>
        public Seat? FoldedBy { get; private set; }

        public IReadOnlyList<BetRecord> History => _history;

        /// <summary>현재 행동할 사람이 상대의 레이즈를 받은 상태인지 (이때 CheckCall은 콜).</summary>
        public bool IsFacingRaise => !IsComplete && _raiser.HasValue && _raiser.Value != CurrentActor;

        public bool CanCheckCall => !IsComplete && (!IsFacingRaise || _candles.Get(CurrentActor) >= RaiseAmount);

        public bool CanRaise =>
            !IsComplete
            && !IsAllIn
            && !_raiser.HasValue
            && _candles.Get(CurrentActor) >= RaiseAmount
            && _candles.Get(CurrentActor.Other()) >= RaiseAmount;

        public bool CanFold => !IsComplete && !IsAllIn;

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
                    _candles.Bet(actor, RaiseAmount);
                    record = new BetRecord(actor, BetMove.Raise, RaiseAmount);
                    _raiser = actor;
                    CurrentActor = actor.Other();
                    break;

                default:
                    if (IsFacingRaise)
                    {
                        _candles.Bet(actor, RaiseAmount);
                        record = new BetRecord(actor, BetMove.Call, RaiseAmount);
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
    }
}

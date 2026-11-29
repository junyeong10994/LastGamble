using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>
    /// 한 판의 진행 단계 (CLAUDE.md 4-4). 베팅 단계는 Bet(), 나머지는 Advance()로 진행한다.
    /// </summary>
    public enum HandPhase
    {
        /// <summary>다음 Advance(): 참가비 (각자 촛불 1개).</summary>
        Ante,

        /// <summary>다음 Advance(): 선 → 후 → 선 → 후 순서로 2장씩 배분.</summary>
        Deal,

        /// <summary>첫 번째 베팅. Bet()을 기다린다.</summary>
        FirstBetting,

        /// <summary>다음 Advance(): 공용 카드 1장 공개.</summary>
        RevealCommunity,

        /// <summary>두 번째 베팅. Bet()을 기다린다.</summary>
        SecondBetting,

        /// <summary>다음 Advance(): 쇼다운 (족보 판정과 판돈 정산).</summary>
        Showdown,

        /// <summary>판이 끝났다. Result를 확인한다.</summary>
        Complete,
    }

    public enum HandEndReason
    {
        Fold,
        Showdown,
    }

    /// <summary>배분 기록 한 줄 (딜링 연출용).</summary>
    public readonly struct DealtCard
    {
        public DealtCard(Seat seat, Card card)
        {
            Seat = seat;
            Card = card;
        }

        public Seat Seat { get; }

        public Card Card { get; }
    }

    /// <summary>한 판의 결과.</summary>
    public sealed class HandResult
    {
        internal HandResult(HandEndReason reason, Seat? winner, Seat? foldedBy, int pot, HandValue? playerHand, HandValue? opponentHand, int bacchusExtra)
        {
            Reason = reason;
            Winner = winner;
            FoldedBy = foldedBy;
            Pot = pot;
            PlayerHand = playerHand;
            OpponentHand = opponentHand;
            BacchusExtra = bacchusExtra;
        }

        /// <summary>박카스 추가 정산으로 패자가 승자에게 더 넘긴 촛불 수 (없으면 0).</summary>
        public int BacchusExtra { get; }

        public HandEndReason Reason { get; }

        /// <summary>이긴 자리. 무승부(판돈을 반씩 나눔)면 null.</summary>
        public Seat? Winner { get; }

        public bool IsSplit => !Winner.HasValue;

        /// <summary>포기한 자리 (포기로 끝나지 않았으면 null).</summary>
        public Seat? FoldedBy { get; }

        /// <summary>정산된 판돈 크기.</summary>
        public int Pot { get; }

        /// <summary>쇼다운 때의 주인공 족보 (포기로 끝났으면 null — 카드 공개 없음).</summary>
        public HandValue? PlayerHand { get; }

        /// <summary>쇼다운 때의 상대 족보 (포기로 끝났으면 null — 카드 공개 없음).</summary>
        public HandValue? OpponentHand { get; }

        public HandValue? GetHand(Seat seat)
        {
            return seat == Seat.Player ? PlayerHand : OpponentHand;
        }
    }

    /// <summary>
    /// 한 판 (CLAUDE.md 4-4): 참가비 → 배분 → 첫 번째 베팅 → 공용 카드 공개 → 두 번째 베팅 → 쇼다운.
    /// 사신전 특수 규칙(communityAfterSecondBetting)이면 공용 카드를 두 번째 베팅이 끝난 뒤에 공개한다.
    /// 베팅 중 누군가 포기하면 즉시 끝나고 상대가 판돈을 가져간다 (카드 공개 없음).
    /// </summary>
    public sealed class HandState
    {
        public const int AnteAmount = 1;
        public const int HoleCardCount = 2;

        private readonly CandleLedger _candles;
        private readonly Deck _deck;
        private readonly ItemInventory _items;
        private readonly List<Card>[] _holeCards = { new List<Card>(HoleCardCount), new List<Card>(HoleCardCount) };
        private readonly List<DealtCard> _dealOrder = new List<DealtCard>(HoleCardCount * 2);
        private readonly ItemType?[] _usedItems = new ItemType?[2];
        private readonly Card[] _peeked = new Card[2];

        public HandState(Seat first, CandleLedger candles, Deck deck, bool communityAfterSecondBetting)
            : this(first, candles, deck, communityAfterSecondBetting, null)
        {
        }

        /// <param name="items">양쪽 아이템 (아이템이 없는 승부면 null).</param>
        public HandState(Seat first, CandleLedger candles, Deck deck, bool communityAfterSecondBetting, ItemInventory items)
        {
            _candles = candles ?? throw new ArgumentNullException(nameof(candles));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            if (candles.Pot != 0)
            {
                throw new InvalidOperationException("이전 판의 판돈이 정산되지 않았다: " + candles.Pot);
            }

            First = first;
            CommunityAfterSecondBetting = communityAfterSecondBetting;
            _items = items;
            Phase = HandPhase.Ante;
        }

        // ------------------------------------------------------------------ 아이템 (CLAUDE.md 4-8)

        public bool ItemsEnabled => _items != null;

        /// <summary>이번 판에 박카스 효과가 걸렸는지 (양쪽이 모두 써도 2배 한 번).</summary>
        public bool BacchusActive { get; private set; }

        /// <summary>이번 판에 이 자리가 쓴 아이템 (한 판에 1개만).</summary>
        public ItemType? GetUsedItem(Seat seat)
        {
            return _usedItems[(int)seat];
        }

        /// <summary>viewer가 담배로 엿본 상대 카드 (없으면 null). AI는 이 카드만 확정 정보로 쓸 수 있다.</summary>
        public Card GetPeekedCard(Seat viewer)
        {
            return _peeked[(int)viewer];
        }

        /// <summary>
        /// 지금 이 아이템을 쓸 수 있는지: 자기 베팅 차례에 행동하기 전, 한 판에 1개, 가지고 있을 때.
        /// 담배는 상대 카드가 공개되기 전(베팅 중)이어야 한다. 라이터는 목숨(판돈에 건 촛불 포함)이 처음 개수보다 적을 때만.
        /// </summary>
        public bool CanUseItem(Seat seat, ItemType item)
        {
            if (_items == null || !IsBetting || CurrentRound.CurrentActor != seat || _usedItems[(int)seat].HasValue || !_items.Contains(seat, item))
            {
                return false;
            }

            return item != ItemType.Lighter || _candles.CanAddCandle(seat);
        }

        /// <summary>지금 쓸 수 있는 아이템 목록 (중복 없음).</summary>
        public IReadOnlyList<ItemType> GetUsableItems(Seat seat)
        {
            var usable = new List<ItemType>(3);
            foreach (ItemType item in new[] { ItemType.Lighter, ItemType.Cigarette, ItemType.Bacchus })
            {
                if (CanUseItem(seat, item))
                {
                    usable.Add(item);
                }
            }

            return usable;
        }

        public ItemUse UseItem(Seat seat, ItemType item, IRandom random)
        {
            if (!CanUseItem(seat, item))
            {
                throw new InvalidOperationException(seat + "은(는) 지금 " + item + "을(를) 쓸 수 없다.");
            }

            _items.Remove(seat, item);
            _usedItems[(int)seat] = item;
            Card peeked = null;
            int peekedIndex = -1;
            switch (item)
            {
                case ItemType.Lighter:
                    _candles.AddCandle(seat);
                    break;
                case ItemType.Cigarette:
                    if (random == null)
                    {
                        throw new ArgumentNullException(nameof(random));
                    }

                    List<Card> opponentCards = _holeCards[(int)seat.Other()];
                    peekedIndex = random.Next(opponentCards.Count);
                    peeked = opponentCards[peekedIndex];
                    _peeked[(int)seat] = peeked;
                    break;
                default:
                    BacchusActive = true;
                    break;
            }

            return new ItemUse(seat, item, peeked, peekedIndex);
        }

        /// <summary>이번 판의 선 (카드를 먼저 받고 베팅도 먼저 한다).</summary>
        public Seat First { get; }

        /// <summary>이번 판의 후.</summary>
        public Seat Second => First.Other();

        /// <summary>사신전 특수 규칙: 공용 카드를 두 번째 베팅 뒤에 공개한다.</summary>
        public bool CommunityAfterSecondBetting { get; }

        public HandPhase Phase { get; private set; }

        public bool IsComplete => Phase == HandPhase.Complete;

        public bool IsBetting => Phase == HandPhase.FirstBetting || Phase == HandPhase.SecondBetting;

        /// <summary>공개된 공용 카드 (아직 공개 전이면 null).</summary>
        public Card Community { get; private set; }

        public BettingRound FirstRound { get; private set; }

        public BettingRound SecondRound { get; private set; }

        /// <summary>진행 중인 베팅 라운드 (베팅 단계가 아니면 null).</summary>
        public BettingRound CurrentRound
        {
            get
            {
                if (Phase == HandPhase.FirstBetting)
                {
                    return FirstRound;
                }

                if (Phase == HandPhase.SecondBetting)
                {
                    return SecondRound;
                }

                return null;
            }
        }

        /// <summary>배분된 순서 그대로의 기록.</summary>
        public IReadOnlyList<DealtCard> DealOrder => _dealOrder;

        /// <summary>판 결과 (끝나기 전에는 null).</summary>
        public HandResult Result { get; private set; }

        public CandleLedger Candles => _candles;

        /// <summary>
        /// 이 자리의 비공개 카드. 표시·판정용이며, AI는 상대(주인공) 카드를 여기서 읽으면 안 된다 (CLAUDE.md 5-1).
        /// </summary>
        public IReadOnlyList<Card> GetHoleCards(Seat seat)
        {
            return _holeCards[(int)seat];
        }

        /// <summary>베팅이 아닌 단계를 한 단계 진행한다 (참가비 / 배분 / 공용 카드 공개 / 쇼다운).</summary>
        public void Advance()
        {
            switch (Phase)
            {
                case HandPhase.Ante:
                    _candles.Bet(First, AnteAmount);
                    _candles.Bet(Second, AnteAmount);
                    Phase = HandPhase.Deal;
                    break;

                case HandPhase.Deal:
                    for (int i = 0; i < HoleCardCount; i++)
                    {
                        DealTo(First);
                        DealTo(Second);
                    }

                    FirstRound = new BettingRound(First, _candles);
                    Phase = HandPhase.FirstBetting;
                    break;

                case HandPhase.RevealCommunity:
                    Community = _deck.Draw();
                    if (CommunityAfterSecondBetting)
                    {
                        Phase = HandPhase.Showdown;
                    }
                    else
                    {
                        StartSecondRound();
                    }

                    break;

                case HandPhase.Showdown:
                    ResolveShowdown();
                    break;

                case HandPhase.FirstBetting:
                case HandPhase.SecondBetting:
                    throw new InvalidOperationException("베팅 단계에서는 Bet()으로 진행해야 한다.");

                default:
                    throw new InvalidOperationException("이미 끝난 판이다.");
            }
        }

        /// <summary>베팅 단계에서 actor가 행동한다. 라운드가 끝나면 다음 단계로 넘어간다.</summary>
        public BetRecord Bet(Seat actor, BetAction action)
        {
            BettingRound round = CurrentRound;
            if (round == null)
            {
                throw new InvalidOperationException("지금은 베팅 단계가 아니다: " + Phase);
            }

            BetRecord record = round.Apply(actor, action);
            if (round.IsComplete)
            {
                OnRoundComplete(round);
            }

            return record;
        }

        private void DealTo(Seat seat)
        {
            Card card = _deck.Draw();
            _holeCards[(int)seat].Add(card);
            _dealOrder.Add(new DealtCard(seat, card));
        }

        private void StartSecondRound()
        {
            SecondRound = new BettingRound(First, _candles);
            Phase = HandPhase.SecondBetting;
        }

        private void OnRoundComplete(BettingRound round)
        {
            if (round.FoldedBy.HasValue)
            {
                Seat folder = round.FoldedBy.Value;
                Settle(HandEndReason.Fold, folder.Other(), folder, null, null);
                return;
            }

            if (Phase == HandPhase.FirstBetting)
            {
                if (CommunityAfterSecondBetting)
                {
                    StartSecondRound();
                }
                else
                {
                    Phase = HandPhase.RevealCommunity;
                }
            }
            else
            {
                Phase = CommunityAfterSecondBetting ? HandPhase.RevealCommunity : HandPhase.Showdown;
            }
        }

        private void ResolveShowdown()
        {
            List<Card> playerCards = _holeCards[(int)Seat.Player];
            List<Card> opponentCards = _holeCards[(int)Seat.Opponent];
            HandValue playerHand = HandEvaluator.Evaluate(playerCards[0], playerCards[1], Community);
            HandValue opponentHand = HandEvaluator.Evaluate(opponentCards[0], opponentCards[1], Community);

            int comparison = playerHand.CompareTo(opponentHand);
            Seat? winner = null;
            if (comparison > 0)
            {
                winner = Seat.Player;
            }
            else if (comparison < 0)
            {
                winner = Seat.Opponent;
            }

            Settle(HandEndReason.Showdown, winner, null, playerHand, opponentHand);
        }

        /// <summary>
        /// 판돈 정산. 박카스: 승자가 판돈을 가져간 뒤, 패자가 판돈에 건 촛불 수만큼 추가로 승자에게 넘긴다
        /// (모자라면 남은 촛불 전부). 무승부면 추가 정산 없음 (CLAUDE.md 4-8).
        /// </summary>
        private void Settle(HandEndReason reason, Seat? winner, Seat? folder, HandValue? playerHand, HandValue? opponentHand)
        {
            int pot = _candles.Pot;
            int extra = 0;
            if (winner.HasValue)
            {
                Seat loser = winner.Value.Other();
                int loserCommitted = _candles.GetCommitted(loser);
                _candles.AwardPot(winner.Value);
                if (BacchusActive)
                {
                    extra = _candles.Transfer(loser, winner.Value, loserCommitted);
                }
            }
            else
            {
                _candles.SplitPot();
            }

            Result = new HandResult(reason, winner, folder, pot, playerHand, opponentHand, extra);
            Phase = HandPhase.Complete;
        }
    }
}

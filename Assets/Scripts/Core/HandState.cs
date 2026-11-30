using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    public enum HandPhase
    {
        Deal,

        FirstBetting,

        RevealCommunity,

        SecondBetting,

        Showdown,

        Firing,

        Complete,
    }

    public enum HandEndReason
    {
        Fold,
        Showdown,
    }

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

    public sealed class HandResult
    {
        private readonly int[] _granted = new int[2];

        internal HandResult(HandEndReason reason, Seat? winner, Seat? foldedBy, int pot, HandValue? playerHand, HandValue? opponentHand)
        {
            Reason = reason;
            Winner = winner;
            FoldedBy = foldedBy;
            Pot = pot;
            PlayerHand = playerHand;
            OpponentHand = opponentHand;
        }

        public HandEndReason Reason { get; }

        public Seat? Winner { get; }

        public bool IsSplit => !Winner.HasValue;

        public Seat? FoldedBy { get; }

        public int Pot { get; }

        public HandValue? PlayerHand { get; }

        public HandValue? OpponentHand { get; }

        public ShotResult Shot { get; internal set; }

        public int GetGranted(Seat seat)
        {
            return _granted[(int)seat];
        }

        internal void SetGranted(Seat seat, int amount)
        {
            _granted[(int)seat] = amount;
        }

        public HandValue? GetHand(Seat seat)
        {
            return seat == Seat.Player ? PlayerHand : OpponentHand;
        }
    }

    public sealed class HandState
    {
        public const int HoleCardCount = 2;

        private readonly CandleLedger _candles;
        private readonly BulletLedger _bullets;
        private readonly Deck _deck;
        private readonly ItemInventory _items;
        private readonly RuleConfig _rules;
        private readonly List<Card>[] _holeCards = { new List<Card>(HoleCardCount), new List<Card>(HoleCardCount) };
        private readonly List<DealtCard> _dealOrder = new List<DealtCard>(HoleCardCount * 2);
        private readonly bool[,] _used = new bool[2, 3];
        private readonly Card[] _peeked = new Card[2];
        private readonly bool[] _foldAllowed = { true, true };

        public HandState(Seat first, CandleLedger candles, BulletLedger bullets, Deck deck, bool communityAfterSecondBetting, ItemInventory items = null, RuleConfig rules = null, IReadOnlyList<bool> foldAllowed = null)
        {
            if (foldAllowed != null)
            {
                _foldAllowed[0] = foldAllowed[0];
                _foldAllowed[1] = foldAllowed[1];
            }

            _candles = candles ?? throw new ArgumentNullException(nameof(candles));
            _bullets = bullets ?? throw new ArgumentNullException(nameof(bullets));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            if (bullets.Pot != 0)
            {
                throw new InvalidOperationException("이전 판의 판돈이 정산되지 않았다: " + bullets.Pot);
            }

            First = first;
            CommunityAfterSecondBetting = communityAfterSecondBetting;
            _items = items;
            _rules = rules ?? RuleConfig.Default;
            Phase = HandPhase.Deal;
        }

        public bool IsFoldAllowed(Seat seat)
        {
            return _foldAllowed[(int)seat];
        }

        public Seat First { get; }

        public Seat Second => First.Other();

        public bool CommunityAfterSecondBetting { get; }

        public HandPhase Phase { get; private set; }

        public bool IsComplete => Phase == HandPhase.Complete;

        public bool IsBetting => Phase == HandPhase.FirstBetting || Phase == HandPhase.SecondBetting;

        public bool IsAwaitingShot => Phase == HandPhase.Firing;

        public Seat? Shooter => Phase == HandPhase.Firing ? Result.Winner : null;

        public Card Community { get; private set; }

        public BettingRound FirstRound { get; private set; }

        public BettingRound SecondRound { get; private set; }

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

        public IReadOnlyList<DealtCard> DealOrder => _dealOrder;

        public HandResult Result { get; private set; }

        public CandleLedger Candles => _candles;

        public BulletLedger Bullets => _bullets;

        public RuleConfig Rules => _rules;

        public IReadOnlyList<Card> GetHoleCards(Seat seat)
        {
            return _holeCards[(int)seat];
        }


        public void Advance()
        {
            switch (Phase)
            {
                case HandPhase.Deal:
                    for (int i = 0; i < HoleCardCount; i++)
                    {
                        DealTo(First);
                        DealTo(Second);
                    }

                    FirstRound = new BettingRound(First, _bullets, _rules.MaxRaisesPerRound, _foldAllowed);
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

                case HandPhase.Firing:
                    throw new InvalidOperationException("발사 단계에서는 Fire()로 진행해야 한다.");

                default:
                    throw new InvalidOperationException("이미 끝난 판이다.");
            }
        }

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


        public bool IsFoldShot => Phase == HandPhase.Firing && Result.Reason == HandEndReason.Fold;

        public int MaxLoad
        {
            get
            {
                Seat? shooter = Shooter;
                if (!shooter.HasValue)
                {
                    return 0;
                }

                int max = Math.Min(Revolver.Chambers, _bullets.Get(shooter.Value));
                return IsFoldShot ? Math.Min(max, _rules.FoldShotMaxLoad) : max;
            }
        }

        public void DeclineShot()
        {
            if (!IsFoldShot)
            {
                throw new InvalidOperationException("포기한 상대를 쏠 때만 쏘지 않을 수 있다 (쇼다운 승자는 반드시 쏜다).");
            }

            Finish();
        }

        public int PullCount
        {
            get
            {
                Seat? shooter = Shooter;
                return 1 + (shooter.HasValue && HasUsed(shooter.Value, ItemType.Stimulant) ? 1 : 0);
            }
        }

        public ShotResult Fire(int load, IRandom random)
        {
            if (Phase != HandPhase.Firing)
            {
                throw new InvalidOperationException("지금은 발사 단계가 아니다: " + Phase);
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (load < 1 || load > MaxLoad)
            {
                throw new ArgumentOutOfRangeException(nameof(load), load, "장전은 1~" + MaxLoad + "발.");
            }

            Seat shooter = Result.Winner.Value;
            Seat target = shooter.Other();
            int pullCount = PullCount;
            _bullets.Spend(shooter, load);
            bool[] chambers = Revolver.Load(load, random);
            int start = random.Next(Revolver.Chambers);
            var pulls = new List<bool>(pullCount);
            int lost = 0;
            for (int i = 0; i < pullCount; i++)
            {
                bool hit = chambers[(start + i) % Revolver.Chambers];
                pulls.Add(hit);
                if (hit && _candles.Extinguish(target))
                {
                    lost++;
                }

                if (_candles.Get(target) == 0)
                {
                    break;
                }
            }

            var shot = new ShotResult(shooter, load, chambers, start, pulls, lost, pullCount > 1);
            Result.Shot = shot;
            Finish();
            return shot;
        }


        public bool ItemsEnabled => _items != null;

        public bool HasUsed(Seat seat, ItemType item)
        {
            return _used[(int)seat, (int)item];
        }

        public bool HasUsedAny(Seat seat)
        {
            foreach (ItemType item in ItemTypeExtensions.All)
            {
                if (HasUsed(seat, item))
                {
                    return true;
                }
            }

            return false;
        }

        public Card GetPeekedCard(Seat viewer)
        {
            return _peeked[(int)viewer];
        }

        public bool CanUseItem(Seat seat, ItemType item)
        {
            if (_items == null || HasUsed(seat, item) || !_items.Contains(seat, item))
            {
                return false;
            }

            switch (item)
            {
                case ItemType.Stimulant:
                    return Phase == HandPhase.Firing && Shooter == seat && !IsFoldShot;
                case ItemType.Lighter:
                    return IsBetting && CurrentRound.CurrentActor == seat && _candles.CanRelight(seat);
                default:
                    return IsBetting && CurrentRound.CurrentActor == seat;
            }
        }

        public IReadOnlyList<ItemType> GetUsableItems(Seat seat)
        {
            var usable = new List<ItemType>(3);
            foreach (ItemType item in ItemTypeExtensions.All)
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
            _used[(int)seat, (int)item] = true;
            Card peeked = null;
            int peekedIndex = -1;
            switch (item)
            {
                case ItemType.Lighter:
                    _candles.Relight(seat);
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
            }

            return new ItemUse(seat, item, peeked, peekedIndex);
        }


        private void DealTo(Seat seat)
        {
            Card card = _deck.Draw();
            _holeCards[(int)seat].Add(card);
            _dealOrder.Add(new DealtCard(seat, card));
        }

        private void StartSecondRound()
        {
            SecondRound = new BettingRound(First, _bullets, _rules.MaxRaisesPerRound, _foldAllowed);
            Phase = HandPhase.SecondBetting;
        }

        private void OnRoundComplete(BettingRound round)
        {
            if (round.FoldedBy.HasValue)
            {
                Seat folder = round.FoldedBy.Value;
                int pot = _bullets.Pot;
                _bullets.AwardPot(folder.Other());
                Result = new HandResult(HandEndReason.Fold, folder.Other(), folder, pot, null, null);

                if (_rules.FoldShotMaxLoad > 0 && _bullets.Get(folder.Other()) > 0 && _candles.Get(folder) > 0)
                {
                    Phase = HandPhase.Firing;
                    return;
                }

                Finish();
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

            int pot = _bullets.Pot;
            if (winner.HasValue)
            {
                _bullets.AwardPot(winner.Value);
            }
            else
            {
                _bullets.ReturnPot();
            }

            Result = new HandResult(HandEndReason.Showdown, winner, null, pot, playerHand, opponentHand);

            if (winner.HasValue && _bullets.Get(winner.Value) > 0 && _candles.Get(winner.Value.Other()) > 0)
            {
                Phase = HandPhase.Firing;
            }
            else
            {
                Finish();
            }
        }

        private void Finish()
        {
            foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
            {
                int amount = Result.FoldedBy == seat ? _rules.BulletsAfterFold : _rules.BulletsPerHand;
                _bullets.Grant(seat, amount);
                Result.SetGranted(seat, amount);
            }

            Phase = HandPhase.Complete;
        }
    }
}

using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>
    /// 한 판의 진행 단계 (CLAUDE.md 4-4). 베팅 단계는 Bet(), 발사 단계는 Fire(), 나머지는 Advance()로 진행한다.
    /// </summary>
    public enum HandPhase
    {
        /// <summary>다음 Advance(): 선 → 후 → 선 → 후 순서로 2장씩 배분 (참가비 없음).</summary>
        Deal,

        /// <summary>첫 번째 베팅. Bet()을 기다린다.</summary>
        FirstBetting,

        /// <summary>다음 Advance(): 공용 카드 1장 공개.</summary>
        RevealCommunity,

        /// <summary>두 번째 베팅. Bet()을 기다린다.</summary>
        SecondBetting,

        /// <summary>다음 Advance(): 쇼다운 (족보 판정, 걸린 총알 정산).</summary>
        Showdown,

        /// <summary>
        /// 이긴 쪽이 리볼버로 진 쪽을 쏜다. Fire()를 기다린다.
        /// 쇼다운 승자는 반드시 쏜다 (1~6발, 각성제 가능). 상대가 포기했으면 쏠지 말지 고른다 (최대 1발, 안 쏘면 DeclineShot()).
        /// </summary>
        Firing,

        /// <summary>판이 끝났다 (총알 지급까지). Result를 확인한다.</summary>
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

    /// <summary>한 판의 결과. 쇼다운 직후(발사 전)부터 채워지고, 발사·총알 지급까지 끝나면 완성된다.</summary>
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

        /// <summary>이긴 자리 (포기한 쪽의 상대, 또는 쇼다운 승자). 무승부면 null.</summary>
        public Seat? Winner { get; }

        public bool IsSplit => !Winner.HasValue;

        /// <summary>포기한 자리 (포기로 끝나지 않았으면 null).</summary>
        public Seat? FoldedBy { get; }

        /// <summary>정산된 판돈 (총알).</summary>
        public int Pot { get; }

        /// <summary>쇼다운 때의 주인공 족보 (포기로 끝났으면 null — 카드 공개 없음).</summary>
        public HandValue? PlayerHand { get; }

        /// <summary>쇼다운 때의 상대 족보 (포기로 끝났으면 null — 카드 공개 없음).</summary>
        public HandValue? OpponentHand { get; }

        /// <summary>이긴 쪽의 발사 (무승부, 또는 포기한 상대를 쏘지 않았으면 null).</summary>
        public ShotResult Shot { get; internal set; }

        /// <summary>판이 끝날 때 이 자리가 받은 총알 (+3, 포기한 쪽은 +2).</summary>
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

    /// <summary>
    /// 한 판 (CLAUDE.md 4-4, 총알 룰렛): 배분 → 첫 번째 베팅 → 공용 카드 공개 → 두 번째 베팅 → 쇼다운 → 발사 → 총알 지급.
    /// 사신전 특수 규칙(communityAfterSecondBetting)이면 공용 카드를 두 번째 베팅이 끝난 뒤에 공개한다.
    /// 베팅 중 누군가 포기하면 걸린 총알은 상대가 가져가고 카드는 공개하지 않는다. 이긴 쪽은 원하면 최대 1발로 쏠 수 있다
    /// (RuleConfig.FoldShotMaxLoad, 각성제 불가). 무승부면 걸린 총알을 각자 돌려받고 발사는 없다.
    /// </summary>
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

        /// <param name="foldAllowed">자리별로 이번 판에 포기할 수 있는지 (세 판 연속 포기 금지). null이면 둘 다 가능.</param>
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

        /// <summary>이 자리가 이번 판에 포기할 수 있는지 (두 판 연속 포기했으면 못 한다).</summary>
        public bool IsFoldAllowed(Seat seat)
        {
            return _foldAllowed[(int)seat];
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

        /// <summary>이긴 쪽의 발사(또는 포기한 상대를 쏠지 고르기)를 기다리는 중인지.</summary>
        public bool IsAwaitingShot => Phase == HandPhase.Firing;

        /// <summary>쏠 자리 (발사 단계가 아니면 null).</summary>
        public Seat? Shooter => Phase == HandPhase.Firing ? Result.Winner : null;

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

        /// <summary>판 결과. 쇼다운(또는 포기) 전에는 null, 발사 단계에서는 발사 전 결과.</summary>
        public HandResult Result { get; private set; }

        public CandleLedger Candles => _candles;

        public BulletLedger Bullets => _bullets;

        public RuleConfig Rules => _rules;

        /// <summary>
        /// 이 자리의 비공개 카드. 표시·판정용이며, AI는 상대(주인공) 카드를 여기서 읽으면 안 된다 (CLAUDE.md 5-1).
        /// </summary>
        public IReadOnlyList<Card> GetHoleCards(Seat seat)
        {
            return _holeCards[(int)seat];
        }

        // ------------------------------------------------------------------ 진행

        /// <summary>베팅·발사가 아닌 단계를 한 단계 진행한다 (배분 / 공용 카드 공개 / 쇼다운).</summary>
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

        // ------------------------------------------------------------------ 발사 (CLAUDE.md 4-9)

        /// <summary>포기한 상대를 쏠지 고르는 중인지 (쏘지 않아도 된다, 최대 FoldShotMaxLoad발, 각성제 불가).</summary>
        public bool IsFoldShot => Phase == HandPhase.Firing && Result.Reason == HandEndReason.Fold;

        /// <summary>
        /// 쏠 자리가 장전할 수 있는 최대 수: 6발 (가진 총알이 적으면 가진 만큼).
        /// 포기한 상대를 쏠 때는 RuleConfig.FoldShotMaxLoad (기본 1발)까지.
        /// </summary>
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

        /// <summary>
        /// 포기한 상대를 쏘지 않기로 한다 (총알을 아낀다). 판이 끝나고 총알을 지급한다.
        /// 쇼다운 승자는 반드시 쏴야 하므로 쓸 수 없다.
        /// </summary>
        public void DeclineShot()
        {
            if (!IsFoldShot)
            {
                throw new InvalidOperationException("포기한 상대를 쏠 때만 쏘지 않을 수 있다 (쇼다운 승자는 반드시 쏜다).");
            }

            Finish();
        }

        /// <summary>이번 발사에서 방아쇠를 당길 횟수 (1 + 이번 판에 쓴 각성제).</summary>
        public int PullCount
        {
            get
            {
                Seat? shooter = Shooter;
                return 1 + (shooter.HasValue && HasUsed(shooter.Value, ItemType.Stimulant) ? 1 : 0);
            }
        }

        /// <summary>
        /// 이긴 쪽이 load발(1~MaxLoad)을 넣고 실린더를 돌려 진 쪽에게 쏜다.
        /// 맞을 때마다 패자 촛불 -1 (각성제로 두 번째 방아쇠도 맞으면 -1 더, 패자 촛불이 0이 되면 멈춘다).
        /// 넣은 총알은 맞았든 아니든 모두 사라진다. 발사 뒤 총알 지급까지 마치고 판이 끝난다.
        /// </summary>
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

        // ------------------------------------------------------------------ 아이템 (CLAUDE.md 4-8)

        public bool ItemsEnabled => _items != null;

        /// <summary>이번 판에 이 자리가 item을 썼는지 (같은 종류는 한 판에 1번).</summary>
        public bool HasUsed(Seat seat, ItemType item)
        {
            return _used[(int)seat, (int)item];
        }

        /// <summary>이번 판에 이 자리가 아이템을 하나라도 썼는지.</summary>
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

        /// <summary>viewer가 담배로 엿본 상대 카드 (없으면 null). AI는 이 카드만 확정 정보로 쓸 수 있다.</summary>
        public Card GetPeekedCard(Seat viewer)
        {
            return _peeked[(int)viewer];
        }

        /// <summary>
        /// 지금 이 아이템을 쓸 수 있는지: 가지고 있고, 이번 판에 같은 종류를 쓰지 않았을 때.
        /// 담배·라이터는 자기 베팅 차례에 (라이터는 꺼진 촛불이 있을 때만), 각성제는 쇼다운에서 이겨 쏘기 직전에.
        /// 종류가 다르면 한 차례에 여러 개를 쓸 수 있다.
        /// </summary>
        public bool CanUseItem(Seat seat, ItemType item)
        {
            if (_items == null || HasUsed(seat, item) || !_items.Contains(seat, item))
            {
                return false;
            }

            switch (item)
            {
                case ItemType.Stimulant:
                    return Phase == HandPhase.Firing && Shooter == seat && !IsFoldShot; // 포기한 상대에게는 방아쇠 한 번뿐
                case ItemType.Lighter:
                    return IsBetting && CurrentRound.CurrentActor == seat && _candles.CanRelight(seat);
                default:
                    return IsBetting && CurrentRound.CurrentActor == seat;
            }
        }

        /// <summary>지금 쓸 수 있는 아이템 목록 (중복 없음, 라이터·담배·각성제 순).</summary>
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

            // 각성제는 PullCount로 반영된다 (Fire에서 방아쇠 +1)
            return new ItemUse(seat, item, peeked, peekedIndex);
        }

        // ------------------------------------------------------------------ 내부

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

                // 이긴 쪽은 원하면 포기한 상대를 최대 1발로 쏠 수 있다 (총알이 없거나 설정이 0이면 생략)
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

            // 쇼다운 승자는 반드시 쏜다 (총알이 한 발도 없거나 패자가 이미 쓰러져 있으면 생략)
            if (winner.HasValue && _bullets.Get(winner.Value) > 0 && _candles.Get(winner.Value.Other()) > 0)
            {
                Phase = HandPhase.Firing;
            }
            else
            {
                Finish();
            }
        }

        /// <summary>판 종료: 각자 총알 +3 (포기한 쪽은 +2).</summary>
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

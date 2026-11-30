using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    public enum OpponentId
    {
        Player2 = 0,
        Player3 = 1,
        Player4 = 2,
        Reaper = 3,
    }

    public enum MatchOutcome
    {
        InProgress,
        PlayerWon,
        PlayerLost,
    }

    public sealed class MatchConfig
    {
        public MatchConfig(int playerStartingCandles, int opponentStartingCandles, bool communityAfterSecondBetting, bool itemsEnabled = true, RuleConfig rules = null)
        {
            ItemsEnabled = itemsEnabled;
            if (playerStartingCandles < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(playerStartingCandles), playerStartingCandles, "시작 촛불은 1개 이상이어야 한다.");
            }

            if (opponentStartingCandles < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(opponentStartingCandles), opponentStartingCandles, "시작 촛불은 1개 이상이어야 한다.");
            }

            PlayerStartingCandles = playerStartingCandles;
            OpponentStartingCandles = opponentStartingCandles;
            CommunityAfterSecondBetting = communityAfterSecondBetting;
            Rules = rules ?? RuleConfig.Default;
        }

        public int PlayerStartingCandles { get; }

        public int OpponentStartingCandles { get; }

        public bool CommunityAfterSecondBetting { get; }

        public bool ItemsEnabled { get; }

        public RuleConfig Rules { get; }

        public static MatchConfig For(OpponentId opponent, RuleConfig rules = null)
        {
            rules = rules ?? RuleConfig.Default;
            return new MatchConfig(rules.PlayerCandles, rules.GetOpponentCandles(opponent), opponent == OpponentId.Reaper, true, rules);
        }
    }

    public sealed class MatchState
    {
        private readonly IRandom _random;
        private readonly Func<Deck> _deckFactory;
        private readonly ItemConfig _itemConfig;
        private readonly List<ItemGrant> _lastGrants = new List<ItemGrant>(2);
        private readonly int[] _consecutiveFolds = new int[2];

        public MatchState(MatchConfig config, IRandom random)
            : this(config, random, null, null)
        {
        }

        public MatchState(MatchConfig config, IRandom random, Func<Deck> deckFactory)
            : this(config, random, deckFactory, null)
        {
        }

        public MatchState(MatchConfig config, IRandom random, Func<Deck> deckFactory, ItemConfig itemConfig)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _deckFactory = deckFactory ?? (() => Deck.CreateShuffled(_random));
            _itemConfig = itemConfig ?? ItemConfig.Default;
            Candles = new CandleLedger(config.PlayerStartingCandles, config.OpponentStartingCandles);
            Bullets = new BulletLedger(config.Rules.StartingBullets, config.Rules.StartingBullets);
            Items = config.ItemsEnabled ? new ItemInventory(_itemConfig.MaxHeld) : null;
        }

        public MatchConfig Config { get; }

        public CandleLedger Candles { get; }

        public BulletLedger Bullets { get; }

        public ItemInventory Items { get; }

        public IReadOnlyList<ItemGrant> LastGrants => _lastGrants;

        public int GetConsecutiveFolds(Seat seat)
        {
            return _consecutiveFolds[(int)seat];
        }

        public bool CanFoldNextHand(Seat seat)
        {
            int limit = Config.Rules.MaxConsecutiveFolds;
            return limit <= 0 || _consecutiveFolds[(int)seat] < limit;
        }

        public TurnOrderResult Order { get; private set; }

        public HandState CurrentHand { get; private set; }

        public int HandsStarted { get; private set; }

        public MatchOutcome Outcome
        {
            get
            {
                if (CurrentHand != null && !CurrentHand.IsComplete)
                {
                    return MatchOutcome.InProgress;
                }

                if (Candles.Get(Seat.Opponent) == 0)
                {
                    return MatchOutcome.PlayerWon;
                }

                if (Candles.Get(Seat.Player) == 0)
                {
                    return MatchOutcome.PlayerLost;
                }

                return MatchOutcome.InProgress;
            }
        }

        public bool IsOver => Outcome != MatchOutcome.InProgress;

        public TurnOrderResult DecideTurnOrder()
        {
            if (Order != null)
            {
                throw new InvalidOperationException("순서는 승부 시작 시 한 번만 정한다.");
            }

            Order = TurnOrder.Decide(_random);
            return Order;
        }

        public Seat GetFirstSeatForHand(int handNumber)
        {
            if (Order == null)
            {
                throw new InvalidOperationException("순서를 먼저 정해야 한다.");
            }

            return TurnOrder.FirstForHand(Order.First, handNumber);
        }

        public HandState StartNextHand()
        {
            if (Order == null)
            {
                throw new InvalidOperationException("순서를 먼저 정해야 한다.");
            }

            if (CurrentHand != null && !CurrentHand.IsComplete)
            {
                throw new InvalidOperationException("아직 끝나지 않은 판이 있다.");
            }

            if (IsOver)
            {
                throw new InvalidOperationException("이미 끝난 승부다: " + Outcome);
            }

            if (CurrentHand != null)
            {
                foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
                {
                    _consecutiveFolds[(int)seat] = CurrentHand.Result.FoldedBy == seat ? _consecutiveFolds[(int)seat] + 1 : 0;
                }
            }

            HandsStarted++;
            _lastGrants.Clear();
            if (Items != null)
            {
                foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
                {
                    ItemType item = _itemConfig.Roll(_random);
                    _lastGrants.Add(new ItemGrant(seat, item, Items.TryAdd(seat, item)));
                }
            }

            var foldAllowed = new[] { CanFoldNextHand(Seat.Player), CanFoldNextHand(Seat.Opponent) };
            CurrentHand = new HandState(GetFirstSeatForHand(HandsStarted), Candles, Bullets, _deckFactory(), Config.CommunityAfterSecondBetting, Items, Config.Rules, foldAllowed);
            return CurrentHand;
        }
    }
}

using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>주인공의 상대 (CLAUDE.md 3장). 연전 순서대로 정의한다.</summary>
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

    /// <summary>승부 설정 (CLAUDE.md 4-2, 4-4).</summary>
    public sealed class MatchConfig
    {
        public const int PlayerCandles = 5;
        public const int NormalOpponentCandles = 5;
        public const int ReaperCandles = 7;

        public MatchConfig(int playerStartingCandles, int opponentStartingCandles, bool communityAfterSecondBetting, bool itemsEnabled = false)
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
        }

        public int PlayerStartingCandles { get; }

        public int OpponentStartingCandles { get; }

        /// <summary>사신전 특수 규칙: 공용 카드를 두 번째 베팅이 끝난 뒤에 공개한다.</summary>
        public bool CommunityAfterSecondBetting { get; }

        /// <summary>아이템 사용 여부. 플레이어 2전은 규칙을 익히는 튜토리얼이라 아이템이 없다 (CLAUDE.md 4-8).</summary>
        public bool ItemsEnabled { get; }

        /// <summary>상대별 기본 설정. 주인공 5개, 플레이어 2·3·4 각 5개, 사신 7개 + 특수 규칙, 플레이어 3부터 아이템.</summary>
        public static MatchConfig For(OpponentId opponent)
        {
            bool items = opponent != OpponentId.Player2;
            if (opponent == OpponentId.Reaper)
            {
                return new MatchConfig(PlayerCandles, ReaperCandles, true, items);
            }

            return new MatchConfig(PlayerCandles, NormalOpponentCandles, false, items);
        }
    }

    /// <summary>
    /// 상대 한 명과의 승부 (여러 판). 촛불은 승부마다 초기화되며,
    /// 판이 끝난 직후 상대 촛불이 0이면 승리, 내 촛불이 0이면 패배다 (CLAUDE.md 4-2).
    /// "다시 도전"은 같은 설정으로 MatchState를 새로 만들면 된다.
    /// </summary>
    public sealed class MatchState
    {
        private readonly IRandom _random;
        private readonly Func<Deck> _deckFactory;
        private readonly ItemConfig _itemConfig;
        private readonly List<ItemGrant> _lastGrants = new List<ItemGrant>(2);

        public MatchState(MatchConfig config, IRandom random)
            : this(config, random, null, null)
        {
        }

        public MatchState(MatchConfig config, IRandom random, Func<Deck> deckFactory)
            : this(config, random, deckFactory, null)
        {
        }

        /// <param name="deckFactory">판마다 쓸 덱을 만드는 함수. null이면 22장을 새로 섞는다 (테스트에서 덱을 지정할 때 사용).</param>
        /// <param name="itemConfig">아이템 확률·보유 한도. null이면 기획서 기본값.</param>
        public MatchState(MatchConfig config, IRandom random, Func<Deck> deckFactory, ItemConfig itemConfig)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _deckFactory = deckFactory ?? (() => Deck.CreateShuffled(_random));
            _itemConfig = itemConfig ?? ItemConfig.Default;
            Candles = new CandleLedger(config.PlayerStartingCandles, config.OpponentStartingCandles);
            Items = config.ItemsEnabled ? new ItemInventory(_itemConfig.MaxHeld) : null;
        }

        public MatchConfig Config { get; }

        public CandleLedger Candles { get; }

        /// <summary>양쪽 아이템 (아이템이 없는 승부면 null).</summary>
        public ItemInventory Items { get; }

        /// <summary>마지막 판 시작 때 받은 아이템 (연출용).</summary>
        public IReadOnlyList<ItemGrant> LastGrants => _lastGrants;

        /// <summary>순서 정하기 결과 (아직 안 했으면 null).</summary>
        public TurnOrderResult Order { get; private set; }

        /// <summary>현재(또는 마지막) 판. 아직 시작 전이면 null.</summary>
        public HandState CurrentHand { get; private set; }

        /// <summary>지금까지 시작한 판 수 (현재 판 번호).</summary>
        public int HandsStarted { get; private set; }

        /// <summary>승부 결과. 판이 진행 중이면 촛불이 0이어도(올인) 아직 InProgress다.</summary>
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

        /// <summary>승부 시작 시 1회: 순서를 정한다.</summary>
        public TurnOrderResult DecideTurnOrder()
        {
            if (Order != null)
            {
                throw new InvalidOperationException("순서는 승부 시작 시 한 번만 정한다.");
            }

            Order = TurnOrder.Decide(_random);
            return Order;
        }

        /// <summary>handNumber번째 판(1부터)의 선. 판마다 선/후가 번갈아 바뀐다.</summary>
        public Seat GetFirstSeatForHand(int handNumber)
        {
            if (Order == null)
            {
                throw new InvalidOperationException("순서를 먼저 정해야 한다.");
            }

            return TurnOrder.FirstForHand(Order.First, handNumber);
        }

        /// <summary>새 판을 시작한다. 덱은 매 판 새로 섞는다.</summary>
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

            HandsStarted++;
            _lastGrants.Clear();
            if (Items != null)
            {
                // 매 판 시작 시 각자 1개를 무작위로 받는다. 보유 한도가 차면 새로 받은 것을 버린다.
                foreach (Seat seat in new[] { Seat.Player, Seat.Opponent })
                {
                    ItemType item = _itemConfig.Roll(_random);
                    _lastGrants.Add(new ItemGrant(seat, item, Items.TryAdd(seat, item)));
                }
            }

            CurrentHand = new HandState(GetFirstSeatForHand(HandsStarted), Candles, _deckFactory(), Config.CommunityAfterSecondBetting, Items);
            return CurrentHand;
        }
    }
}

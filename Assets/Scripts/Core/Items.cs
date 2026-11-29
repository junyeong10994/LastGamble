using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>아이템 3종 (CLAUDE.md 4-8): 정보(담배) / 생존(라이터) / 승부수(박카스).</summary>
    public enum ItemType
    {
        /// <summary>꺼진 내 촛불 1개를 다시 켠다 (촛불 +1, 승부 시작 수를 넘을 수 없음).</summary>
        Lighter = 0,

        /// <summary>상대 카드 2장 중 무작위 1장을 나만 본다.</summary>
        Cigarette = 1,

        /// <summary>이번 판에 오가는 촛불이 2배 (패자가 판돈에 건 만큼 추가로 잃는다).</summary>
        Bacchus = 2,
    }

    public static class ItemTypeExtensions
    {
        public static string ToKoreanName(this ItemType item)
        {
            switch (item)
            {
                case ItemType.Lighter:
                    return "라이터";
                case ItemType.Cigarette:
                    return "담배";
                default:
                    return "박카스";
            }
        }

        public static string Describe(this ItemType item)
        {
            switch (item)
            {
                case ItemType.Lighter:
                    return "꺼진 촛불 1개를 다시 켠다";
                case ItemType.Cigarette:
                    return "상대 카드 1장을 몰래 본다";
                default:
                    return "이번 판 촛불이 2배로 오간다";
            }
        }
    }

    /// <summary>아이템 지급 확률과 보유 한도 (CLAUDE.md 4-8: 담배 40%, 박카스 30%, 라이터 30%, 최대 2개).</summary>
    public sealed class ItemConfig
    {
        public const int DefaultMaxHeld = 2;

        public ItemConfig(double cigaretteWeight, double bacchusWeight, double lighterWeight, int maxHeld = DefaultMaxHeld)
        {
            if (cigaretteWeight < 0 || bacchusWeight < 0 || lighterWeight < 0 || cigaretteWeight + bacchusWeight + lighterWeight <= 0)
            {
                throw new ArgumentException("아이템 확률은 0 이상이고 합이 0보다 커야 한다.");
            }

            if (maxHeld < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHeld));
            }

            double total = cigaretteWeight + bacchusWeight + lighterWeight;
            CigaretteChance = cigaretteWeight / total;
            BacchusChance = bacchusWeight / total;
            LighterChance = lighterWeight / total;
            MaxHeld = maxHeld;
        }

        public static ItemConfig Default => new ItemConfig(0.4, 0.3, 0.3);

        public double CigaretteChance { get; }

        public double BacchusChance { get; }

        public double LighterChance { get; }

        public int MaxHeld { get; }

        public ItemType Roll(IRandom random)
        {
            double roll = random.NextDouble();
            if (roll < CigaretteChance)
            {
                return ItemType.Cigarette;
            }

            return roll < CigaretteChance + BacchusChance ? ItemType.Bacchus : ItemType.Lighter;
        }
    }

    /// <summary>판 시작 때 받은 아이템 (자리가 없으면 버려진다).</summary>
    public readonly struct ItemGrant
    {
        public ItemGrant(Seat seat, ItemType item, bool kept)
        {
            Seat = seat;
            Item = item;
            Kept = kept;
        }

        public Seat Seat { get; }

        public ItemType Item { get; }

        /// <summary>false면 보유 한도가 차서 버렸다.</summary>
        public bool Kept { get; }
    }

    /// <summary>아이템 사용 결과.</summary>
    public readonly struct ItemUse
    {
        public ItemUse(Seat seat, ItemType item, Card peekedCard, int peekedIndex)
        {
            Seat = seat;
            Item = item;
            PeekedCard = peekedCard;
            PeekedIndex = peekedIndex;
        }

        public Seat Seat { get; }

        public ItemType Item { get; }

        /// <summary>담배: 엿본 상대 카드 (아니면 null).</summary>
        public Card PeekedCard { get; }

        /// <summary>담배: 엿본 카드가 상대 카드 중 몇 번째인지 (아니면 -1).</summary>
        public int PeekedIndex { get; }
    }

    /// <summary>양쪽이 가진 아이템. 승부마다 새로 만든다 (승부 사이에 이어지지 않음).</summary>
    public sealed class ItemInventory
    {
        private readonly List<ItemType>[] _held = { new List<ItemType>(), new List<ItemType>() };

        public ItemInventory(int maxHeld = ItemConfig.DefaultMaxHeld)
        {
            MaxHeld = maxHeld;
        }

        public int MaxHeld { get; }

        public IReadOnlyList<ItemType> Get(Seat seat)
        {
            return _held[(int)seat];
        }

        public bool Contains(Seat seat, ItemType item)
        {
            return _held[(int)seat].Contains(item);
        }

        /// <summary>보유 한도 안이면 추가하고 true, 꽉 찼으면 새로 받은 것을 버리고 false.</summary>
        public bool TryAdd(Seat seat, ItemType item)
        {
            List<ItemType> held = _held[(int)seat];
            if (held.Count >= MaxHeld)
            {
                return false;
            }

            held.Add(item);
            return true;
        }

        public bool Remove(Seat seat, ItemType item)
        {
            return _held[(int)seat].Remove(item);
        }
    }
}

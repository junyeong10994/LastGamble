using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>아이템 3종 (CLAUDE.md 4-8): 정보(담배) / 생존(라이터) / 승부수(각성제).</summary>
    public enum ItemType
    {
        /// <summary>꺼진 촛불 1개를 다시 켠다 (시작 촛불 수 초과 불가). 내 베팅 차례에 쓴다.</summary>
        Lighter = 0,

        /// <summary>상대 카드 2장 중 무작위 1장을 나만 본다. 내 베팅 차례에 쓴다.</summary>
        Cigarette = 1,

        /// <summary>쇼다운에서 이겼을 때 발사 직전에 쓴다: 실린더를 다시 돌리지 않고 방아쇠를 1회 더 당긴다.</summary>
        Stimulant = 2,
    }

    public static class ItemTypeExtensions
    {
        /// <summary>표시 순서 (라이터·담배·각성제).</summary>
        public static readonly ItemType[] All = { ItemType.Lighter, ItemType.Cigarette, ItemType.Stimulant };

        public static string ToKoreanName(this ItemType item)
        {
            switch (item)
            {
                case ItemType.Lighter:
                    return "라이터";
                case ItemType.Cigarette:
                    return "담배";
                default:
                    return "각성제";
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
                    return "이겨서 쏠 때 방아쇠를 한 번 더 당긴다";
            }
        }

        /// <summary>베팅 차례에 쓰는 아이템인지 (각성제는 발사 직전에만 쓴다).</summary>
        public static bool IsBettingItem(this ItemType item)
        {
            return item != ItemType.Stimulant;
        }
    }

    /// <summary>
    /// 아이템 지급 확률과 보유 한도 (CLAUDE.md 4-8: 담배 30%, 각성제 50%, 라이터 20%, 칸 3개).
    /// 칸이 꽉 찼을 때 새로 받으면 가진 것과 바꾸거나 받지 않는다.
    /// </summary>
    public sealed class ItemConfig
    {
        /// <summary>보유 한도 없음 (설정용).</summary>
        public const int Unlimited = 0;

        /// <summary>아이템 칸 (플레이 후 2 → 3).</summary>
        public const int DefaultMaxHeld = 3;

        /// <param name="maxHeld">보유 한도. 0이면 제한 없음.</param>
        public ItemConfig(double cigaretteWeight, double stimulantWeight, double lighterWeight, int maxHeld = DefaultMaxHeld)
        {
            if (cigaretteWeight < 0 || stimulantWeight < 0 || lighterWeight < 0 || cigaretteWeight + stimulantWeight + lighterWeight <= 0)
            {
                throw new ArgumentException("아이템 확률은 0 이상이고 합이 0보다 커야 한다.");
            }

            if (maxHeld < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHeld));
            }

            double total = cigaretteWeight + stimulantWeight + lighterWeight;
            CigaretteChance = cigaretteWeight / total;
            StimulantChance = stimulantWeight / total;
            LighterChance = lighterWeight / total;
            MaxHeld = maxHeld;
        }

        public static ItemConfig Default => new ItemConfig(0.3, 0.5, 0.2);

        public double CigaretteChance { get; }

        public double StimulantChance { get; }

        public double LighterChance { get; }

        /// <summary>보유 한도 (0이면 제한 없음).</summary>
        public int MaxHeld { get; }

        public ItemType Roll(IRandom random)
        {
            double roll = random.NextDouble();
            if (roll < CigaretteChance)
            {
                return ItemType.Cigarette;
            }

            return roll < CigaretteChance + StimulantChance ? ItemType.Stimulant : ItemType.Lighter;
        }
    }

    /// <summary>판 시작 때 받은 아이템. 칸이 꽉 차 있으면 Kept가 false이고, 가진 것과 바꿀지(ItemInventory.Replace) 받지 않을지 고른다.</summary>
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

        /// <summary>false면 칸이 꽉 차 아직 넣지 못했다 (바꾸기 또는 받지 않기를 고른다).</summary>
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

    /// <summary>양쪽이 가진 아이템. 승부마다 새로 만든다 (다음 상대로 넘어가거나 다시 도전하면 사라진다).</summary>
    public sealed class ItemInventory
    {
        private readonly List<ItemType>[] _held = { new List<ItemType>(), new List<ItemType>() };

        /// <param name="maxHeld">보유 한도. 0이면 제한 없음.</param>
        public ItemInventory(int maxHeld = ItemConfig.DefaultMaxHeld)
        {
            if (maxHeld < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHeld));
            }

            MaxHeld = maxHeld;
        }

        /// <summary>보유 한도 (0이면 제한 없음).</summary>
        public int MaxHeld { get; }

        public IReadOnlyList<ItemType> Get(Seat seat)
        {
            return _held[(int)seat];
        }

        public bool Contains(Seat seat, ItemType item)
        {
            return _held[(int)seat].Contains(item);
        }

        /// <summary>이 자리가 가진 item의 개수.</summary>
        public int Count(Seat seat, ItemType item)
        {
            int count = 0;
            foreach (ItemType held in _held[(int)seat])
            {
                if (held == item)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>보유 한도 안이면 추가하고 true, 꽉 찼으면 넣지 않고 false.</summary>
        public bool TryAdd(Seat seat, ItemType item)
        {
            List<ItemType> held = _held[(int)seat];
            if (MaxHeld > 0 && held.Count >= MaxHeld)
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

        public bool IsFull(Seat seat)
        {
            return MaxHeld > 0 && _held[(int)seat].Count >= MaxHeld;
        }

        /// <summary>
        /// 칸이 꽉 찼을 때 새 아이템과 바꿀 수 있는 가진 아이템 종류 (중복 없음, 라이터·담배·각성제 순).
        /// 새 아이템과 같은 종류는 바꿔도 의미가 없으므로 뺀다. 비어 있으면 받지 않는 수밖에 없다.
        /// </summary>
        public IReadOnlyList<ItemType> GetSwapOptions(Seat seat, ItemType incoming)
        {
            var options = new List<ItemType>(3);
            foreach (ItemType kind in ItemTypeExtensions.All)
            {
                if (kind != incoming && Contains(seat, kind))
                {
                    options.Add(kind);
                }
            }

            return options;
        }

        /// <summary>가진 discard 하나를 버리고 그 자리에 take를 넣는다. discard가 없으면 false.</summary>
        public bool Replace(Seat seat, ItemType discard, ItemType take)
        {
            List<ItemType> held = _held[(int)seat];
            int index = held.IndexOf(discard);
            if (index < 0)
            {
                return false;
            }

            held[index] = take;
            return true;
        }
    }
}

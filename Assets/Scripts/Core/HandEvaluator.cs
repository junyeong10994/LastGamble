using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>
    /// 족보 판정 결과. (족보, 숫자 합) 순서로 비교한다.
    /// </summary>
    public readonly struct HandValue : IComparable<HandValue>
    {
        private readonly CardFace[] _faces;

        internal HandValue(HandRank rank, int sum, CardFace[] faces)
        {
            Rank = rank;
            Sum = sum;
            _faces = faces;
        }

        public HandRank Rank { get; }

        /// <summary>3장의 숫자 합 (사신 카드는 대입된 숫자). 같은 족보끼리 동점을 가를 때 쓴다.</summary>
        public int Sum { get; }

        /// <summary>
        /// 판정에 쓰인 3장의 앞면. 입력한 카드 순서와 같고, 사신 카드 자리에는 대입된 숫자·색이 들어 있다.
        /// </summary>
        public IReadOnlyList<CardFace> Faces => _faces ?? Array.Empty<CardFace>();

        /// <summary>양수면 이 패가 강하고, 0이면 완전히 동점(판돈을 반씩 나눔).</summary>
        public int CompareTo(HandValue other)
        {
            int byRank = ((int)Rank).CompareTo((int)other.Rank);
            return byRank != 0 ? byRank : Sum.CompareTo(other.Sum);
        }

        public static bool operator >(HandValue a, HandValue b)
        {
            return a.CompareTo(b) > 0;
        }

        public static bool operator <(HandValue a, HandValue b)
        {
            return a.CompareTo(b) < 0;
        }

        public static bool operator >=(HandValue a, HandValue b)
        {
            return a.CompareTo(b) >= 0;
        }

        public static bool operator <=(HandValue a, HandValue b)
        {
            return a.CompareTo(b) <= 0;
        }

        public override string ToString()
        {
            return Rank.ToKoreanName() + " (합 " + Sum + ": " + string.Join(", ", Faces) + ")";
        }
    }

    /// <summary>
    /// 족보 판정 (내 카드 2장 + 공용 카드 1장 = 3장). CLAUDE.md 4-6.
    /// 사신 카드는 가능한 모든 숫자(1~10)·색 조합을 대입해 (족보, 숫자 합)이 가장 높은 경우로 판정한다.
    /// 사신 카드는 이미 나온 카드와 같은 숫자·색이어도 된다.
    /// </summary>
    public static class HandEvaluator
    {
        public const int HandSize = 3;

        private static readonly CardFace[] s_allFaces = CreateAllFaces();

        public static HandValue Evaluate(Card first, Card second, Card third)
        {
            if (first == null)
            {
                throw new ArgumentNullException(nameof(first));
            }

            if (second == null)
            {
                throw new ArgumentNullException(nameof(second));
            }

            if (third == null)
            {
                throw new ArgumentNullException(nameof(third));
            }

            if (first.Id == second.Id || first.Id == third.Id || second.Id == third.Id)
            {
                throw new ArgumentException("같은 카드가 두 번 들어왔다: " + first + ", " + second + ", " + third);
            }

            var cards = new[] { first, second, third };
            var faces = new CardFace[HandSize];
            var reaperSlots = new int[HandSize];
            int reaperCount = 0;
            for (int i = 0; i < HandSize; i++)
            {
                if (cards[i].IsReaper)
                {
                    reaperSlots[reaperCount++] = i;
                }
                else
                {
                    faces[i] = cards[i].Face;
                }
            }

            var best = new SearchResult();
            Search(faces, reaperSlots, reaperCount, 0, best);
            return new HandValue(best.Rank, best.Sum, best.Faces);
        }

        public static HandValue Evaluate(IReadOnlyList<Card> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (cards.Count != HandSize)
            {
                throw new ArgumentException("카드는 정확히 " + HandSize + "장이어야 한다. (받은 수: " + cards.Count + ")", nameof(cards));
            }

            return Evaluate(cards[0], cards[1], cards[2]);
        }

        /// <summary>숫자·색이 모두 정해진 3장의 족보.</summary>
        public static HandRank RankOf(CardFace a, CardFace b, CardFace c)
        {
            int low = a.Number;
            int mid = b.Number;
            int high = c.Number;
            if (low > mid)
            {
                Swap(ref low, ref mid);
            }

            if (mid > high)
            {
                Swap(ref mid, ref high);
            }

            if (low > mid)
            {
                Swap(ref low, ref mid);
            }

            bool trips = low == high;
            bool straight = mid == low + 1 && high == mid + 1; // 순환하지 않는다 (9-10-1은 행렬 아님)
            bool flush = a.Color == b.Color && b.Color == c.Color;
            bool pair = low == mid || mid == high;

            if (trips)
            {
                return HandRank.Trips;
            }

            if (straight && flush)
            {
                return HandRank.StraightFlush;
            }

            if (straight)
            {
                return HandRank.Straight;
            }

            if (flush)
            {
                return HandRank.Flush;
            }

            if (pair)
            {
                return HandRank.Pair;
            }

            return HandRank.None;
        }

        /// <summary>a가 이기면 양수, b가 이기면 음수, 완전히 동점이면 0.</summary>
        public static int Compare(HandValue a, HandValue b)
        {
            return a.CompareTo(b);
        }

        private static void Search(CardFace[] faces, int[] reaperSlots, int reaperCount, int depth, SearchResult best)
        {
            if (depth == reaperCount)
            {
                HandRank rank = RankOf(faces[0], faces[1], faces[2]);
                int sum = faces[0].Number + faces[1].Number + faces[2].Number;
                if (!best.Found || rank > best.Rank || (rank == best.Rank && sum > best.Sum))
                {
                    best.Found = true;
                    best.Rank = rank;
                    best.Sum = sum;
                    Array.Copy(faces, best.Faces, HandSize);
                }

                return;
            }

            int slot = reaperSlots[depth];
            foreach (CardFace face in s_allFaces)
            {
                faces[slot] = face;
                Search(faces, reaperSlots, reaperCount, depth + 1, best);
            }
        }

        private static void Swap(ref int a, ref int b)
        {
            int temp = a;
            a = b;
            b = temp;
        }

        private static CardFace[] CreateAllFaces()
        {
            var faces = new CardFace[Card.MaxNumber * 2];
            int index = 0;
            foreach (CardColor color in new[] { CardColor.White, CardColor.Black })
            {
                for (int number = Card.MinNumber; number <= Card.MaxNumber; number++)
                {
                    faces[index++] = new CardFace(number, color);
                }
            }

            return faces;
        }

        private sealed class SearchResult
        {
            public readonly CardFace[] Faces = new CardFace[HandSize];
            public bool Found;
            public HandRank Rank;
            public int Sum;
        }
    }
}

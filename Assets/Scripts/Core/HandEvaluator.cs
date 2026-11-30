using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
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

        public int Sum { get; }

        public IReadOnlyList<CardFace> Faces => _faces ?? Array.Empty<CardFace>();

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
            bool straight = mid == low + 1 && high == mid + 1;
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

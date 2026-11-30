using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    public sealed class Deck
    {
        private readonly List<Card> _cards;

        private Deck(List<Card> cards)
        {
            _cards = cards;
        }

        public int Count => _cards.Count;

        public static Deck CreateShuffled(IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var cards = new List<Card>(Card.All);
            Shuffle(cards, random);
            return new Deck(cards);
        }

        public static Deck FromTopDown(IEnumerable<Card> cardsTopFirst)
        {
            if (cardsTopFirst == null)
            {
                throw new ArgumentNullException(nameof(cardsTopFirst));
            }

            var cards = new List<Card>(cardsTopFirst);
            var seen = new HashSet<int>();
            foreach (var card in cards)
            {
                if (card == null)
                {
                    throw new ArgumentException("null 카드는 넣을 수 없다.", nameof(cardsTopFirst));
                }

                if (!seen.Add(card.Id))
                {
                    throw new ArgumentException("카드가 중복됐다: " + card, nameof(cardsTopFirst));
                }
            }

            cards.Reverse();
            return new Deck(cards);
        }

        public Card Draw()
        {
            if (_cards.Count == 0)
            {
                throw new InvalidOperationException("덱에 남은 카드가 없다.");
            }

            int top = _cards.Count - 1;
            var card = _cards[top];
            _cards.RemoveAt(top);
            return card;
        }

        public static void Shuffle<T>(IList<T> list, IRandom random)
        {
            if (list == null)
            {
                throw new ArgumentNullException(nameof(list));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T temp = list[i];
                list[i] = list[j];
                list[j] = temp;
            }
        }
    }
}

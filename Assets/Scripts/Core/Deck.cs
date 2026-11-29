using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>
    /// 카드 덱. 매 판 시작 시 22장 전체를 새로 섞어서 만든다 (CLAUDE.md 4-1).
    /// </summary>
    public sealed class Deck
    {
        // 리스트의 끝이 덱의 맨 위다 (Draw가 O(1)).
        private readonly List<Card> _cards;

        private Deck(List<Card> cards)
        {
            _cards = cards;
        }

        /// <summary>남은 카드 수.</summary>
        public int Count => _cards.Count;

        /// <summary>22장 전체를 섞은 새 덱.</summary>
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

        /// <summary>
        /// 뽑힐 순서(맨 위부터)를 직접 지정한 덱. 테스트나 상황 재현용이며 22장보다 적어도 된다.
        /// </summary>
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

        /// <summary>맨 위 카드를 한 장 뽑는다.</summary>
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

        /// <summary>Fisher-Yates 셔플. AI 시뮬레이션에서도 재사용한다.</summary>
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

using System;
using System.Collections.Generic;
using LastGamble.Core;
using NUnit.Framework;

namespace LastGamble.Tests
{
    public class DeckTests
    {
        [Test]
        public void AllCards_Are22_TenWhiteTenBlackTwoReapers()
        {
            int white = 0, black = 0, reaper = 0;
            var ids = new HashSet<int>();
            foreach (Card card in Card.All)
            {
                ids.Add(card.Id);
                if (card.IsReaper)
                {
                    reaper++;
                }
                else if (card.Color == CardColor.White)
                {
                    white++;
                }
                else
                {
                    black++;
                }
            }

            Assert.That(Card.All.Count, Is.EqualTo(22));
            Assert.That(ids.Count, Is.EqualTo(22));
            Assert.That(white, Is.EqualTo(10));
            Assert.That(black, Is.EqualTo(10));
            Assert.That(reaper, Is.EqualTo(2));
        }

        [Test]
        public void Card_Of_ReturnsMatchingNumberAndColor()
        {
            for (int n = 1; n <= 10; n++)
            {
                Assert.That(Card.White(n).Number, Is.EqualTo(n));
                Assert.That(Card.White(n).Color, Is.EqualTo(CardColor.White));
                Assert.That(Card.Black(n).Number, Is.EqualTo(n));
                Assert.That(Card.Black(n).Color, Is.EqualTo(CardColor.Black));
                Assert.That(Card.White(n), Is.SameAs(Card.Of(n, CardColor.White)));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => Card.White(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Card.Black(11));
            Assert.Throws<InvalidOperationException>(() => { CardFace unused = Card.Reaper().Face; });
        }

        [Test]
        public void ShuffledDeck_Contains22UniqueCards()
        {
            Deck deck = Deck.CreateShuffled(new GameRandom(99));
            var ids = new HashSet<int>();

            Assert.That(deck.Count, Is.EqualTo(22));
            while (deck.Count > 0)
            {
                ids.Add(deck.Draw().Id);
            }

            Assert.That(ids.Count, Is.EqualTo(22));
            Assert.Throws<InvalidOperationException>(() => deck.Draw());
        }

        [Test]
        public void ShuffledDeck_SameSeed_SameOrder_DifferentSeed_DifferentOrder()
        {
            List<Card> a = DrawAll(Deck.CreateShuffled(new GameRandom(10)));
            List<Card> b = DrawAll(Deck.CreateShuffled(new GameRandom(10)));
            List<Card> c = DrawAll(Deck.CreateShuffled(new GameRandom(11)));

            Assert.That(a, Is.EqualTo(b));
            Assert.That(a, Is.Not.EqualTo(c));
        }

        [Test]
        public void FromTopDown_DrawsInGivenOrder()
        {
            Deck deck = Deck.FromTopDown(new[] { Card.White(1), Card.Reaper(), Card.Black(10) });

            Assert.That(deck.Draw(), Is.EqualTo(Card.White(1)));
            Assert.That(deck.Draw(), Is.EqualTo(Card.Reaper()));
            Assert.That(deck.Draw(), Is.EqualTo(Card.Black(10)));
        }

        [Test]
        public void FromTopDown_DuplicateCard_Throws()
        {
            Assert.Throws<ArgumentException>(() => Deck.FromTopDown(new[] { Card.White(1), Card.White(1) }));
        }

        private static List<Card> DrawAll(Deck deck)
        {
            var cards = new List<Card>();
            while (deck.Count > 0)
            {
                cards.Add(deck.Draw());
            }

            return cards;
        }
    }
}

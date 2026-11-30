using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    public static class HandStrengthEstimator
    {
        public const int DefaultIterations = 500;

        public static double Estimate(IReadOnlyList<Card> myHole, Card community, Card knownOpponentCard, IRandom random, int iterations = DefaultIterations)
        {
            if (myHole == null || myHole.Count != HandState.HoleCardCount)
            {
                throw new ArgumentException("내 카드는 2장이어야 한다.", nameof(myHole));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (iterations <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(iterations));
            }

            var known = new HashSet<int> { myHole[0].Id, myHole[1].Id };
            if (community != null)
            {
                known.Add(community.Id);
            }

            if (knownOpponentCard != null)
            {
                known.Add(knownOpponentCard.Id);
            }

            var pool = new List<Card>(Card.TotalCount);
            foreach (Card card in Card.All)
            {
                if (!known.Contains(card.Id))
                {
                    pool.Add(card);
                }
            }

            int opponentUnknown = knownOpponentCard != null ? 1 : 2;
            int needed = opponentUnknown + (community == null ? 1 : 0);
            Card[] cards = pool.ToArray();
            double score = 0;
            for (int i = 0; i < iterations; i++)
            {
                for (int j = 0; j < needed; j++)
                {
                    int r = random.Next(j, cards.Length);
                    Card temp = cards[j];
                    cards[j] = cards[r];
                    cards[r] = temp;
                }

                int next = 0;
                Card opponentFirst = knownOpponentCard ?? cards[next++];
                Card opponentSecond = cards[next++];
                Card board = community ?? cards[next];

                HandValue mine = HandEvaluator.Evaluate(myHole[0], myHole[1], board);
                HandValue theirs = HandEvaluator.Evaluate(opponentFirst, opponentSecond, board);
                int comparison = mine.CompareTo(theirs);
                score += comparison > 0 ? 1.0 : comparison == 0 ? 0.5 : 0.0;
            }

            return score / iterations;
        }
    }
}

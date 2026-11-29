using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    /// <summary>
    /// 몬테카를로 승률 추정 (CLAUDE.md 5-1).
    /// 내 카드(+공개된 공용 카드, +담배로 엿본 상대 카드)를 고정하고, 남은 카드에서 상대 패와 공용 카드를
    /// 무작위로 뽑아 이기면 1, 비기면 0.5로 센다. 상대의 실제 비공개 카드는 입력으로 받지 않는다.
    /// </summary>
    public static class HandStrengthEstimator
    {
        public const int DefaultIterations = 500;

        /// <param name="myHole">내 카드 2장</param>
        /// <param name="community">공개된 공용 카드 (없으면 null)</param>
        /// <param name="knownOpponentCard">담배로 엿본 상대 카드 1장 (없으면 null)</param>
        /// <returns>0~1 사이의 추정 승률</returns>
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
                // 부분 셔플: 앞쪽 needed장만 무작위로 고른다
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

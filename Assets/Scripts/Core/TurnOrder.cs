using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>순서 정하기에서 양쪽이 한 번 뽑은 카드.</summary>
    public readonly struct TurnOrderDraw
    {
        public TurnOrderDraw(Card playerCard, Card opponentCard)
        {
            PlayerCard = playerCard ?? throw new ArgumentNullException(nameof(playerCard));
            OpponentCard = opponentCard ?? throw new ArgumentNullException(nameof(opponentCard));
        }

        public Card PlayerCard { get; }

        public Card OpponentCard { get; }

        /// <summary>사신 카드가 나왔거나 숫자가 같아서 다시 뽑아야 하는지.</summary>
        public bool NeedsRedraw => TurnOrder.NeedsRedraw(PlayerCard, OpponentCard);
    }

    /// <summary>순서 정하기 결과.</summary>
    public sealed class TurnOrderResult
    {
        internal TurnOrderResult(Seat first, IReadOnlyList<TurnOrderDraw> draws)
        {
            First = first;
            Draws = draws;
        }

        /// <summary>승부 첫 판의 선 (낮은 숫자를 뽑은 쪽).</summary>
        public Seat First { get; }

        public Seat Second => First.Other();

        /// <summary>다시 뽑은 경우까지 포함한 모든 뽑기 기록. 마지막 것이 유효한 뽑기다.</summary>
        public IReadOnlyList<TurnOrderDraw> Draws { get; }

        public TurnOrderDraw FinalDraw => Draws[Draws.Count - 1];
    }

    /// <summary>
    /// 순서 정하기 (CLAUDE.md 4-3). 각 승부 시작 시 1회.
    /// 섞은 덱에서 각자 1장씩 뽑아 공개하고, 사신 카드가 나오거나 숫자가 같으면 다시 뽑는다.
    /// 낮은 숫자 = 선, 높은 숫자 = 후. 이후 판마다 선/후를 번갈아 바꾼다.
    /// </summary>
    public static class TurnOrder
    {
        /// <summary>무한 반복 방지용 상한 (정상적인 덱이면 사실상 도달하지 않는다).</summary>
        public const int MaxAttempts = 100;

        public static bool NeedsRedraw(Card playerCard, Card opponentCard)
        {
            if (playerCard == null)
            {
                throw new ArgumentNullException(nameof(playerCard));
            }

            if (opponentCard == null)
            {
                throw new ArgumentNullException(nameof(opponentCard));
            }

            return playerCard.IsReaper || opponentCard.IsReaper || playerCard.Number == opponentCard.Number;
        }

        /// <summary>뽑을 때마다 22장을 새로 섞은 덱에서 양쪽이 1장씩 뽑는다.</summary>
        public static TurnOrderResult Decide(IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            return Decide(() =>
            {
                Deck deck = Deck.CreateShuffled(random);
                return new TurnOrderDraw(deck.Draw(), deck.Draw());
            });
        }

        /// <summary>뽑는 방법을 직접 지정한다 (테스트·연출 재현용).</summary>
        public static TurnOrderResult Decide(Func<TurnOrderDraw> drawPair)
        {
            if (drawPair == null)
            {
                throw new ArgumentNullException(nameof(drawPair));
            }

            var draws = new List<TurnOrderDraw>();
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                TurnOrderDraw draw = drawPair();
                draws.Add(draw);
                if (draw.NeedsRedraw)
                {
                    continue;
                }

                Seat first = draw.PlayerCard.Number < draw.OpponentCard.Number ? Seat.Player : Seat.Opponent;
                return new TurnOrderResult(first, draws);
            }

            throw new InvalidOperationException("순서 정하기를 " + MaxAttempts + "번 다시 뽑아도 끝나지 않았다.");
        }

        /// <summary>승부 첫 판의 선이 firstOfMatch일 때, handNumber번째 판(1부터)의 선.</summary>
        public static Seat FirstForHand(Seat firstOfMatch, int handNumber)
        {
            if (handNumber < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(handNumber), handNumber, "판 번호는 1부터 시작한다.");
            }

            return handNumber % 2 == 1 ? firstOfMatch : firstOfMatch.Other();
        }
    }
}

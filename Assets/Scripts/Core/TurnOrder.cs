using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    public readonly struct TurnOrderDraw
    {
        public TurnOrderDraw(Card playerCard, Card opponentCard)
        {
            PlayerCard = playerCard ?? throw new ArgumentNullException(nameof(playerCard));
            OpponentCard = opponentCard ?? throw new ArgumentNullException(nameof(opponentCard));
        }

        public Card PlayerCard { get; }

        public Card OpponentCard { get; }

        public bool NeedsRedraw => TurnOrder.NeedsRedraw(PlayerCard, OpponentCard);

        public Seat? ReaperHolder => TurnOrder.GetReaperHolder(PlayerCard, OpponentCard);
    }

    public sealed class TurnOrderResult
    {
        internal TurnOrderResult(Seat first, IReadOnlyList<TurnOrderDraw> draws)
        {
            First = first;
            Draws = draws;
        }

        public Seat First { get; }

        public Seat Second => First.Other();

        public IReadOnlyList<TurnOrderDraw> Draws { get; }

        public TurnOrderDraw FinalDraw => Draws[Draws.Count - 1];
    }

    public static class TurnOrder
    {
        public const int MaxAttempts = 100;

        public static bool NeedsRedraw(Card playerCard, Card opponentCard)
        {
            Validate(playerCard, opponentCard);
            if (playerCard.IsReaper || opponentCard.IsReaper)
            {
                return playerCard.IsReaper && opponentCard.IsReaper;
            }

            return playerCard.Number == opponentCard.Number;
        }

        public static Seat? GetReaperHolder(Card playerCard, Card opponentCard)
        {
            Validate(playerCard, opponentCard);
            if (playerCard.IsReaper == opponentCard.IsReaper)
            {
                return null;
            }

            return playerCard.IsReaper ? Seat.Player : Seat.Opponent;
        }

        public static Seat FirstOf(TurnOrderDraw draw)
        {
            if (draw.NeedsRedraw)
            {
                throw new InvalidOperationException("다시 뽑아야 하는 뽑기다.");
            }

            Seat? reaper = draw.ReaperHolder;
            if (reaper.HasValue)
            {
                return reaper.Value.Other();
            }

            return draw.PlayerCard.Number < draw.OpponentCard.Number ? Seat.Player : Seat.Opponent;
        }

        private static void Validate(Card playerCard, Card opponentCard)
        {
            if (playerCard == null)
            {
                throw new ArgumentNullException(nameof(playerCard));
            }

            if (opponentCard == null)
            {
                throw new ArgumentNullException(nameof(opponentCard));
            }
        }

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

                return new TurnOrderResult(FirstOf(draw), draws);
            }

            throw new InvalidOperationException("순서 정하기를 " + MaxAttempts + "번 다시 뽑아도 끝나지 않았다.");
        }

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

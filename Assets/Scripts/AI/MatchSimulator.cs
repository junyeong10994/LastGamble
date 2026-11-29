using System;
using System.Collections.Generic;
using LastGamble.Core;

namespace LastGamble.AI
{
    /// <summary>시뮬레이션 한 승부의 기록.</summary>
    public sealed class SimulatedMatch
    {
        public Seat Winner;
        public int Hands;
        public int Showdowns;
        public readonly int[] Raises = new int[2];
        public readonly int[] Folds = new int[2];
        public readonly int[] Bluffs = new int[2];
        public readonly int[] ItemsUsed = new int[2];
        public readonly int[] Swaps = new int[2];
    }

    /// <summary>
    /// 화면 없이 AI끼리 승부를 끝까지 진행한다 (CLAUDE.md 9장: AI 대전 시뮬레이터, 밸런스 근거 자료).
    /// 게임과 같은 Core 규칙(MatchState/HandState)과 같은 AI 판단(AIBrain)을 쓴다. Player 자리도 AI가 둔다.
    /// </summary>
    public static class MatchSimulator
    {
        public static SimulatedMatch Run(MatchConfig config, AIPersonality playerSeat, AIPersonality opponentSeat, IRandom random, int iterations = 200)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var record = new SimulatedMatch();
            var match = new MatchState(config, random);
            match.DecideTurnOrder();
            int guard = 0;
            while (!match.IsOver)
            {
                if (++guard > 1000)
                {
                    throw new InvalidOperationException("시뮬레이션 승부가 끝나지 않는다.");
                }

                HandState hand = match.StartNextHand();
                record.Hands++;

                // 칸이 꽉 찬 채 받은 아이템: 바꿀지 받지 않을지 (게임과 같은 판단)
                foreach (ItemGrant grant in match.LastGrants)
                {
                    if (grant.Kept)
                    {
                        continue;
                    }

                    AIPersonality personality = grant.Seat == Seat.Player ? playerSeat : opponentSeat;
                    ItemType? discard = AIBrain.ChooseSwap(match.Items.Get(grant.Seat), match.Items.GetSwapOptions(grant.Seat, grant.Item), grant.Item,
                        match.Candles.GetOwned(grant.Seat), match.Candles.GetStarting(grant.Seat));
                    if (discard.HasValue && match.Items.Replace(grant.Seat, discard.Value, grant.Item))
                    {
                        record.Swaps[(int)grant.Seat]++;
                    }
                }
                while (!hand.IsComplete)
                {
                    if (!hand.IsBetting)
                    {
                        hand.Advance();
                        continue;
                    }

                    Seat actor = hand.CurrentRound.CurrentActor;
                    AIPersonality personality = actor == Seat.Player ? playerSeat : opponentSeat;
                    double equity = HandStrengthEstimator.Estimate(hand.GetHoleCards(actor), hand.Community, hand.GetPeekedCard(actor), random, iterations);

                    if (!hand.GetUsedItem(actor).HasValue)
                    {
                        ItemType? item = AIBrain.ChooseItem(hand.GetUsableItems(actor), hand.Candles.Get(actor), equity, personality, random);
                        if (item.HasValue)
                        {
                            hand.UseItem(actor, item.Value, random);
                            record.ItemsUsed[(int)actor]++;
                            if (item.Value == ItemType.Cigarette)
                            {
                                equity = HandStrengthEstimator.Estimate(hand.GetHoleCards(actor), hand.Community, hand.GetPeekedCard(actor), random, iterations);
                            }
                        }
                    }

                    AIDecision decision = AIBrain.Choose(equity, hand.CurrentRound.IsFacingRaise, hand.CurrentRound.GetLegalActions(), personality, random);
                    if (decision.Action == BetAction.Raise)
                    {
                        record.Raises[(int)actor]++;
                    }
                    else if (decision.Action == BetAction.Fold)
                    {
                        record.Folds[(int)actor]++;
                    }

                    if (decision.IsBluff)
                    {
                        record.Bluffs[(int)actor]++;
                    }

                    hand.Bet(actor, decision.Action);
                }

                if (hand.Result.Reason == HandEndReason.Showdown)
                {
                    record.Showdowns++;
                }
            }

            record.Winner = match.Outcome == MatchOutcome.PlayerWon ? Seat.Player : Seat.Opponent;
            return record;
        }

        /// <summary>여러 승부를 돌려 요약한다.</summary>
        public static SimulationSummary RunMany(string name, MatchConfig config, AIPersonality playerSeat, AIPersonality opponentSeat, int matches, int seed, int iterations = 200)
        {
            var random = new GameRandom(seed);
            var summary = new SimulationSummary(name, matches);
            for (int i = 0; i < matches; i++)
            {
                summary.Add(Run(config, playerSeat, opponentSeat, random, iterations));
            }

            return summary;
        }
    }

    /// <summary>시뮬레이션 요약 (CSV 한 줄).</summary>
    public sealed class SimulationSummary
    {
        private readonly List<SimulatedMatch> _matches = new List<SimulatedMatch>();

        public SimulationSummary(string name, int planned)
        {
            Name = name;
            Planned = planned;
        }

        public string Name { get; }

        public int Planned { get; }

        public int Matches => _matches.Count;

        public int PlayerWins { get; private set; }

        public double PlayerWinRate => Matches == 0 ? 0 : PlayerWins / (double)Matches;

        public double AverageHands => Average(m => m.Hands);

        public double ShowdownRate => Ratio(m => m.Showdowns, m => m.Hands);

        public double RaisesPerHand(Seat seat) => Ratio(m => m.Raises[(int)seat], m => m.Hands);

        public double FoldsPerHand(Seat seat) => Ratio(m => m.Folds[(int)seat], m => m.Hands);

        public double BluffsPerHand(Seat seat) => Ratio(m => m.Bluffs[(int)seat], m => m.Hands);

        public double ItemsPerHand(Seat seat) => Ratio(m => m.ItemsUsed[(int)seat], m => m.Hands);

        public static string CsvHeader =>
            "matchup,matches,player_win_rate,avg_hands,showdown_rate,player_raise_per_hand,opponent_raise_per_hand,player_fold_per_hand,opponent_fold_per_hand,opponent_bluff_per_hand,player_items_per_hand,opponent_items_per_hand";

        public void Add(SimulatedMatch match)
        {
            _matches.Add(match);
            if (match.Winner == Seat.Player)
            {
                PlayerWins++;
            }
        }

        public string ToCsv()
        {
            return string.Join(",",
                Name,
                Matches.ToString(),
                F(PlayerWinRate),
                F(AverageHands),
                F(ShowdownRate),
                F(RaisesPerHand(Seat.Player)),
                F(RaisesPerHand(Seat.Opponent)),
                F(FoldsPerHand(Seat.Player)),
                F(FoldsPerHand(Seat.Opponent)),
                F(BluffsPerHand(Seat.Opponent)),
                F(ItemsPerHand(Seat.Player)),
                F(ItemsPerHand(Seat.Opponent)));
        }

        private double Average(Func<SimulatedMatch, int> value)
        {
            if (_matches.Count == 0)
            {
                return 0;
            }

            double total = 0;
            foreach (SimulatedMatch match in _matches)
            {
                total += value(match);
            }

            return total / _matches.Count;
        }

        private double Ratio(Func<SimulatedMatch, int> numerator, Func<SimulatedMatch, int> denominator)
        {
            double top = 0;
            double bottom = 0;
            foreach (SimulatedMatch match in _matches)
            {
                top += numerator(match);
                bottom += denominator(match);
            }

            return bottom == 0 ? 0 : top / bottom;
        }

        private static string F(double value)
        {
            return value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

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

        /// <summary>이 자리가 쏜 횟수 / 넣은 총알 합 / 맞혀서 끈 촛불 / 쓴 각성제.</summary>
        public readonly int[] Shots = new int[2];
        public readonly int[] Loaded = new int[2];
        public readonly int[] CandlesHit = new int[2];
        public readonly int[] Stimulants = new int[2];

        /// <summary>포기한 상대에게 쏜 횟수 / 쏠 수 있었지만 쏘지 않은 횟수.</summary>
        public readonly int[] FoldShots = new int[2];
        public readonly int[] FoldShotsDeclined = new int[2];
    }

    /// <summary>
    /// 화면 없이 AI끼리 승부를 끝까지 진행한다 (CLAUDE.md 9장: AI 대전 시뮬레이터, 밸런스 근거 자료).
    /// 게임과 같은 Core 규칙(MatchState/HandState)과 같은 AI 판단(AIBrain)을 쓴다. Player 자리도 AI가 둔다.
    /// </summary>
    public static class MatchSimulator
    {
        public static SimulatedMatch Run(MatchConfig config, AIPersonality playerSeat, AIPersonality opponentSeat, IRandom random, int iterations = 200, ItemConfig itemConfig = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var record = new SimulatedMatch();
            var match = new MatchState(config, random, null, itemConfig);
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

                    ItemType? discard = AIBrain.ChooseSwap(match.Items.Get(grant.Seat), match.Items.GetSwapOptions(grant.Seat, grant.Item), grant.Item,
                        match.Candles.Get(grant.Seat), match.Candles.GetStarting(grant.Seat));
                    if (discard.HasValue && match.Items.Replace(grant.Seat, discard.Value, grant.Item))
                    {
                        record.Swaps[(int)grant.Seat]++;
                    }
                }

                while (!hand.IsComplete)
                {
                    if (hand.IsBetting)
                    {
                        Bet(hand, playerSeat, opponentSeat, random, iterations, record);
                    }
                    else if (hand.IsAwaitingShot)
                    {
                        Shoot(hand, playerSeat, opponentSeat, random, record);
                    }
                    else
                    {
                        hand.Advance();
                    }
                }

                if (hand.Result.Reason == HandEndReason.Showdown)
                {
                    record.Showdowns++;
                }
            }

            record.Winner = match.Outcome == MatchOutcome.PlayerWon ? Seat.Player : Seat.Opponent;
            return record;
        }

        private static void Bet(HandState hand, AIPersonality playerSeat, AIPersonality opponentSeat, IRandom random, int iterations, SimulatedMatch record)
        {
            Seat actor = hand.CurrentRound.CurrentActor;
            AIPersonality personality = actor == Seat.Player ? playerSeat : opponentSeat;
            double equity = HandStrengthEstimator.Estimate(hand.GetHoleCards(actor), hand.Community, hand.GetPeekedCard(actor), random, iterations);

            // 종류가 다르면 한 차례에 여러 개를 쓸 수 있다
            for (int attempt = 0; attempt < 3; attempt++)
            {
                ItemType? item = AIBrain.ChooseItem(hand.GetUsableItems(actor), hand.Candles.Get(actor), equity, personality, hand.GetPeekedCard(actor) != null);
                if (!item.HasValue)
                {
                    break;
                }

                hand.UseItem(actor, item.Value, random);
                record.ItemsUsed[(int)actor]++;
                if (item.Value == ItemType.Cigarette)
                {
                    equity = HandStrengthEstimator.Estimate(hand.GetHoleCards(actor), hand.Community, hand.GetPeekedCard(actor), random, iterations);
                }
            }

            AIDecision decision = AIBrain.Choose(equity, hand.CurrentRound.IsFacingRaise, hand.CurrentRound.GetLegalActions(), personality, random, hand.Bullets.Pot);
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

        private static void Shoot(HandState hand, AIPersonality playerSeat, AIPersonality opponentSeat, IRandom random, SimulatedMatch record)
        {
            Seat shooter = hand.Shooter.Value;
            AIPersonality personality = shooter == Seat.Player ? playerSeat : opponentSeat;
            if (hand.IsFoldShot)
            {
                // 상대가 포기했다: 최대 1발로 쏠지 고른다
                int foldLoad = AIBrain.ChooseFoldShot(hand.Bullets.Get(shooter), hand.MaxLoad, hand.Candles.Get(shooter.Other()), personality);
                if (foldLoad <= 0)
                {
                    hand.DeclineShot();
                    record.FoldShotsDeclined[(int)shooter]++;
                    return;
                }

                ShotResult foldShot = hand.Fire(foldLoad, random);
                record.FoldShots[(int)shooter]++;
                record.Shots[(int)shooter]++;
                record.Loaded[(int)shooter] += foldLoad;
                record.CandlesHit[(int)shooter] += foldShot.CandlesLost;
                return;
            }

            int load = AIBrain.ChooseLoad(hand.Bullets.Get(shooter), hand.Candles.Get(shooter.Other()), personality, random);
            if (AIBrain.ChooseStimulant(load, hand.CanUseItem(shooter, ItemType.Stimulant), personality))
            {
                hand.UseItem(shooter, ItemType.Stimulant, random);
                record.ItemsUsed[(int)shooter]++;
                record.Stimulants[(int)shooter]++;
            }

            ShotResult shot = hand.Fire(load, random);
            record.Shots[(int)shooter]++;
            record.Loaded[(int)shooter] += load;
            record.CandlesHit[(int)shooter] += shot.CandlesLost;
        }

        /// <summary>여러 승부를 돌려 요약한다.</summary>
        public static SimulationSummary RunMany(string name, MatchConfig config, AIPersonality playerSeat, AIPersonality opponentSeat, int matches, int seed, int iterations = 200, ItemConfig itemConfig = null)
        {
            var random = new GameRandom(seed);
            var summary = new SimulationSummary(name, matches);
            for (int i = 0; i < matches; i++)
            {
                summary.Add(Run(config, playerSeat, opponentSeat, random, iterations, itemConfig));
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

        /// <summary>가장 오래 걸린 승부의 판 수.</summary>
        public int MaxHands
        {
            get
            {
                int max = 0;
                foreach (SimulatedMatch match in _matches)
                {
                    max = Math.Max(max, match.Hands);
                }

                return max;
            }
        }

        public double ShowdownRate => Ratio(m => m.Showdowns, m => m.Hands);

        public double RaisesPerHand(Seat seat) => Ratio(m => m.Raises[(int)seat], m => m.Hands);

        public double FoldsPerHand(Seat seat) => Ratio(m => m.Folds[(int)seat], m => m.Hands);

        public double BluffsPerHand(Seat seat) => Ratio(m => m.Bluffs[(int)seat], m => m.Hands);

        public double ItemsPerHand(Seat seat) => Ratio(m => m.ItemsUsed[(int)seat], m => m.Hands);

        /// <summary>쏠 때 평균 장전 수.</summary>
        public double AverageLoad(Seat seat) => Ratio(m => m.Loaded[(int)seat], m => m.Shots[(int)seat]);

        /// <summary>쏠 때마다 평균으로 끈 촛불 수.</summary>
        public double CandlesPerShot(Seat seat) => Ratio(m => m.CandlesHit[(int)seat], m => m.Shots[(int)seat]);

        /// <summary>전체 발사 중 맞은 비율 (끈 촛불 ÷ 발사, 각성제로 2개를 끄면 1을 넘을 수 있다).</summary>
        public double CandlesPerShotAll => Ratio(m => m.CandlesHit[0] + m.CandlesHit[1], m => m.Shots[0] + m.Shots[1]);

        public double ShotsPerHand => Ratio(m => m.Shots[0] + m.Shots[1], m => m.Hands);

        /// <summary>판당 포기한 상대에게 쏜 횟수 (양쪽 합).</summary>
        public double FoldShotsPerHand => Ratio(m => m.FoldShots[0] + m.FoldShots[1], m => m.Hands);

        public static string CsvHeader =>
            "matchup,matches,player_win_rate,avg_hands,max_hands,showdown_rate,shots_per_hand,fold_shots_per_hand,candles_per_shot,player_avg_load,opponent_avg_load,player_raise_per_hand,opponent_raise_per_hand,player_fold_per_hand,opponent_fold_per_hand,opponent_bluff_per_hand,player_items_per_hand,opponent_items_per_hand";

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
                MaxHands.ToString(),
                F(ShowdownRate),
                F(ShotsPerHand),
                F(FoldShotsPerHand),
                F(CandlesPerShotAll),
                F(AverageLoad(Seat.Player)),
                F(AverageLoad(Seat.Opponent)),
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

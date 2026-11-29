using System;
using System.Collections.Generic;

namespace LastGamble.Core
{
    /// <summary>
    /// 6연발 리볼버 (CLAUDE.md 4-9). 장전한 총알은 무작위 약실에 들어가고(실린더를 돌린다), 방아쇠를 당길 때마다
    /// 다음 약실로 넘어간다. 각성제를 쓰면 다시 돌리지 않고 한 번 더 당긴다.
    /// </summary>
    public static class Revolver
    {
        public const int Chambers = RuleConfig.ChamberCount;

        /// <summary>loaded발을 서로 다른 무작위 약실에 넣은 실린더 (true = 총알).</summary>
        public static bool[] Load(int loaded, IRandom random)
        {
            if (loaded < 0 || loaded > Chambers)
            {
                throw new ArgumentOutOfRangeException(nameof(loaded), loaded, "장전은 0~" + Chambers + "발.");
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var order = new int[Chambers];
            for (int i = 0; i < Chambers; i++)
            {
                order[i] = i;
            }

            for (int i = Chambers - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            var chambers = new bool[Chambers];
            for (int i = 0; i < loaded; i++)
            {
                chambers[order[i]] = true;
            }

            return chambers;
        }

        /// <summary>
        /// loaded발을 넣고 실린더를 돌린 뒤 이어서 pulls번 당겼을 때 한 발 이상 맞을 확률.
        /// = 1 - C(6-loaded, pulls) / C(6, pulls). 1번이면 loaded/6.
        /// </summary>
        public static double HitChance(int loaded, int pulls = 1)
        {
            if (loaded <= 0 || pulls <= 0)
            {
                return 0d;
            }

            loaded = Math.Min(loaded, Chambers);
            pulls = Math.Min(pulls, Chambers);
            return 1d - Choose(Chambers - loaded, pulls) / Choose(Chambers, pulls);
        }

        /// <summary>pulls번 당겨 모두 맞을 확률 = C(loaded, pulls) / C(6, pulls).</summary>
        public static double AllHitChance(int loaded, int pulls)
        {
            if (loaded <= 0 || pulls <= 0)
            {
                return 0d;
            }

            loaded = Math.Min(loaded, Chambers);
            pulls = Math.Min(pulls, Chambers);
            return Choose(loaded, pulls) / Choose(Chambers, pulls);
        }

        /// <summary>평균으로 꺼지는 촛불 수 = pulls × loaded / 6 (맞아도 멈추지 않으므로).</summary>
        public static double ExpectedHits(int loaded, int pulls = 1)
        {
            if (loaded <= 0 || pulls <= 0)
            {
                return 0d;
            }

            return Math.Min(pulls, Chambers) * Math.Min(loaded, Chambers) / (double)Chambers;
        }

        private static double Choose(int n, int k)
        {
            if (k < 0 || k > n)
            {
                return 0d;
            }

            double result = 1d;
            for (int i = 1; i <= k; i++)
            {
                result = result * (n - k + i) / i;
            }

            return result;
        }
    }

    /// <summary>발사 한 번의 결과 (CLAUDE.md 4-9).</summary>
    public sealed class ShotResult
    {
        private readonly List<bool> _pulls;

        internal ShotResult(Seat shooter, int loaded, bool[] chambers, int startChamber, List<bool> pulls, int candlesLost, bool usedStimulant)
        {
            Shooter = shooter;
            Loaded = loaded;
            Chambers = chambers;
            StartChamber = startChamber;
            _pulls = pulls;
            CandlesLost = candlesLost;
            UsedStimulant = usedStimulant;
        }

        /// <summary>쏜 자리 (쇼다운 승자).</summary>
        public Seat Shooter { get; }

        /// <summary>맞는 자리 (쇼다운 패자).</summary>
        public Seat Target => Shooter.Other();

        /// <summary>장전한 총알 수 (발사 뒤 모두 사라진다).</summary>
        public int Loaded { get; }

        /// <summary>실린더 6칸 (true = 총알).</summary>
        public IReadOnlyList<bool> Chambers { get; }

        /// <summary>돌린 뒤 첫 방아쇠가 닿은 약실.</summary>
        public int StartChamber { get; }

        /// <summary>방아쇠를 당긴 순서대로 맞았는지. 각성제를 쓰면 2번 (상대 촛불이 0이 되면 그 자리에서 멈춘다).</summary>
        public IReadOnlyList<bool> Pulls => _pulls;

        public int Hits
        {
            get
            {
                int hits = 0;
                foreach (bool pull in _pulls)
                {
                    if (pull)
                    {
                        hits++;
                    }
                }

                return hits;
            }
        }

        /// <summary>이 발사로 꺼진 촛불 수.</summary>
        public int CandlesLost { get; }

        public bool UsedStimulant { get; }

        public override string ToString()
        {
            var text = new System.Text.StringBuilder();
            text.Append(Shooter).Append(" → ").Append(Target).Append(' ').Append(Loaded).Append("발 장전, ");
            for (int i = 0; i < _pulls.Count; i++)
            {
                text.Append(i == 0 ? string.Empty : " / ").Append(_pulls[i] ? "탕" : "딸깍");
            }

            return text.ToString();
        }
    }
}

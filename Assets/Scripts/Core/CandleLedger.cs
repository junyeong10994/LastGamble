using System;

namespace LastGamble.Core
{
    /// <summary>
    /// 양쪽의 촛불 (= 목숨, CLAUDE.md 4-2). 총알 룰렛 규칙에서는 베팅에 쓰지 않는다.
    /// 리볼버에 맞으면 1개씩 꺼지고, 꺼진 촛불은 자리에 남아 라이터로 다시 켤 수 있다 (시작 개수 초과 불가).
    /// </summary>
    public sealed class CandleLedger
    {
        private readonly int[] _lit = new int[2];
        private readonly int[] _starting = new int[2];

        public CandleLedger(int playerCandles, int opponentCandles)
        {
            if (playerCandles < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCandles), playerCandles, "촛불 수는 0 이상이어야 한다.");
            }

            if (opponentCandles < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(opponentCandles), opponentCandles, "촛불 수는 0 이상이어야 한다.");
            }

            _lit[(int)Seat.Player] = playerCandles;
            _lit[(int)Seat.Opponent] = opponentCandles;
            _starting[(int)Seat.Player] = playerCandles;
            _starting[(int)Seat.Opponent] = opponentCandles;
        }

        /// <summary>이 자리에 켜져 있는 촛불 수 (= 남은 목숨).</summary>
        public int Get(Seat seat)
        {
            return _lit[(int)seat];
        }

        /// <summary>승부 시작 시 촛불 수 (라이터의 상한, 테이블에 놓인 촛불 수).</summary>
        public int GetStarting(Seat seat)
        {
            return _starting[(int)seat];
        }

        /// <summary>꺼진 촛불 수.</summary>
        public int GetExtinguished(Seat seat)
        {
            return _starting[(int)seat] - _lit[(int)seat];
        }

        /// <summary>라이터를 쓸 수 있는지: 꺼진 촛불이 있을 때만 (켜진 촛불이 시작 수보다 적을 때).</summary>
        public bool CanRelight(Seat seat)
        {
            return _lit[(int)seat] < _starting[(int)seat];
        }

        /// <summary>라이터: 꺼진 촛불 하나를 다시 켠다.</summary>
        public void Relight(Seat seat)
        {
            if (!CanRelight(seat))
            {
                throw new InvalidOperationException(seat + "의 촛불이 모두 켜져 있다 (시작 " + GetStarting(seat) + "개).");
            }

            _lit[(int)seat]++;
        }

        /// <summary>총에 맞았다: 촛불 하나가 꺼진다. 이미 0이면 false.</summary>
        public bool Extinguish(Seat seat)
        {
            if (_lit[(int)seat] <= 0)
            {
                return false;
            }

            _lit[(int)seat]--;
            return true;
        }
    }
}

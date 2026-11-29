using System;

namespace LastGamble.Core
{
    /// <summary>
    /// 양쪽의 남은 촛불과 판돈을 관리한다 (촛불 = 목숨이자 칩, CLAUDE.md 4-2).
    /// 촛불은 사라지지 않고 자리 ↔ 판돈 사이로만 이동하므로 Total은 일정하다 (라이터로 새 촛불을 만들 때만 1씩 늘어난다).
    /// </summary>
    public sealed class CandleLedger
    {
        private readonly int[] _stacks = new int[2];
        private readonly int[] _starting = new int[2];
        private readonly int[] _committed = new int[2];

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

            _stacks[(int)Seat.Player] = playerCandles;
            _stacks[(int)Seat.Opponent] = opponentCandles;
            _starting[(int)Seat.Player] = playerCandles;
            _starting[(int)Seat.Opponent] = opponentCandles;
        }

        /// <summary>현재 판돈.</summary>
        public int Pot { get; private set; }

        /// <summary>양쪽 촛불 + 판돈. 승부 내내 변하지 않는다.</summary>
        public int Total => _stacks[0] + _stacks[1] + Pot;

        /// <summary>이 자리에 남은(켜져 있는) 촛불 수.</summary>
        public int Get(Seat seat)
        {
            return _stacks[(int)seat];
        }

        /// <summary>승부 시작 시 촛불 수 (라이터의 상한).</summary>
        public int GetStarting(Seat seat)
        {
            return _starting[(int)seat];
        }

        /// <summary>이번 판에 이 자리가 판돈에 건 촛불 수. 판돈을 정산하면 0이 된다.</summary>
        public int GetCommitted(Seat seat)
        {
            return _committed[(int)seat];
        }

        /// <summary>이 자리가 가진 촛불 = 앞에 놓인 것 + 이번 판에 판돈으로 건 것.</summary>
        public int GetOwned(Seat seat)
        {
            return Get(seat) + GetCommitted(seat);
        }

        /// <summary>
        /// 라이터를 쓸 수 있는지: 가진 촛불(판돈에 건 것 포함 = 목숨)이 승부 시작 수보다 적을 때만.
        /// 촛불이 목숨이므로 처음 개수보다 늘어나지는 않는다 (플레이테스트 후 결정).
        /// </summary>
        public bool CanAddCandle(Seat seat)
        {
            return GetOwned(seat) < GetStarting(seat);
        }

        /// <summary>라이터: 이 자리 앞에 새 촛불 하나를 켠다 (승부 시작 수까지).</summary>
        public void AddCandle(Seat seat)
        {
            if (!CanAddCandle(seat))
            {
                throw new InvalidOperationException(seat + "의 촛불이 이미 처음 개수(" + GetStarting(seat) + ")만큼 있다.");
            }

            _stacks[(int)seat]++;
        }

        /// <summary>자리에서 자리로 촛불을 옮긴다 (박카스 추가 정산). 모자라면 있는 만큼만. 옮긴 개수를 돌려준다.</summary>
        public int Transfer(Seat from, Seat to, int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            int moved = Math.Min(amount, _stacks[(int)from]);
            _stacks[(int)from] -= moved;
            _stacks[(int)to] += moved;
            return moved;
        }

        /// <summary>이 자리의 촛불을 판돈으로 옮긴다.</summary>
        public void Bet(Seat seat, int amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "거는 촛불 수는 1 이상이어야 한다.");
            }

            if (_stacks[(int)seat] < amount)
            {
                throw new InvalidOperationException(seat + "의 촛불이 부족하다. (남은 수: " + _stacks[(int)seat] + ", 필요: " + amount + ")");
            }

            _stacks[(int)seat] -= amount;
            _committed[(int)seat] += amount;
            Pot += amount;
        }

        /// <summary>판돈 전부를 승자에게 준다. 가져간 촛불 수를 돌려준다.</summary>
        public int AwardPot(Seat winner)
        {
            int won = Pot;
            _stacks[(int)winner] += won;
            ClearPot();
            return won;
        }

        /// <summary>무승부: 판돈을 정확히 반씩 나눈다. 판돈은 항상 짝수여야 한다 (CLAUDE.md 4-5).</summary>
        public void SplitPot()
        {
            if (Pot % 2 != 0)
            {
                throw new InvalidOperationException("판돈이 홀수라 반으로 나눌 수 없다: " + Pot);
            }

            int half = Pot / 2;
            _stacks[(int)Seat.Player] += half;
            _stacks[(int)Seat.Opponent] += half;
            ClearPot();
        }

        private void ClearPot()
        {
            Pot = 0;
            _committed[0] = 0;
            _committed[1] = 0;
        }
    }
}

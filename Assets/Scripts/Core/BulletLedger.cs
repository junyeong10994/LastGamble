using System;

namespace LastGamble.Core
{
    /// <summary>
    /// 양쪽이 가진 총알과 판에 걸린 총알 (총알 = 판돈, CLAUDE.md 4-2, 4-5).
    /// 베팅하면 자리 → 판돈으로 옮겨지고, 판이 끝나면 승자가 전부 가져가거나(포기·쇼다운) 각자 돌려받는다(무승부).
    /// 리볼버에 넣은 총알은 발사 뒤 사라진다(Spend). 판이 끝날 때마다 새 총알을 받는다(Grant).
    /// </summary>
    public sealed class BulletLedger
    {
        private readonly int[] _held = new int[2];
        private readonly int[] _committed = new int[2];

        public BulletLedger(int playerBullets, int opponentBullets)
        {
            if (playerBullets < 0 || opponentBullets < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerBullets), "총알 수는 0 이상이어야 한다.");
            }

            _held[(int)Seat.Player] = playerBullets;
            _held[(int)Seat.Opponent] = opponentBullets;
        }

        /// <summary>판에 걸린 총알.</summary>
        public int Pot { get; private set; }

        /// <summary>이 자리 앞에 남은 총알 (베팅에 쓸 수 있는 것).</summary>
        public int Get(Seat seat)
        {
            return _held[(int)seat];
        }

        /// <summary>이번 판에 이 자리가 건 총알. 정산하면 0이 된다.</summary>
        public int GetCommitted(Seat seat)
        {
            return _committed[(int)seat];
        }

        /// <summary>이 자리의 총알을 판에 건다.</summary>
        public void Bet(Seat seat, int amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "거는 총알은 1발 이상이어야 한다.");
            }

            if (_held[(int)seat] < amount)
            {
                throw new InvalidOperationException(seat + "의 총알이 부족하다. (남은 수: " + _held[(int)seat] + ", 필요: " + amount + ")");
            }

            _held[(int)seat] -= amount;
            _committed[(int)seat] += amount;
            Pot += amount;
        }

        /// <summary>판에 걸린 총알 전부를 승자에게 준다. 가져간 수를 돌려준다.</summary>
        public int AwardPot(Seat winner)
        {
            int won = Pot;
            _held[(int)winner] += won;
            ClearPot();
            return won;
        }

        /// <summary>무승부: 각자 건 총알을 그대로 돌려받는다.</summary>
        public void ReturnPot()
        {
            _held[0] += _committed[0];
            _held[1] += _committed[1];
            ClearPot();
        }

        /// <summary>리볼버에 넣는다: 가진 총알에서 빠지고, 발사 뒤 사라진다.</summary>
        public void Spend(Seat seat, int amount)
        {
            if (amount < 0 || amount > _held[(int)seat])
            {
                throw new InvalidOperationException(seat + "의 총알 " + _held[(int)seat] + "발로 " + amount + "발을 넣을 수 없다.");
            }

            _held[(int)seat] -= amount;
        }

        /// <summary>판 종료 지급 등: 새 총알을 받는다.</summary>
        public void Grant(Seat seat, int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            _held[(int)seat] += amount;
        }

        private void ClearPot()
        {
            Pot = 0;
            _committed[0] = 0;
            _committed[1] = 0;
        }
    }
}

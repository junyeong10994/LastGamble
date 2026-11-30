using System;

namespace LastGamble.Core
{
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

        public int Pot { get; private set; }

        public int Get(Seat seat)
        {
            return _held[(int)seat];
        }

        public int GetCommitted(Seat seat)
        {
            return _committed[(int)seat];
        }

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

        public int AwardPot(Seat winner)
        {
            int won = Pot;
            _held[(int)winner] += won;
            ClearPot();
            return won;
        }

        public void ReturnPot()
        {
            _held[0] += _committed[0];
            _held[1] += _committed[1];
            ClearPot();
        }

        public void Spend(Seat seat, int amount)
        {
            if (amount < 0 || amount > _held[(int)seat])
            {
                throw new InvalidOperationException(seat + "의 총알 " + _held[(int)seat] + "발로 " + amount + "발을 넣을 수 없다.");
            }

            _held[(int)seat] -= amount;
        }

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

namespace LastGamble.Core
{
    /// <summary>
    /// 테이블의 두 자리. 주인공은 항상 Player, 상대(플레이어 2~4, 사신)는 Opponent.
    /// </summary>
    public enum Seat
    {
        Player = 0,
        Opponent = 1,
    }

    public static class SeatExtensions
    {
        /// <summary>맞은편 자리.</summary>
        public static Seat Other(this Seat seat)
        {
            return seat == Seat.Player ? Seat.Opponent : Seat.Player;
        }
    }
}

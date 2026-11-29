using System;

namespace LastGamble.Core
{
    /// <summary>
    /// 족보 (내 카드 2장 + 공용 카드 1장). 값이 클수록 강하다. CLAUDE.md 4-6.
    /// </summary>
    public enum HandRank
    {
        /// <summary>없음.</summary>
        None = 0,

        /// <summary>쌍: 같은 숫자 2장.</summary>
        Pair = 1,

        /// <summary>동색: 3장 모두 같은 색.</summary>
        Flush = 2,

        /// <summary>행렬: 연속 숫자 3장 (순환하지 않음).</summary>
        Straight = 3,

        /// <summary>촛불 행렬: 연속 숫자 3장 + 같은 색.</summary>
        StraightFlush = 4,

        /// <summary>사신의 패: 같은 숫자 3장 (사신 카드가 있어야만 가능).</summary>
        Trips = 5,
    }

    public static class HandRankExtensions
    {
        /// <summary>게임 안에서 보여줄 족보 이름.</summary>
        public static string ToKoreanName(this HandRank rank)
        {
            switch (rank)
            {
                case HandRank.Trips:
                    return "사신의 패";
                case HandRank.StraightFlush:
                    return "촛불 행렬";
                case HandRank.Straight:
                    return "행렬";
                case HandRank.Flush:
                    return "동색";
                case HandRank.Pair:
                    return "쌍";
                case HandRank.None:
                    return "없음";
                default:
                    throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }
    }
}

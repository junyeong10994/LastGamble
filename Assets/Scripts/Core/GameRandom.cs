using System;

namespace LastGamble.Core
{
    /// <summary>
    /// Core에서 쓰는 랜덤 인터페이스. 테스트에서는 시드를 고정한 GameRandom을 넣어 결과를 재현한다.
    /// </summary>
    public interface IRandom
    {
        /// <summary>0 이상 maxExclusive 미만의 정수.</summary>
        int Next(int maxExclusive);

        /// <summary>minInclusive 이상 maxExclusive 미만의 정수.</summary>
        int Next(int minInclusive, int maxExclusive);

        /// <summary>0.0 이상 1.0 미만의 실수.</summary>
        double NextDouble();
    }

    /// <summary>
    /// 시드를 넣을 수 있는 System.Random 래퍼. 게임의 모든 랜덤은 이 클래스로 통일한다.
    /// (UnityEngine.Random은 Core에서 쓰지 않는다.)
    /// </summary>
    public sealed class GameRandom : IRandom
    {
        private readonly Random _random;

        /// <summary>현재 시각으로 시드를 정한다. 사용된 시드는 Seed로 확인할 수 있다.</summary>
        public GameRandom() : this(Environment.TickCount)
        {
        }

        public GameRandom(int seed)
        {
            Seed = seed;
            _random = new Random(seed);
        }

        /// <summary>이 인스턴스의 시드 (버그 재현·로그용).</summary>
        public int Seed { get; }

        public int Next(int maxExclusive)
        {
            return _random.Next(maxExclusive);
        }

        public int Next(int minInclusive, int maxExclusive)
        {
            return _random.Next(minInclusive, maxExclusive);
        }

        public double NextDouble()
        {
            return _random.NextDouble();
        }
    }
}

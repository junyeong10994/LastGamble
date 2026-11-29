using System;

namespace LastGamble.Core
{
    /// <summary>
    /// "총알 룰렛" 규칙의 수치 (CLAUDE.md 4-2, 4-5, 4-9). 에디터에서는 RuleConfigAsset(Assets/Data/RuleConfig.asset)으로 조정한다.
    /// 촛불 = 목숨, 총알 = 판돈. 실린더 칸 수(6)는 리볼버의 모양이라 바꾸지 않는다.
    /// </summary>
    public sealed class RuleConfig
    {
        public const int DefaultPlayerCandles = 4;
        public const int DefaultOpponentCandles = 4;
        public const int DefaultReaperCandles = 5;
        public const int DefaultStartingBullets = 2;
        public const int DefaultBulletsPerHand = 3;
        public const int DefaultBulletsAfterFold = 2;
        public const int DefaultMaxRaisesPerRound = 3;
        public const int DefaultFoldShotMaxLoad = 2;
        public const int DefaultMaxConsecutiveFolds = 2;

        /// <summary>리볼버 실린더의 약실 수 (= 한 번에 넣을 수 있는 최대 총알).</summary>
        public const int ChamberCount = 6;

        /// <summary>레이즈 한 번에 더 거는 총알 (1발씩).</summary>
        public const int RaiseAmount = 1;

        public RuleConfig(
            int playerCandles = DefaultPlayerCandles,
            int opponentCandles = DefaultOpponentCandles,
            int reaperCandles = DefaultReaperCandles,
            int startingBullets = DefaultStartingBullets,
            int bulletsPerHand = DefaultBulletsPerHand,
            int bulletsAfterFold = DefaultBulletsAfterFold,
            int maxRaisesPerRound = DefaultMaxRaisesPerRound,
            int foldShotMaxLoad = DefaultFoldShotMaxLoad,
            int maxConsecutiveFolds = DefaultMaxConsecutiveFolds)
        {
            if (maxConsecutiveFolds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxConsecutiveFolds));
            }

            MaxConsecutiveFolds = maxConsecutiveFolds;
            if (foldShotMaxLoad < 0 || foldShotMaxLoad > ChamberCount)
            {
                throw new ArgumentOutOfRangeException(nameof(foldShotMaxLoad), "포기한 상대에게 넣을 수 있는 총알은 0~6발.");
            }

            FoldShotMaxLoad = foldShotMaxLoad;
            if (playerCandles < 1 || opponentCandles < 1 || reaperCandles < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCandles), "시작 촛불은 1개 이상이어야 한다.");
            }

            if (startingBullets < 0 || bulletsPerHand < 0 || bulletsAfterFold < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startingBullets), "총알 수는 0 이상이어야 한다.");
            }

            if (maxRaisesPerRound < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRaisesPerRound));
            }

            PlayerCandles = playerCandles;
            OpponentCandles = opponentCandles;
            ReaperCandles = reaperCandles;
            StartingBullets = startingBullets;
            BulletsPerHand = bulletsPerHand;
            BulletsAfterFold = bulletsAfterFold;
            MaxRaisesPerRound = maxRaisesPerRound;
        }

        /// <summary>
        /// 상대가 포기했을 때 이긴 쪽이 쏠 수 있는 최대 장전 수 (쏠지 말지는 이긴 쪽이 고른다, 각성제 불가).
        /// 0이면 포기하면 발사가 없다 (총알 룰렛 첫 규칙). 기본 2발 (플레이 후 1 → 2).
        /// </summary>
        public int FoldShotMaxLoad { get; }

        /// <summary>연속으로 포기할 수 있는 판 수. 기본 2 = 세 판 연속으로는 포기할 수 없다. 0이면 제한 없음.</summary>
        public int MaxConsecutiveFolds { get; }

        /// <summary>기획서 기본값: 촛불 4/4/5, 시작 총알 2, 판마다 +3 (포기하면 +2), 라운드당 레이즈 3회, 포기한 상대에게 최대 2발, 포기는 2판 연속까지.</summary>
        public static RuleConfig Default => new RuleConfig();

        /// <summary>주인공의 시작 촛불.</summary>
        public int PlayerCandles { get; }

        /// <summary>플레이어 2·3·4의 시작 촛불.</summary>
        public int OpponentCandles { get; }

        /// <summary>사신의 시작 촛불.</summary>
        public int ReaperCandles { get; }

        /// <summary>승부 시작 때 각자 받는 총알.</summary>
        public int StartingBullets { get; }

        /// <summary>판이 끝날 때마다 각자 받는 총알.</summary>
        public int BulletsPerHand { get; }

        /// <summary>그 판에서 포기한 쪽이 받는 총알 (공짜 포기를 막는 벌칙).</summary>
        public int BulletsAfterFold { get; }

        /// <summary>한 베팅 라운드에서 할 수 있는 레이즈(리레이즈 포함) 횟수.</summary>
        public int MaxRaisesPerRound { get; }

        public int GetOpponentCandles(OpponentId opponent)
        {
            return opponent == OpponentId.Reaper ? ReaperCandles : OpponentCandles;
        }

        public override string ToString()
        {
            return "촛불 " + PlayerCandles + "/" + OpponentCandles + "/" + ReaperCandles + ", 총알 시작 " + StartingBullets + " 판마다 +" + BulletsPerHand
                + " (포기 +" + BulletsAfterFold + "), 레이즈 " + MaxRaisesPerRound + "회, 포기한 상대에게 최대 " + FoldShotMaxLoad + "발, 포기는 " + MaxConsecutiveFolds + "판 연속까지";
        }
    }
}

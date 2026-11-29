using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// "총알 룰렛" 규칙 수치 (CLAUDE.md 4-2, 4-5). 에디터에서 바로 바꿀 수 있다 (Assets/Data/RuleConfig.asset).
    /// 촛불 = 목숨, 총알 = 판돈. 실린더는 6칸으로 고정.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Gamble/Rule Config", fileName = "RuleConfig")]
    public sealed class RuleConfigAsset : ScriptableObject
    {
        public const string AssetPath = "Assets/Data/RuleConfig.asset";

        [Header("시작 촛불 (목숨)")]
        [SerializeField, Min(1)] private int playerCandles = RuleConfig.DefaultPlayerCandles;
        [Tooltip("플레이어 2·3·4")]
        [SerializeField, Min(1)] private int opponentCandles = RuleConfig.DefaultOpponentCandles;
        [SerializeField, Min(1)] private int reaperCandles = RuleConfig.DefaultReaperCandles;

        [Header("총알 (판돈)")]
        [Tooltip("승부 시작 때 각자 받는 총알")]
        [SerializeField, Min(0)] private int startingBullets = RuleConfig.DefaultStartingBullets;
        [Tooltip("판이 끝날 때마다 각자 받는 총알")]
        [SerializeField, Min(0)] private int bulletsPerHand = RuleConfig.DefaultBulletsPerHand;
        [Tooltip("그 판에서 포기한 쪽이 받는 총알 (공짜 포기를 막는 벌칙)")]
        [SerializeField, Min(0)] private int bulletsAfterFold = RuleConfig.DefaultBulletsAfterFold;

        [Header("베팅")]
        [Tooltip("한 베팅 라운드에서 할 수 있는 레이즈(리레이즈 포함) 횟수. 레이즈는 1발씩")]
        [SerializeField, Min(0)] private int maxRaisesPerRound = RuleConfig.DefaultMaxRaisesPerRound;

        [Header("포기")]
        [Tooltip("상대가 포기했을 때 이긴 쪽이 쏠 수 있는 최대 장전 수 (쏠지 말지는 이긴 쪽이 고른다). 0 = 포기하면 발사 없음")]
        [SerializeField, Range(0, 6)] private int foldShotMaxLoad = RuleConfig.DefaultFoldShotMaxLoad;
        [Tooltip("연속으로 포기할 수 있는 판 수 (2 = 세 판 연속 포기 불가). 0 = 제한 없음")]
        [SerializeField, Min(0)] private int maxConsecutiveFolds = RuleConfig.DefaultMaxConsecutiveFolds;

        public RuleConfig ToConfig()
        {
            return new RuleConfig(playerCandles, opponentCandles, reaperCandles, startingBullets, bulletsPerHand, bulletsAfterFold, maxRaisesPerRound, foldShotMaxLoad, maxConsecutiveFolds);
        }
    }
}

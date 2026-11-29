using LastGamble.AI;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// 상대 AI 성향 (CLAUDE.md 5-2, 5-3). 에디터에서 바로 조정할 수 있도록 에셋으로 둔다 (Assets/Data/AI).
    /// 조정 이력은 DEVLOG.md에 "초기값 → 조정값 → 근거"로 남긴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Gamble/AI Profile", fileName = "AI_")]
    public sealed class AIProfile : ScriptableObject
    {
        [SerializeField] private OpponentId opponent;

        [Header("베팅 성향 (승률 기준)")]
        [Tooltip("레이즈를 받았을 때 추정 승률이 이 값(+ 판돈 보정) 미만이면 포기")]
        [SerializeField, Range(0f, 1f)] private float foldThreshold = 0.35f;
        [Tooltip("추정 승률이 이 값 이상이면 레이즈")]
        [SerializeField, Range(0f, 1f)] private float raiseThreshold = 0.65f;
        [Tooltip("승률이 포기 기준 미만이어도 이 확률로 레이즈 (블러핑)")]
        [SerializeField, Range(0f, 1f)] private float bluffProbability = 0.1f;
        [Tooltip("판에 걸린 총알 1발당 포기 기준을 올리는 양 (걸린 총알이 많을수록 조금 더 조심)")]
        [SerializeField, Range(0f, 0.1f)] private float potFoldStep = (float)AIPersonality.DefaultPotFoldStep;
        [Tooltip("판돈 보정의 최대치")]
        [SerializeField, Range(0f, 0.5f)] private float potFoldMax = (float)AIPersonality.DefaultPotFoldMax;
        [Tooltip("레이즈를 받았을 때 승률이 레이즈 기준 + 이 값 이상이면 리레이즈")]
        [SerializeField, Range(0f, 0.5f)] private float reRaiseMargin = (float)AIPersonality.DefaultReRaiseMargin;

        [Header("장전 (이겨서 쏠 때)")]
        [Tooltip("다음 베팅용으로 남길 총알 (최소~최대 사이에서 무작위). 공격적이면 0, 신중하면 2")]
        [SerializeField, Min(0)] private int reserveMin;
        [SerializeField, Min(0)] private int reserveMax;
        [Tooltip("상대 촛불이 1개면 남기지 않고 최대한 넣는다 (끝내기)")]
        [SerializeField] private bool finishWhenTargetLow = true;

        [Header("아이템")]
        [Tooltip("내 촛불이 이 수 이하일 때 라이터를 쓴다")]
        [SerializeField, Min(0)] private int lighterMaxCandles = AIPersonality.DefaultLighterMaxCandles;
        [Tooltip("장전이 이 수 이상일 때 각성제를 쓴다")]
        [SerializeField, Range(1, 6)] private int stimulantMinLoad = AIPersonality.DefaultStimulantMinLoad;

        [Header("계산·연출")]
        [Tooltip("몬테카를로 시뮬레이션 횟수")]
        [SerializeField, Min(50)] private int iterations = 500;
        [Tooltip("행동 전 생각하는 연출 (초). 플레이테스트 의견으로 0.8~1.5 → 1.3~2.3")]
        [SerializeField] private float minThinkSeconds = DefaultMinThink;
        [SerializeField] private float maxThinkSeconds = DefaultMaxThink;

        public const float DefaultMinThink = 1.3f;
        public const float DefaultMaxThink = 2.3f;

        public OpponentId Opponent => opponent;

        public int Iterations => iterations;

        public float MinThinkSeconds => minThinkSeconds;

        public float MaxThinkSeconds => maxThinkSeconds;

        public AIPersonality Personality => new AIPersonality(
            foldThreshold, raiseThreshold, bluffProbability, reserveMin, reserveMax, finishWhenTargetLow,
            potFoldStep, potFoldMax, reRaiseMargin, lighterMaxCandles, stimulantMinLoad);

        /// <summary>기획서 초기값으로 되돌린다 (빌더가 새 에셋을 만들 때 사용).</summary>
        public void ResetToDesignDefaults(OpponentId id)
        {
            opponent = id;
            AIPersonality defaults = AIPersonality.Default(id);
            foldThreshold = (float)defaults.FoldThreshold;
            raiseThreshold = (float)defaults.RaiseThreshold;
            bluffProbability = (float)defaults.BluffProbability;
            potFoldStep = (float)defaults.PotFoldStep;
            potFoldMax = (float)defaults.PotFoldMax;
            reRaiseMargin = (float)defaults.ReRaiseMargin;
            reserveMin = defaults.ReserveMin;
            reserveMax = defaults.ReserveMax;
            finishWhenTargetLow = defaults.FinishWhenTargetLow;
            lighterMaxCandles = defaults.LighterMaxCandles;
            stimulantMinLoad = defaults.StimulantMinLoad;
            iterations = HandStrengthEstimator.DefaultIterations;
            minThinkSeconds = DefaultMinThink;
            maxThinkSeconds = DefaultMaxThink;
        }
    }
}

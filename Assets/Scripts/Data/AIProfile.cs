using LastGamble.AI;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// 상대 AI 성향 (CLAUDE.md 5-2). 에디터에서 바로 조정할 수 있도록 에셋으로 둔다 (Assets/Data/AI).
    /// 조정 이력은 DEVLOG.md에 "초기값 → 조정값 → 근거"로 남긴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Gamble/AI Profile", fileName = "AI_")]
    public sealed class AIProfile : ScriptableObject
    {
        [SerializeField] private OpponentId opponent;

        [Header("성향 (승률 기준)")]
        [Tooltip("레이즈를 받았을 때 추정 승률이 이 값 미만이면 포기")]
        [SerializeField, Range(0f, 1f)] private float foldThreshold = 0.35f;
        [Tooltip("추정 승률이 이 값 이상이면 레이즈")]
        [SerializeField, Range(0f, 1f)] private float raiseThreshold = 0.65f;
        [Tooltip("승률이 포기 기준 미만이어도 이 확률로 레이즈 (블러핑)")]
        [SerializeField, Range(0f, 1f)] private float bluffProbability = 0.1f;

        [Header("계산·연출")]
        [Tooltip("몬테카를로 시뮬레이션 횟수")]
        [SerializeField, Min(50)] private int iterations = 500;
        [SerializeField] private float minThinkSeconds = 0.8f;
        [SerializeField] private float maxThinkSeconds = 1.5f;

        public OpponentId Opponent => opponent;

        public int Iterations => iterations;

        public float MinThinkSeconds => minThinkSeconds;

        public float MaxThinkSeconds => maxThinkSeconds;

        public AIPersonality Personality => new AIPersonality(foldThreshold, raiseThreshold, bluffProbability);

        /// <summary>기획서 초기값으로 되돌린다 (빌더가 새 에셋을 만들 때 사용).</summary>
        public void ResetToDesignDefaults(OpponentId id)
        {
            opponent = id;
            AIPersonality defaults = AIPersonality.Default(id);
            foldThreshold = (float)defaults.FoldThreshold;
            raiseThreshold = (float)defaults.RaiseThreshold;
            bluffProbability = (float)defaults.BluffProbability;
            iterations = HandStrengthEstimator.DefaultIterations;
            minThinkSeconds = 0.8f;
            maxThinkSeconds = 1.5f;
        }
    }
}

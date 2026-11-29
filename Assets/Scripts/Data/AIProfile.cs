using LastGamble.AI;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>기획서 기본값을 따를지, 직접 켜고 끌지.</summary>
    public enum DesignToggle
    {
        DesignDefault = 0,
        On = 1,
        Off = 2,
    }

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
        [Tooltip("박카스를 블러핑 확률만큼 승률과 무관하게 쓰는지 (기획서: 플레이어 3만)")]
        [SerializeField] private DesignToggle bacchusAsBluff = DesignToggle.DesignDefault;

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

        public AIPersonality Personality => new AIPersonality(foldThreshold, raiseThreshold, bluffProbability, BacchusAsBluff);

        private bool BacchusAsBluff =>
            bacchusAsBluff == DesignToggle.On ||
            (bacchusAsBluff == DesignToggle.DesignDefault && AIPersonality.Default(opponent).BacchusAsBluff);

        /// <summary>기획서 초기값으로 되돌린다 (빌더가 새 에셋을 만들 때 사용).</summary>
        public void ResetToDesignDefaults(OpponentId id)
        {
            opponent = id;
            AIPersonality defaults = AIPersonality.Default(id);
            foldThreshold = (float)defaults.FoldThreshold;
            raiseThreshold = (float)defaults.RaiseThreshold;
            bluffProbability = (float)defaults.BluffProbability;
            bacchusAsBluff = DesignToggle.DesignDefault;
            iterations = HandStrengthEstimator.DefaultIterations;
            minThinkSeconds = DefaultMinThink;
            maxThinkSeconds = DefaultMaxThink;
        }
    }
}

using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>테이블 위 조명이 약하게 깜빡인다 (CLAUDE.md 6-2).</summary>
    [RequireComponent(typeof(Light))]
    public sealed class LampFlicker : MonoBehaviour
    {
        [SerializeField] private float amplitude = 0.08f;
        [SerializeField] private float speed = 3f;
        [Tooltip("가끔 순간적으로 어두워지는 확률 (초당)")]
        [SerializeField] private float dipChancePerSecond = 0.05f;

        private Light _light;
        private float _seed;
        private float _dip;

        /// <summary>기준 밝기. 다른 연출이 조명 밝기를 바꿀 때는 이 값을 바꾼다.</summary>
        public float BaseIntensity { get; set; }

        private void Awake()
        {
            _light = GetComponent<Light>();
            BaseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        private void Update()
        {
            if (Random.value < dipChancePerSecond * Time.deltaTime)
            {
                _dip = 0.45f;
            }

            _dip = Mathf.MoveTowards(_dip, 0f, Time.deltaTime * 3f);
            float noise = (Mathf.PerlinNoise(_seed, Time.time * speed) - 0.5f) * 2f;
            _light.intensity = Mathf.Max(0f, BaseIntensity * (1f + noise * amplitude - _dip));
        }
    }
}

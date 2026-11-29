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
        private bool _initialized;

        /// <summary>기준 밝기 (인트로에서 조명을 켤 때 바꾼다).</summary>
        public float BaseIntensity { get; set; }

        /// <summary>분위기에 따른 밝기 배율 (상대가 바뀔수록, 내 촛불이 적을수록 어둡게).</summary>
        public float Dimming { get; set; } = 1f;

        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _light = GetComponent<Light>();
            BaseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        /// <summary>조명 색 (상대별 분위기).</summary>
        public void SetColor(Color color)
        {
            Initialize();
            _light.color = color;
        }

        /// <summary>순간적으로 어두워진다 (긴장 연출).</summary>
        public void Dip(float amount)
        {
            _dip = Mathf.Max(_dip, amount);
        }

        private void Update()
        {
            if (Random.value < dipChancePerSecond * Time.deltaTime)
            {
                _dip = 0.45f;
            }

            _dip = Mathf.MoveTowards(_dip, 0f, Time.deltaTime * 3f);
            float noise = (Mathf.PerlinNoise(_seed, Time.time * speed) - 0.5f) * 2f;
            _light.intensity = Mathf.Max(0f, BaseIntensity * Dimming * (1f + noise * amplitude - _dip));
        }
    }
}

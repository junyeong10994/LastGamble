using System.Collections;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 컷신 없이 카메라·조명만으로 하는 연출 (CLAUDE.md 2장).
    /// 시점은 고정이다 (마우스로 움직이지 않는다). 카드와 상대 얼굴이 한 화면에 들어오는 자리에 둔다.
    /// 인트로: 테이블에 엎드려 있던 시선이 천천히 들리며 조명이 켜진다. 엔딩: 마지막 정지 장면으로 카메라를 옮긴다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraDirector : MonoBehaviour
    {
        [SerializeField] private Light lamp;
        [SerializeField] private LampFlicker lampFlicker;
        [Tooltip("눈을 뜨기 전 자세: 기준 자세에서 내려간 높이(m)")]
        [SerializeField] private float wakeDrop = 0.28f;
        [Tooltip("눈을 뜨기 전 자세: 고개를 숙인 각도")]
        [SerializeField] private float wakePitch = 50f;
        [SerializeField] private float wakeRoll = 14f;

        private Vector3 _seatPosition;
        private Quaternion _seatRotation;
        private float _lampIntensity;

        private void Awake()
        {
            _seatPosition = transform.position;
            _seatRotation = transform.rotation;
            if (lampFlicker != null)
            {
                _lampIntensity = lampFlicker.BaseIntensity > 0f ? lampFlicker.BaseIntensity : (lamp != null ? lamp.intensity : 1f);
            }
            else if (lamp != null)
            {
                _lampIntensity = lamp.intensity;
            }
        }

        /// <summary>조명 기본 밝기 (연출 후 되돌릴 값).</summary>
        public float LampIntensity => _lampIntensity;

        /// <summary>눈을 뜨기 전 자세로 둔다 (고개 숙임, 조명 꺼짐).</summary>
        public void PrepareWakeUp()
        {
            transform.SetPositionAndRotation(_seatPosition + Vector3.down * wakeDrop + transform.forward * 0.12f, _seatRotation * Quaternion.Euler(wakePitch, 0f, wakeRoll));
            SetLamp(0f);
        }

        /// <summary>천천히 고개를 들고 조명이 깜빡이며 켜진다.</summary>
        public IEnumerator WakeUp(float duration)
        {
            Vector3 fromPosition = transform.position;
            Quaternion fromRotation = transform.rotation;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                float e = 1f - Mathf.Pow(1f - k, 3f);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, _seatPosition, e), Quaternion.Slerp(fromRotation, _seatRotation, e));

                // 조명: 처음엔 몇 번 깜빡이다가 켜진다
                float lampK = Mathf.Clamp01((k - 0.25f) / 0.6f);
                bool flick = lampK > 0f && lampK < 0.5f && Mathf.Sin(elapsed * 37f) > 0.3f;
                SetLamp(flick ? _lampIntensity * 0.15f : _lampIntensity * lampK);
                yield return null;
            }

            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            SetLamp(_lampIntensity);
        }

        /// <summary>조명을 duration초 동안 target 배율(0 = 꺼짐, 1 = 기본)로 바꾼다. flicker면 중간에 깜빡인다.</summary>
        public IEnumerator FadeLamp(float target, float duration, bool flicker)
        {
            float from = lampFlicker != null ? lampFlicker.BaseIntensity : lamp != null ? lamp.intensity : 0f;
            float to = _lampIntensity * target;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                float value = Mathf.Lerp(from, to, k);
                if (flicker && k < 0.85f && Mathf.Sin(elapsed * 41f + k * 7f) > 0.45f)
                {
                    value *= 0.2f;
                }

                SetLamp(value);
                yield return null;
            }

            SetLamp(to);
        }

        /// <summary>다른 장면(엔딩의 정지 장면)으로 카메라를 옮긴다.</summary>
        public void CutTo(Transform anchor)
        {
            transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }

        /// <summary>자리로 돌아온다.</summary>
        public void ReturnToSeat()
        {
            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            SetLamp(_lampIntensity);
        }

        private void SetLamp(float intensity)
        {
            if (lampFlicker != null)
            {
                lampFlicker.BaseIntensity = intensity;
            }
            else if (lamp != null)
            {
                lamp.intensity = intensity;
            }
        }
    }
}

using System.Collections;
using UnityEngine;

namespace LastGamble.Presentation
{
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

        public float LampIntensity => _lampIntensity;

        public void PrepareWakeUp()
        {
            transform.SetPositionAndRotation(_seatPosition + Vector3.down * wakeDrop + transform.forward * 0.12f, _seatRotation * Quaternion.Euler(wakePitch, 0f, wakeRoll));
            SetLamp(0f);
        }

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

                float lampK = Mathf.Clamp01((k - 0.25f) / 0.6f);
                bool flick = lampK > 0f && lampK < 0.5f && Mathf.Sin(elapsed * 37f) > 0.3f;
                SetLamp(flick ? _lampIntensity * 0.15f : _lampIntensity * lampK);
                yield return null;
            }

            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            SetLamp(_lampIntensity);
        }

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

        public void CutTo(Transform anchor)
        {
            transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }

        public void ReturnToSeat()
        {
            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            SetLamp(_lampIntensity);
        }

        public IEnumerator Shake(float duration, float magnitude)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                float strength = magnitude * (1f - k) * (1f - k);
                float t = elapsed * 31f;
                Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * strength;
                Quaternion tilt = Quaternion.Euler((Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 140f * strength, 0f, (Mathf.PerlinNoise(9.2f, t) - 0.5f) * 220f * strength);
                transform.SetPositionAndRotation(_seatPosition + _seatRotation * offset, _seatRotation * tilt);
                yield return null;
            }

            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
        }

        public IEnumerator FallOnTable(float duration)
        {
            Vector3 from = transform.position;
            Quaternion fromRotation = transform.rotation;
            Vector3 to = _seatPosition + Vector3.down * 0.3f + _seatRotation * new Vector3(0.05f, 0f, 0.2f);
            Quaternion toRotation = _seatRotation * Quaternion.Euler(38f, -8f, 78f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                float e = k * k;
                transform.SetPositionAndRotation(Vector3.Lerp(from, to, e), Quaternion.Slerp(fromRotation, toRotation, e));
                yield return null;
            }

            float bounceTime = 0f;
            while (bounceTime < 0.14f)
            {
                bounceTime += Time.deltaTime;
                float bounce = Mathf.Sin(Mathf.Clamp01(bounceTime / 0.14f) * Mathf.PI) * 0.012f;
                transform.SetPositionAndRotation(to + Vector3.up * bounce, toRotation);
                yield return null;
            }

            transform.SetPositionAndRotation(to, toRotation);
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

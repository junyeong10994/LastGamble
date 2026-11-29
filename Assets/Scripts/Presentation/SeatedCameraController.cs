using UnityEngine;
using UnityEngine.InputSystem;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 1인칭 고정 착석 카메라. 마우스 커서 위치를 따라 고개만 제한적으로 돌린다 (CLAUDE.md 1장).
    /// 커서는 항상 보이므로 UI 버튼을 누르는 것과 충돌하지 않는다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SeatedCameraController : MonoBehaviour
    {
        [SerializeField] private float maxYaw = 22f;
        [SerializeField] private float maxPitchUp = 10f;
        [SerializeField] private float maxPitchDown = 12f;
        [Tooltip("화면 가운데에서 이 비율 안쪽은 움직이지 않는다")]
        [SerializeField, Range(0f, 0.9f)] private float deadZone = 0.2f;
        [SerializeField] private float smoothing = 4f;
        [Tooltip("가만히 있어도 아주 약하게 흔들리는 호흡 연출")]
        [SerializeField] private float breathAmount = 0.25f;

        private Vector3 _baseEuler;
        private float _yaw;
        private float _pitch;
        private bool _initialized;

        /// <summary>false면 정면으로 천천히 돌아온다 (연출 중 사용).</summary>
        public bool LookEnabled { get; set; } = true;

        private void Awake()
        {
            CaptureBase();
        }

        /// <summary>현재 회전을 기준 자세로 다시 잡는다.</summary>
        public void CaptureBase()
        {
            Vector3 euler = transform.localEulerAngles;
            _baseEuler = new Vector3(Mathf.DeltaAngle(0f, euler.x), Mathf.DeltaAngle(0f, euler.y), 0f);
            _yaw = 0f;
            _pitch = 0f;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                CaptureBase();
            }

            float targetYaw = 0f;
            float targetPitch = 0f;
            Mouse mouse = Mouse.current;
            if (LookEnabled && mouse != null && Application.isFocused && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 position = mouse.position.ReadValue();
                float nx = ApplyDeadZone(Mathf.Clamp(position.x / Screen.width * 2f - 1f, -1f, 1f));
                float ny = ApplyDeadZone(Mathf.Clamp(position.y / Screen.height * 2f - 1f, -1f, 1f));
                targetYaw = nx * maxYaw;
                targetPitch = ny >= 0f ? ny * maxPitchUp : ny * maxPitchDown;
            }

            float t = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            _yaw = Mathf.Lerp(_yaw, targetYaw, t);
            _pitch = Mathf.Lerp(_pitch, targetPitch, t);

            float breath = Mathf.Sin(Time.unscaledTime * 0.9f) * breathAmount;
            transform.localRotation = Quaternion.Euler(_baseEuler.x - _pitch + breath, _baseEuler.y + _yaw, 0f);
        }

        private float ApplyDeadZone(float value)
        {
            float magnitude = Mathf.Abs(value);
            if (magnitude <= deadZone)
            {
                return 0f;
            }

            return Mathf.Sign(value) * (magnitude - deadZone) / (1f - deadZone);
        }
    }
}

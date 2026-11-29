using System.Collections;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 맞은편 자리(의자 + 상대 모델). 상대마다 자식 오브젝트를 하나씩 두고 현재 상대만 켠다.
    /// 모델을 교체할 때는 해당 자식만 바꾸면 된다 (CLAUDE.md 6-3).
    /// 승부에서 진 상대는 의자째 어둠 속으로 끌려가 사라지고, 다음 상대가 어둠 속에서 다가와 앉는다 (플레이테스트 피드백).
    /// </summary>
    public sealed class OpponentView : MonoBehaviour
    {
        [SerializeField] private GameObject player2;
        [SerializeField] private GameObject player3;
        [SerializeField] private GameObject player4;
        [SerializeField] private GameObject reaper;
        [SerializeField] private float breathAmount = 0.012f;
        [Tooltip("끌려가는 거리 (m, 의자 뒤쪽 어둠 속으로)")]
        [SerializeField] private float dragDistance = 3.4f;

        private Transform _active;
        private Vector3 _activeBasePosition;
        private Vector3 _seatPosition;
        private Quaternion _seatRotation;
        private bool _seatCaptured;

        public OpponentId? Current { get; private set; }

        /// <summary>끌려가거나 다가오는 중인지.</summary>
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            CaptureSeat();
        }

        private void CaptureSeat()
        {
            if (!_seatCaptured)
            {
                _seatPosition = transform.position;
                _seatRotation = transform.rotation;
                _seatCaptured = true;
            }
        }

        public void Show(OpponentId id)
        {
            CaptureSeat();
            RestoreActive();
            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            Current = id;
            SetActive(player2, id == OpponentId.Player2);
            SetActive(player3, id == OpponentId.Player3);
            SetActive(player4, id == OpponentId.Player4);
            SetActive(reaper, id == OpponentId.Reaper);
            GameObject model = Get(id);
            _active = model != null ? model.transform : null;
            if (_active != null)
            {
                _activeBasePosition = _active.localPosition;
            }
        }

        public void HideAll()
        {
            RestoreActive();
            Current = null;
            SetActive(player2, false);
            SetActive(player3, false);
            SetActive(player4, false);
            SetActive(reaper, false);
        }

        /// <summary>
        /// 진 상대가 의자째 어둠 속으로 끌려간다: 덜컥 뒤로 밀렸다가, 잠깐 멈칫한 뒤 점점 빨라지며 뒤로 넘어가듯 끌려가 사라진다.
        /// </summary>
        public IEnumerator DragAway(float duration)
        {
            CaptureSeat();
            IsMoving = true;
            Vector3 back = -(_seatRotation * Vector3.forward); // 의자 뒤쪽 (주인공 반대편)

            // 1. 덜컥 (무언가가 의자를 잡아챈다)
            yield return Move(0.14f, k => Pose(back, 0.09f * Smooth(k), -6f * Smooth(k), 0f, 0f));
            yield return new WaitForSeconds(0.35f);

            // 2. 점점 빨라지며 어둠 속으로 (뒤로 기울고, 조금 흔들리며 가라앉는다)
            float drag = Mathf.Max(0.3f, duration - 0.5f);
            yield return Move(drag, k =>
            {
                float e = k * k * k;
                float sway = Mathf.Sin(k * 23f) * 4f * (1f - k);
                Pose(back, 0.09f + dragDistance * e, -6f - 16f * Mathf.Sqrt(k), sway, -0.18f * e);
            });

            HideAll();
            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            IsMoving = false;
        }

        /// <summary>다음 상대가 어둠 속에서 의자째 다가와 자리에 앉는다 (Show 다음에 부른다).</summary>
        public IEnumerator EmergeFromDarkness(float duration)
        {
            CaptureSeat();
            IsMoving = true;
            Vector3 back = -(_seatRotation * Vector3.forward);
            yield return Move(duration, k =>
            {
                float e = 1f - Mathf.Pow(1f - k, 3f);
                Pose(back, dragDistance * 0.8f * (1f - e), 0f, Mathf.Sin(k * 9f) * 2f * (1f - k), 0f);
            });

            transform.SetPositionAndRotation(_seatPosition, _seatRotation);
            IsMoving = false;
        }

        private void Pose(Vector3 back, float distance, float tiltBack, float yaw, float drop)
        {
            transform.SetPositionAndRotation(
                _seatPosition + back * distance + Vector3.up * drop,
                _seatRotation * Quaternion.Euler(tiltBack, yaw, 0f));
        }

        private static IEnumerator Move(float duration, System.Action<float> apply)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                apply(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            apply(1f);
        }

        private static float Smooth(float k)
        {
            return k * k * (3f - 2f * k);
        }

        private void RestoreActive()
        {
            if (_active != null)
            {
                _active.localPosition = _activeBasePosition;
                _active = null;
            }
        }

        private GameObject Get(OpponentId id)
        {
            switch (id)
            {
                case OpponentId.Player2:
                    return player2;
                case OpponentId.Player3:
                    return player3;
                case OpponentId.Player4:
                    return player4;
                default:
                    return reaper;
            }
        }

        private void Update()
        {
            if (_active != null)
            {
                _active.localPosition = _activeBasePosition + Vector3.up * (Mathf.Sin(Time.time * 1.3f) * breathAmount);
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null)
            {
                go.SetActive(active);
            }
        }
    }
}

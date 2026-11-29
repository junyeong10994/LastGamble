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
        [SerializeField] private float breathAmount = 0.008f;
        [Tooltip("끌려가는 거리 (m, 의자 뒤쪽 어둠 속으로)")]
        [SerializeField] private float dragDistance = 3.4f;
        [Tooltip("총에 맞아 젖혀지거나 쓰러질 때 몸이 꺾이는 높이 (m, 모델 기준)")]
        [SerializeField] private float hipHeight = 0.55f;

        private Transform _active;
        private Vector3 _activeBasePosition;
        private Quaternion _activeBaseRotation;
        private Vector3 _poseOffset;
        private bool _breathing = true;
        private Transform _head;
        private Vector3 _headBasePosition;
        private Quaternion _headBaseRotation;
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
                _activeBaseRotation = _active.localRotation;
                _head = _active.Find("Head");
                if (_head != null)
                {
                    _headBasePosition = _head.localPosition;
                    _headBaseRotation = _head.localRotation;
                }
            }
        }

        /// <summary>총에 맞았지만 살았다: 뒤로 확 젖혀졌다가 천천히 돌아온다.</summary>
        public IEnumerator Recoil()
        {
            yield return Move(0.08f, k => SetPose(Quaternion.Euler(-16f * k, 0f, 5f * k), new Vector3(0f, 0.01f * k, -0.05f * k)));
            yield return new WaitForSeconds(0.25f);
            yield return Move(0.9f, k =>
            {
                float e = 1f - Smooth(k);
                SetPose(Quaternion.Euler(-16f * e, 0f, 5f * e), new Vector3(0f, 0.01f * e, -0.05f * e));
            });
            SetPose(Quaternion.identity, Vector3.zero);
        }

        /// <summary>
        /// 마지막 촛불이 꺼졌다: 맞는 순간 머뭇거림 없이 의자 등받이 쪽으로 털썩 젖혀지고 고개가 뒤로 꺾인다 (숨도 멎는다).
        /// 앞으로 엎어지면 팔이 테이블을 뚫으므로 (플레이테스트 2차 의견) 뒤로 쓰러지게 했다. 뒤로 젖혀지면 손은 테이블 위로 들린다.
        /// </summary>
        public IEnumerator Slump()
        {
            _breathing = false;
            yield return Move(0.22f, k =>
            {
                float e = 1f - (1f - k) * (1f - k); // 맞는 순간 바로, 빠르게
                SetPose(Quaternion.Euler(-9f * e, 0f, 7f * e), new Vector3(0f, -0.04f * e, -0.04f * e));
                SetHeadDroop(Quaternion.Euler(-34f * e, 6f * e, 20f * e));
            });

            // 힘이 빠지며 조금 더 처진다
            yield return Move(0.35f, k =>
            {
                float e = k * k * (3f - 2f * k);
                SetPose(Quaternion.Euler(-9f - 2f * e, 0f, 7f + 2f * e), new Vector3(0f, -0.04f - 0.01f * e, -0.04f));
                SetHeadDroop(Quaternion.Euler(-34f - 6f * e, 6f, 20f + 6f * e));
            });
        }

        /// <summary>고개를 목 아래쪽을 중심으로 돌린다 (쓰러졌을 때 고개가 꺾임).</summary>
        private void SetHeadDroop(Quaternion droop)
        {
            if (_head == null)
            {
                return;
            }

            Vector3 neck = _headBasePosition + new Vector3(0f, -0.12f, -0.02f);
            _head.localPosition = neck + droop * (_headBasePosition - neck);
            _head.localRotation = droop * _headBaseRotation;
        }

        /// <summary>모델(자식)의 자세를 바꾼다 (의자 = 이 오브젝트는 그대로). 회전은 엉덩이 높이를 중심으로 한다.</summary>
        private void SetPose(Quaternion pose, Vector3 offset)
        {
            Quaternion parentSpace = _activeBaseRotation * pose * Quaternion.Inverse(_activeBaseRotation);
            Vector3 hip = Vector3.up * hipHeight;
            _poseOffset = _activeBaseRotation * offset + hip - parentSpace * hip;
            if (_active != null)
            {
                _active.localRotation = _activeBaseRotation * pose;
                _active.localPosition = _activeBasePosition + _poseOffset;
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
                _active.localRotation = _activeBaseRotation;
                _active = null;
            }

            if (_head != null)
            {
                _head.localPosition = _headBasePosition;
                _head.localRotation = _headBaseRotation;
                _head = null;
            }

            _poseOffset = Vector3.zero;
            _breathing = true;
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
                // 숨쉬기는 위로만 움직인다: 아래로 내려가면 테이블에 얹은 손이 테이블을 뚫는다 (플레이테스트 2차 의견)
                float breath = _breathing ? (0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f)) * breathAmount : 0f;
                _active.localPosition = _activeBasePosition + _poseOffset + Vector3.up * breath;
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

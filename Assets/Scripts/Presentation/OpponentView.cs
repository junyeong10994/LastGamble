using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 맞은편 자리의 상대 모델. 상대마다 자식 오브젝트를 하나씩 두고 현재 상대만 켠다.
    /// 모델을 교체할 때는 해당 자식만 바꾸면 된다 (CLAUDE.md 6-3).
    /// </summary>
    public sealed class OpponentView : MonoBehaviour
    {
        [SerializeField] private GameObject player2;
        [SerializeField] private GameObject player3;
        [SerializeField] private GameObject player4;
        [SerializeField] private GameObject reaper;
        [SerializeField] private float breathAmount = 0.012f;

        private Transform _active;
        private Vector3 _activeBasePosition;

        public OpponentId? Current { get; private set; }

        public void Show(OpponentId id)
        {
            RestoreActive();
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

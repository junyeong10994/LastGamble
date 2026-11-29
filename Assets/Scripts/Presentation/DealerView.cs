using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>테이블 옆에 서 있는 사신(딜러). 사신전에서는 맞은편 자리에 앉으므로 서 있는 모델을 숨긴다.</summary>
    public sealed class DealerView : MonoBehaviour
    {
        [SerializeField] private GameObject model;
        [SerializeField] private float swayAmount = 1.2f;

        private Quaternion _baseRotation;

        private void Awake()
        {
            _baseRotation = transform.localRotation;
        }

        public void SetVisible(bool visible)
        {
            if (model != null)
            {
                model.SetActive(visible);
            }
        }

        private void Update()
        {
            transform.localRotation = _baseRotation * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.4f) * swayAmount, 0f);
        }
    }
}

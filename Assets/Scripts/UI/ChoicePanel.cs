using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 화면을 어둡게 덮고 제목·본문·버튼(최대 3개)을 보여 주는 패널. 로비, 게임오버, 엔딩 안내에 쓴다.
    /// </summary>
    public sealed class ChoicePanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button[] buttons;
        [SerializeField] private Text[] labels;
        [SerializeField] private float fadeTime = 0.35f;
        [SerializeField] private float buttonSpacing = 340f;

        private int? _chosen;

        public bool IsShown => root != null && root.activeSelf;

        private void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                buttons[i].onClick.AddListener(() => _chosen = index);
            }

            Hide();
        }

        /// <summary>
        /// 패널을 띄우고 버튼이 눌릴 때까지 기다린다. autoChooseAfter가 0 이상이면 그 시간 뒤 첫 번째 버튼을 고른다 (자동 진행용).
        /// </summary>
        public IEnumerator Show(string title, string body, string[] options, Action<int> onChosen, float autoChooseAfter = -1f)
        {
            if (options == null || options.Length == 0 || options.Length > buttons.Length)
            {
                throw new ArgumentException("버튼은 1~" + buttons.Length + "개여야 한다.", nameof(options));
            }

            titleText.text = title ?? string.Empty;
            bodyText.text = body ?? string.Empty;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool used = i < options.Length;
                buttons[i].gameObject.SetActive(used);
                if (used)
                {
                    labels[i].text = options[i];
                    var rect = (RectTransform)buttons[i].transform;
                    rect.anchoredPosition = new Vector2((i - (options.Length - 1) * 0.5f) * buttonSpacing, rect.anchoredPosition.y);
                }
            }

            _chosen = null;
            root.SetActive(true);
            yield return Fade(0f, 1f);

            float waited = 0f;
            while (!_chosen.HasValue)
            {
                waited += Time.deltaTime;
                if (autoChooseAfter >= 0f && waited >= autoChooseAfter)
                {
                    _chosen = 0;
                }

                yield return null;
            }

            int chosen = _chosen.Value;
            yield return Fade(1f, 0f);
            root.SetActive(false);
            onChosen?.Invoke(chosen);
        }

        public void Hide()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private IEnumerator Fade(float from, float to)
        {
            float elapsed = 0f;
            group.interactable = false;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(from, to, elapsed / fadeTime);
                yield return null;
            }

            group.alpha = to;
            group.interactable = to > 0.5f;
        }
    }
}

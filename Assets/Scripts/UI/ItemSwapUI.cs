using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 아이템 칸(3개)이 꽉 찼을 때 새로 받은 아이템을 어떻게 할지 고르는 버튼 (플레이테스트 후 추가).
    /// "라이터 버리고 받기" / "박카스 버리고 받기" / "안 받기". 테이블을 가리지 않도록 화면 아래에 뜬다.
    /// </summary>
    public sealed class ItemSwapUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Text promptText;
        [SerializeField] private Button[] buttons;
        [SerializeField] private Text[] labels;
        [SerializeField] private float buttonSpacing = 290f;

        private readonly List<ItemType?> _choiceForButton = new List<ItemType?>();
        private int? _chosen;

        public bool IsShown => panel != null && panel.activeSelf;

        private void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                buttons[i].onClick.AddListener(() => _chosen = index);
            }

            panel.SetActive(false);
        }

        /// <summary>버릴 아이템(바꾸기) 또는 null(안 받기)을 고를 때까지 기다린다.</summary>
        public IEnumerator WaitForChoice(ItemType incoming, IReadOnlyList<ItemType> options, int slots, Action<ItemType?> onChosen)
        {
            _choiceForButton.Clear();
            foreach (ItemType option in options)
            {
                if (_choiceForButton.Count < buttons.Length - 1)
                {
                    _choiceForButton.Add(option);
                }
            }

            _choiceForButton.Add(null);
            promptText.text = "새 아이템 「" + incoming.ToKoreanName() + "」 · 아이템 칸(" + slots + "개)이 꽉 찼다. 무엇을 버릴까?";
            for (int i = 0; i < buttons.Length; i++)
            {
                bool used = i < _choiceForButton.Count;
                buttons[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                ItemType? choice = _choiceForButton[i];
                labels[i].text = choice.HasValue ? choice.Value.ToKoreanName() + " 버리고 받기" : "안 받기";
                var rect = (RectTransform)buttons[i].transform;
                rect.anchoredPosition = new Vector2((i - (_choiceForButton.Count - 1) * 0.5f) * buttonSpacing, rect.anchoredPosition.y);
            }

            _chosen = null;
            panel.SetActive(true);
            while (!_chosen.HasValue)
            {
                yield return null;
            }

            panel.SetActive(false);
            onChosen(_choiceForButton[_chosen.Value]);
        }
    }
}

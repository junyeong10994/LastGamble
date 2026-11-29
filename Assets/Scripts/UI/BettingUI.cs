using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 베팅 버튼: 체크/콜, 레이즈, 포기. 가능한 행동만 활성화한다 (CLAUDE.md 6-4).
    /// </summary>
    public sealed class BettingUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button checkCallButton;
        [SerializeField] private Button raiseButton;
        [SerializeField] private Button foldButton;
        [SerializeField] private Text checkCallLabel;
        [SerializeField] private Text raiseLabel;
        [SerializeField] private Text foldLabel;
        [SerializeField] private Text promptText;

        private BetAction? _chosen;
        private bool _listening;

        /// <summary>버튼을 눌렀을 때 (화면에 떠 있을 때만).</summary>
        public event Action<BetAction> ActionChosen;

        public bool IsShown => panel != null && panel.activeSelf;

        private void Awake()
        {
            checkCallButton.onClick.AddListener(() => Choose(BetAction.CheckCall));
            raiseButton.onClick.AddListener(() => Choose(BetAction.Raise));
            foldButton.onClick.AddListener(() => Choose(BetAction.Fold));
            Hide();
        }

        public void Show(IReadOnlyList<BetAction> legal, bool facingRaise, string prompt)
        {
            panel.SetActive(true);
            checkCallLabel.text = facingRaise ? "콜 (+1)" : "체크";
            raiseLabel.text = "레이즈 (+1)";
            foldLabel.text = "포기";
            SetButton(checkCallButton, checkCallLabel, Contains(legal, BetAction.CheckCall));
            SetButton(raiseButton, raiseLabel, Contains(legal, BetAction.Raise));
            SetButton(foldButton, foldLabel, Contains(legal, BetAction.Fold));
            if (promptText != null)
            {
                promptText.text = prompt ?? string.Empty;
            }
        }

        public void Hide()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }

            _listening = false;
        }

        /// <summary>버튼이 눌릴 때까지 기다린다.</summary>
        public IEnumerator WaitForChoice(IReadOnlyList<BetAction> legal, bool facingRaise, string prompt, Action<BetAction> onChosen)
        {
            _chosen = null;
            _listening = true;
            Show(legal, facingRaise, prompt);
            while (!_chosen.HasValue)
            {
                yield return null;
            }

            Hide();
            onChosen(_chosen.Value);
        }

        private void Choose(BetAction action)
        {
            if (!IsShown)
            {
                return;
            }

            if (_listening)
            {
                _chosen = action;
            }

            ActionChosen?.Invoke(action);
        }

        private static void SetButton(Button button, Text label, bool enabled)
        {
            button.interactable = enabled;
            if (label != null)
            {
                Color color = label.color;
                color.a = enabled ? 1f : 0.3f;
                label.color = color;
            }
        }

        private static bool Contains(IReadOnlyList<BetAction> list, BetAction action)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == action)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

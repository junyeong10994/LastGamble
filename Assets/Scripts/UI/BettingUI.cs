using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Core;
using LastGamble.Game;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 베팅 버튼(체크/콜, 레이즈, 포기)과 아이템 버튼(최대 2개). 가능한 것만 활성화한다 (CLAUDE.md 6-4, 4-8).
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
        [SerializeField] private Button[] itemButtons;
        [SerializeField] private Text[] itemLabels;

        private readonly ItemType[] _itemForButton = new ItemType[2];
        private TurnChoice? _chosen;
        private bool _listening;

        /// <summary>버튼을 눌렀을 때 (화면에 떠 있을 때만).</summary>
        public event Action<TurnChoice> Chosen;

        public bool IsShown => panel != null && panel.activeSelf;

        private void Awake()
        {
            checkCallButton.onClick.AddListener(() => Choose(TurnChoice.Bet(BetAction.CheckCall)));
            raiseButton.onClick.AddListener(() => Choose(TurnChoice.Bet(BetAction.Raise)));
            foldButton.onClick.AddListener(() => Choose(TurnChoice.Bet(BetAction.Fold)));
            for (int i = 0; i < itemButtons.Length; i++)
            {
                int index = i;
                itemButtons[i].onClick.AddListener(() => Choose(TurnChoice.Use(_itemForButton[index])));
            }

            Hide();
        }

        public void Show(IReadOnlyList<BetAction> legal, bool facingRaise, string prompt, IReadOnlyList<ItemType> heldItems = null, IReadOnlyList<ItemType> usableItems = null)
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

            for (int i = 0; i < itemButtons.Length; i++)
            {
                bool has = heldItems != null && i < heldItems.Count;
                itemButtons[i].gameObject.SetActive(has);
                if (!has)
                {
                    continue;
                }

                ItemType item = heldItems[i];
                _itemForButton[i] = item;
                itemLabels[i].text = item.ToKoreanName() + "\n<size=17>" + item.Describe() + "</size>";
                SetButton(itemButtons[i], itemLabels[i], usableItems != null && ContainsItem(usableItems, item));
            }
        }

        public void Hide()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }

            if (itemButtons != null)
            {
                foreach (Button button in itemButtons)
                {
                    if (button != null)
                    {
                        button.gameObject.SetActive(false);
                    }
                }
            }

            _listening = false;
        }

        /// <summary>버튼이 눌릴 때까지 기다린다.</summary>
        public IEnumerator WaitForChoice(
            IReadOnlyList<BetAction> legal,
            bool facingRaise,
            string prompt,
            IReadOnlyList<ItemType> heldItems,
            IReadOnlyList<ItemType> usableItems,
            Action<TurnChoice> onChosen)
        {
            _chosen = null;
            _listening = true;
            Show(legal, facingRaise, prompt, heldItems, usableItems);
            while (!_chosen.HasValue)
            {
                yield return null;
            }

            Hide();
            onChosen(_chosen.Value);
        }

        private void Choose(TurnChoice choice)
        {
            if (!IsShown)
            {
                return;
            }

            if (_listening)
            {
                _chosen = choice;
            }

            Chosen?.Invoke(choice);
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

        private static bool ContainsItem(IReadOnlyList<ItemType> list, ItemType item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

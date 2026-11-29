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
    /// 베팅 버튼(체크/콜, 레이즈, 포기)과 아이템 버튼(종류별 1개, 개수 표시). 가능한 것만 활성화한다 (CLAUDE.md 6-4, 4-8).
    /// </summary>
    public sealed class BettingUI : MonoBehaviour
    {
        private static readonly ItemType[] ItemOrder = { ItemType.Lighter, ItemType.Cigarette, ItemType.Bacchus };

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

        private ItemType[] _itemForButton;
        private TurnChoice? _chosen;
        private bool _listening;

        /// <summary>버튼을 눌렀을 때 (화면에 떠 있을 때만).</summary>
        public event Action<TurnChoice> Chosen;

        public bool IsShown => panel != null && panel.activeSelf;

        private void Awake()
        {
            _itemForButton = new ItemType[itemButtons.Length];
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

        public void Show(IReadOnlyList<BetAction> legal, bool facingRaise, string prompt, IReadOnlyList<ItemType> heldItems = null, IReadOnlyList<ItemType> usableItems = null, bool itemUsedThisHand = false)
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

            // 아이템은 계속 모을 수 있으므로 종류별로 한 버튼에 개수를 붙여 보여 준다
            var kinds = new List<ItemType>(ItemOrder.Length);
            var counts = new List<int>(ItemOrder.Length);
            foreach (ItemType kind in ItemOrder)
            {
                int count = CountItem(heldItems, kind);
                if (count > 0)
                {
                    kinds.Add(kind);
                    counts.Add(count);
                }
            }

            if (_itemForButton == null || _itemForButton.Length != itemButtons.Length)
            {
                _itemForButton = new ItemType[itemButtons.Length]; // 에디터 미리보기에서는 Awake가 불리지 않는다
            }

            for (int i = 0; i < itemButtons.Length; i++)
            {
                bool has = i < kinds.Count;
                itemButtons[i].gameObject.SetActive(has);
                if (!has)
                {
                    continue;
                }

                ItemType item = kinds[i];
                _itemForButton[i] = item;
                string count = counts[i] > 1 ? " ×" + counts[i] : string.Empty;
                bool usable = usableItems != null && ContainsItem(usableItems, item);
                string description = item.Describe();
                if (!usable && item == ItemType.Lighter && !itemUsedThisHand)
                {
                    description = "촛불이 가득 차 있어 쓸 수 없다"; // 목숨이 처음 개수만큼 있을 때
                }

                itemLabels[i].text = item.ToKoreanName() + count + "\n<size=17>" + description + "</size>";
                SetButton(itemButtons[i], itemLabels[i], usable);
            }
        }

        private static int CountItem(IReadOnlyList<ItemType> list, ItemType item)
        {
            int count = 0;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == item)
                    {
                        count++;
                    }
                }
            }

            return count;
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
            Action<TurnChoice> onChosen,
            bool itemUsedThisHand = false)
        {
            _chosen = null;
            _listening = true;
            Show(legal, facingRaise, prompt, heldItems, usableItems, itemUsedThisHand);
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

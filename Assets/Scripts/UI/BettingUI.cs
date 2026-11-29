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
    /// 총알 룰렛: 콜·레이즈에 거는 총알 수와 남은 레이즈 횟수를 보여 준다. 각성제는 이겨서 쏠 때 쓰므로 여기서는 안내만 한다.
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

        public void Show(BetDecisionContext context, string prompt)
        {
            panel.SetActive(true);
            checkCallLabel.text = context.FacingRaise ? "콜 (총알 " + context.ToCall + "발)" : "체크";
            raiseLabel.text = context.RaisesLeft > 0
                ? (context.FacingRaise ? "다시 레이즈" : "레이즈") + " (총알 " + context.RaiseCost + "발)\n<size=17>이번 베팅 " + context.RaisesLeft + "번 남음</size>"
                : "레이즈\n<size=17>이번 베팅은 더 못 올린다</size>";
            foldLabel.text = context.IsLegal(BetAction.Fold)
                ? "포기\n<size=17>다음 판 총알 " + context.BulletsAfterFold + "발</size>"
                : "포기 못 함\n<size=17>세 판 연속 포기는 안 된다</size>";
            SetButton(checkCallButton, checkCallLabel, context.IsLegal(BetAction.CheckCall));
            SetButton(raiseButton, raiseLabel, context.IsLegal(BetAction.Raise));
            SetButton(foldButton, foldLabel, context.IsLegal(BetAction.Fold));
            if (promptText != null)
            {
                promptText.text = prompt ?? string.Empty;
            }

            // 종류별로 한 버튼에 개수를 붙여 보여 준다
            var kinds = new List<ItemType>(ItemTypeExtensions.All.Length);
            var counts = new List<int>(ItemTypeExtensions.All.Length);
            foreach (ItemType kind in ItemTypeExtensions.All)
            {
                int count = CountItem(context.HeldItems, kind);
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
                bool usable = ContainsItem(context.UsableItems, item);
                string description = item.Describe();
                if (!usable)
                {
                    if (context.HasUsed(item))
                    {
                        description = "이번 판에 이미 썼다 (같은 종류는 한 판에 1번)";
                    }
                    else if (item == ItemType.Lighter)
                    {
                        description = "촛불이 모두 켜져 있어 쓸 수 없다";
                    }
                    else if (item == ItemType.Stimulant)
                    {
                        description = "이겨서 쏠 때 쓴다 (방아쇠 +1)";
                    }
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
        public IEnumerator WaitForChoice(BetDecisionContext context, string prompt, Action<TurnChoice> onChosen)
        {
            _chosen = null;
            _listening = true;
            Show(context, prompt);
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

        private static bool ContainsItem(IReadOnlyList<ItemType> list, ItemType item)
        {
            if (list == null)
            {
                return false;
            }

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

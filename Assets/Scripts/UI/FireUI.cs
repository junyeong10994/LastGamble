using System;
using System.Collections;
using LastGamble.Core;
using LastGamble.Game;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 쇼다운에서 이겼을 때 장전 수를 고르는 버튼 (CLAUDE.md 4-9, 6-4): 1발 ~ 6발 (가진 총알까지만), 버튼마다 맞을 확률.
    /// 각성제를 가지고 있으면 켜고 끌 수 있다 (켜면 방아쇠 +1, 확률이 바뀐다). 장전 수 버튼을 누르면 곧바로 쏜다.
    /// </summary>
    public sealed class FireUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Text promptText;
        [Tooltip("1발 ~ 6발 버튼 (6개)")]
        [SerializeField] private Button[] loadButtons;
        [SerializeField] private Text[] loadLabels;
        [SerializeField] private Button stimulantButton;
        [SerializeField] private Text stimulantLabel;

        private int? _chosenLoad;
        private bool _stimulant;
        private bool _canStimulant;
        private int _maxLoad;
        private int _bullets;
        private int _targetCandles;

        public bool IsShown => panel != null && panel.activeSelf;

        private void Awake()
        {
            for (int i = 0; i < loadButtons.Length; i++)
            {
                int load = i + 1;
                loadButtons[i].onClick.AddListener(() => Choose(load));
            }

            if (stimulantButton != null)
            {
                stimulantButton.onClick.AddListener(ToggleStimulant);
            }

            panel.SetActive(false);
        }

        /// <summary>장전 수 버튼을 누를 때까지 기다린다.</summary>
        public IEnumerator WaitForChoice(int maxLoad, int bullets, bool canUseStimulant, int targetCandles, Action<ShotChoice> onChosen)
        {
            Show(maxLoad, bullets, canUseStimulant, targetCandles);
            _chosenLoad = null;
            while (!_chosenLoad.HasValue)
            {
                yield return null;
            }

            panel.SetActive(false);
            onChosen(new ShotChoice(_chosenLoad.Value, _stimulant && _canStimulant));
        }

        /// <summary>버튼을 보여 준다 (테스트·미리보기용으로 따로 부를 수 있다).</summary>
        public void Show(int maxLoad, int bullets, bool canUseStimulant, int targetCandles)
        {
            _maxLoad = Mathf.Clamp(maxLoad, 1, Revolver.Chambers);
            _bullets = bullets;
            _canStimulant = canUseStimulant;
            _stimulant = false;
            _targetCandles = targetCandles;
            panel.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }

        /// <summary>장전 수를 고른다 (버튼·테스트).</summary>
        public void Choose(int load)
        {
            if (IsShown && load >= 1 && load <= _maxLoad)
            {
                _chosenLoad = load;
            }
        }

        private void ToggleStimulant()
        {
            if (_canStimulant)
            {
                _stimulant = !_stimulant;
                Refresh();
            }
        }

        private void Refresh()
        {
            int pulls = _stimulant && _canStimulant ? 2 : 1;
            if (promptText != null)
            {
                promptText.text = "이겼다 · 몇 발 넣을까? (가진 총알 " + _bullets + "발 · 상대 촛불 " + _targetCandles + "개 · 넣은 총알은 쏜 뒤 사라진다)";
            }

            for (int i = 0; i < loadButtons.Length; i++)
            {
                int load = i + 1;
                bool enabled = load <= _maxLoad;
                loadButtons[i].interactable = enabled;
                string chance = (Revolver.HitChance(load, pulls) * 100).ToString("0") + "%";
                string label = load + "발\n<size=18>" + (pulls > 1 ? "한 발 이상 " : "맞을 확률 ") + chance + "</size>";
                if (pulls > 1 && Revolver.AllHitChance(load, pulls) > 0)
                {
                    label += "\n<size=15>두 발 다 " + (Revolver.AllHitChance(load, pulls) * 100).ToString("0") + "%</size>";
                }

                loadLabels[i].text = label;
                SetAlpha(loadLabels[i], enabled ? 1f : 0.3f);
            }

            if (stimulantButton != null)
            {
                stimulantButton.gameObject.SetActive(_canStimulant);
                if (stimulantLabel != null)
                {
                    stimulantLabel.text = _stimulant
                        ? "각성제 사용: 켜짐\n<size=17>방아쇠를 두 번 당긴다 (누르면 끔)</size>"
                        : "각성제 사용: 꺼짐\n<size=17>누르면 방아쇠 +1</size>";
                }
            }
        }

        private static void SetAlpha(Text label, float alpha)
        {
            if (label != null)
            {
                Color color = label.color;
                color.a = alpha;
                label.color = color;
            }
        }
    }
}

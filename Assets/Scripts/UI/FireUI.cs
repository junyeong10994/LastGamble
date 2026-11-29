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
    /// 상대가 포기했을 때는 "1발 쏘기 / 안 쏜다" 두 버튼만 보인다 (각성제 없음).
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
        [Tooltip("상대가 포기했을 때만 보이는 '쏘지 않기' 버튼")]
        [SerializeField] private Button declineButton;
        [SerializeField] private Text declineLabel;

        private int? _chosenLoad;
        private bool _stimulant;
        private bool _canStimulant;
        private bool _foldShot;
        private int _maxLoad;
        private int _bullets;
        private int _targetCandles;
        private Vector2[] _buttonPositions;
        private Vector2 _declinePosition;

        public bool IsShown => panel != null && panel.activeSelf;

        /// <summary>상대가 포기해서 쏠지 고르는 중인지 (테스트용).</summary>
        public bool IsFoldShot => _foldShot;

        private void Awake()
        {
            CachePositions();
            for (int i = 0; i < loadButtons.Length; i++)
            {
                int load = i + 1;
                loadButtons[i].onClick.AddListener(() => Choose(load));
            }

            if (stimulantButton != null)
            {
                stimulantButton.onClick.AddListener(ToggleStimulant);
            }

            if (declineButton != null)
            {
                declineButton.onClick.AddListener(Decline);
            }

            panel.SetActive(false);
        }

        private void CachePositions()
        {
            if (_buttonPositions != null)
            {
                return;
            }

            _buttonPositions = new Vector2[loadButtons.Length];
            for (int i = 0; i < loadButtons.Length; i++)
            {
                _buttonPositions[i] = ((RectTransform)loadButtons[i].transform).anchoredPosition;
            }

            if (declineButton != null)
            {
                _declinePosition = ((RectTransform)declineButton.transform).anchoredPosition;
            }
        }

        /// <summary>
        /// 상대가 포기했을 때: "N발 넣고 쏘기"(최대 maxLoad발, 보통 1발) 또는 "쏘지 않기"를 고를 때까지 기다린다. 쏘지 않으면 Load 0.
        /// </summary>
        public IEnumerator WaitForFoldShot(int maxLoad, int bullets, int targetCandles, Action<ShotChoice> onChosen)
        {
            ShowFoldShot(maxLoad, bullets, targetCandles);
            _chosenLoad = null;
            while (!_chosenLoad.HasValue)
            {
                yield return null;
            }

            panel.SetActive(false);
            onChosen(_chosenLoad.Value > 0 ? new ShotChoice(_chosenLoad.Value, false) : ShotChoice.Decline);
        }

        /// <summary>포기한 상대를 쏠지 고르는 버튼을 보여 준다 (테스트·미리보기용으로 따로 부를 수 있다).</summary>
        public void ShowFoldShot(int maxLoad, int bullets, int targetCandles)
        {
            CachePositions();
            _foldShot = true;
            _maxLoad = Mathf.Clamp(maxLoad, 1, Revolver.Chambers);
            _bullets = bullets;
            _canStimulant = false;
            _stimulant = false;
            _targetCandles = targetCandles;
            panel.SetActive(true);
            Refresh();
        }

        /// <summary>쏘지 않기 (버튼·테스트).</summary>
        public void Decline()
        {
            if (IsShown && _foldShot)
            {
                _chosenLoad = 0;
            }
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
            CachePositions();
            _foldShot = false;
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
                promptText.text = _foldShot
                    ? "상대가 포기했다 · 쏠까? (" + _maxLoad + "발까지 · 가진 총알 " + _bullets + "발 · 상대 촛불 " + _targetCandles + "개)"
                    : "이겼다 · 몇 발 넣을까? (가진 총알 " + _bullets + "발 · 상대 촛불 " + _targetCandles + "개 · 넣은 총알은 쏜 뒤 사라진다)";
            }

            // 포기한 상대: 넣을 수 있는 버튼만 가운데로 모으고 "쏘지 않기"를 옆에 둔다
            int shown = _foldShot ? _maxLoad : loadButtons.Length;
            for (int i = 0; i < loadButtons.Length; i++)
            {
                int load = i + 1;
                bool visible = load <= shown;
                loadButtons[i].gameObject.SetActive(visible);
                var rect = (RectTransform)loadButtons[i].transform;
                rect.anchoredPosition = _foldShot
                    ? new Vector2((i - shown * 0.5f) * 170f - 15f, _buttonPositions[i].y)
                    : _buttonPositions[i];
                if (!visible)
                {
                    continue;
                }

                bool enabled = load <= _maxLoad;
                loadButtons[i].interactable = enabled;
                string chance = (Revolver.HitChance(load, pulls) * 100).ToString("0") + "%";
                string label = _foldShot
                    ? load + "발 쏘기\n<size=18>맞을 확률 " + chance + "</size>"
                    : load + "발\n<size=18>" + (pulls > 1 ? "한 발 이상 " : "맞을 확률 ") + chance + "</size>";
                if (pulls > 1 && Revolver.AllHitChance(load, pulls) > 0)
                {
                    label += "\n<size=15>두 발 다 " + (Revolver.AllHitChance(load, pulls) * 100).ToString("0") + "%</size>";
                }

                loadLabels[i].text = label;
                SetAlpha(loadLabels[i], enabled ? 1f : 0.3f);
            }

            if (declineButton != null)
            {
                declineButton.gameObject.SetActive(_foldShot);
                ((RectTransform)declineButton.transform).anchoredPosition = _foldShot
                    ? new Vector2(shown * 0.5f * 170f + 15f, _declinePosition.y)
                    : _declinePosition;
                if (declineLabel != null)
                {
                    declineLabel.text = "안 쏜다\n<size=18>총알을 아낀다</size>";
                }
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

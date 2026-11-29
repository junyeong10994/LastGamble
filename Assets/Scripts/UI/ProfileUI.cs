using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Data;
using LastGamble.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 캐릭터 소개 화면 (타이틀 메뉴). 왼쪽에 인물 목록, 가운데에 인물 사진, 오른쪽에 사연.
    /// 이긴 상대만 사연이 열리고 (주인공은 엔딩을 본 뒤), 열리지 않은 인물은 "???"와 검은 실루엣으로 보인다.
    /// </summary>
    public sealed class ProfileUI : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Button[] entryButtons;
        [SerializeField] private Text[] entryLabels;
        [SerializeField] private Text nameText;
        [SerializeField] private Text storyText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("인물 사진 (없으면 글만 보여 준다)")]
        [SerializeField] private PortraitStudio portrait;

        private readonly List<CharacterProfile> _shown = new List<CharacterProfile>();
        private Func<CharacterProfile, bool> _isUnlocked;
        private bool _closed;

        public bool IsShown => root != null && root.activeSelf;

        /// <summary>지금 고른 인물 (테스트·캡처용).</summary>
        public CharacterId? Selected { get; private set; }

        private void Awake()
        {
            for (int i = 0; i < entryButtons.Length; i++)
            {
                int index = i;
                entryButtons[i].onClick.AddListener(() => Select(index));
            }

            closeButton.onClick.AddListener(() => _closed = true);
            root.SetActive(false);
        }

        /// <summary>소개 화면을 띄우고 닫힐 때까지 기다린다. autoCloseAfter가 0 이상이면 그 시간 뒤 닫는다 (자동 진행용).</summary>
        public IEnumerator Show(IReadOnlyList<CharacterProfile> profiles, Func<CharacterProfile, bool> isUnlocked, CharacterId? initial, string close, float autoCloseAfter = -1f)
        {
            _isUnlocked = isUnlocked;
            _shown.Clear();
            if (profiles != null)
            {
                foreach (CharacterProfile profile in profiles)
                {
                    if (profile != null)
                    {
                        _shown.Add(profile);
                    }
                }
            }

            int selected = -1;
            int firstUnlocked = -1;
            for (int i = 0; i < entryButtons.Length; i++)
            {
                bool has = i < _shown.Count;
                entryButtons[i].gameObject.SetActive(has);
                if (!has)
                {
                    continue;
                }

                bool unlocked = isUnlocked(_shown[i]);
                entryLabels[i].text = unlocked ? _shown[i].DisplayName : "???";
                entryButtons[i].interactable = true; // 잠긴 인물도 실루엣과 해금 조건은 볼 수 있다
                if (unlocked && firstUnlocked < 0)
                {
                    firstUnlocked = i;
                }

                if (initial.HasValue && _shown[i].Id == initial.Value)
                {
                    selected = i;
                }
            }

            if (selected < 0)
            {
                selected = firstUnlocked >= 0 ? firstUnlocked : 0; // 처음에는 열린 인물부터 보여 준다
            }

            closeLabel.text = close;
            root.SetActive(true);
            Select(selected);

            _closed = false;
            float waited = 0f;
            while (!_closed)
            {
                waited += Time.unscaledDeltaTime;
                if (autoCloseAfter >= 0f && waited >= autoCloseAfter)
                {
                    _closed = true;
                }

                yield return null;
            }

            if (portrait != null)
            {
                portrait.Hide();
            }

            root.SetActive(false);
        }

        /// <summary>목록에서 index번째 인물을 고른다.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= _shown.Count)
            {
                nameText.text = "캐릭터 소개";
                storyText.text = string.Empty;
                return;
            }

            CharacterProfile profile = _shown[index];
            bool unlocked = _isUnlocked(profile);
            Selected = profile.Id;
            if (portrait != null)
            {
                portrait.Show(profile.Id, unlocked);
            }

            if (unlocked)
            {
                nameText.text = profile.Title;
                storyText.text = profile.Story;
            }
            else
            {
                nameText.text = "???";
                storyText.text = profile.Unlock == ProfileUnlock.AfterEnding
                    ? "아직 기억나지 않는다.\n\n엔딩을 보면 열린다."
                    : "아직 알 수 없는 사람이다.\n\n이 상대를 이기면 사연이 열린다.";
            }

            for (int i = 0; i < entryLabels.Length && i < _shown.Count; i++)
            {
                entryLabels[i].fontStyle = i == index ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }
}

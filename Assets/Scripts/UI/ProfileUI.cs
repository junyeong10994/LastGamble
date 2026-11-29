using System;
using System.Collections;
using System.Collections.Generic;
using LastGamble.Data;
using UnityEngine;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 캐릭터 소개 화면 (CLAUDE.md 2장 로비). 왼쪽에 인물 목록, 오른쪽에 사연. 열리지 않은 인물은 "???".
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

        private readonly List<CharacterProfile> _shown = new List<CharacterProfile>();
        private Func<CharacterProfile, bool> _isUnlocked;
        private bool _closed;

        public bool IsShown => root != null && root.activeSelf;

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
                entryButtons[i].interactable = unlocked;
                if (unlocked && (selected < 0 || (initial.HasValue && _shown[i].Id == initial.Value)))
                {
                    selected = i;
                }
            }

            closeLabel.text = close;
            root.SetActive(true);
            Select(selected);

            _closed = false;
            float waited = 0f;
            while (!_closed)
            {
                waited += Time.deltaTime;
                if (autoCloseAfter >= 0f && waited >= autoCloseAfter)
                {
                    _closed = true;
                }

                yield return null;
            }

            root.SetActive(false);
        }

        private void Select(int index)
        {
            if (index < 0 || index >= _shown.Count || !_isUnlocked(_shown[index]))
            {
                nameText.text = "캐릭터 소개";
                storyText.text = "이긴 상대의 사연만 볼 수 있다.";
                return;
            }

            CharacterProfile profile = _shown[index];
            nameText.text = profile.Title;
            storyText.text = profile.Story;
        }
    }
}

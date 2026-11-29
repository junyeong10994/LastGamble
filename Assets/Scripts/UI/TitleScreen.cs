using System.Collections;
using LastGamble.Data;
using LastGamble.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>
    /// 타이틀 화면: 시작 / 게임 설명 / 캐릭터 소개 / 설정 / 종료 (플레이테스트 피드백으로 메뉴 추가).
    /// 캐릭터 소개는 지금까지 이긴 상대(SaveData)만 사연이 열린다.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string GameSceneName = "Game";

        [SerializeField] private Button startButton;
        [SerializeField] private Button guideButton;
        [SerializeField] private Button profilesButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
        [Tooltip("메뉴 버튼 묶음 (창을 열면 숨긴다)")]
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private GuidePanel guidePanel;
        [SerializeField] private SettingsPanel settingsPanel;
        [SerializeField] private ProfileUI profileUI;
        [SerializeField] private CharacterProfile[] profiles;

        private bool _loading;
        private bool _profilesOpen;

        private void Awake()
        {
            Time.timeScale = 1f;
            startButton.onClick.AddListener(StartGame);
            quitButton.onClick.AddListener(QuitGame);
            if (guideButton != null)
            {
                guideButton.onClick.AddListener(OpenGuide);
            }

            if (settingsButton != null)
            {
                settingsButton.onClick.AddListener(OpenSettings);
            }

            if (profilesButton != null)
            {
                profilesButton.onClick.AddListener(OpenProfiles);
            }

            if (guidePanel != null)
            {
                guidePanel.Closed += ShowMenu;
            }

            if (settingsPanel != null)
            {
                settingsPanel.Closed += ShowMenu;
            }
        }

        private IEnumerator Start()
        {
            fader.SetAlpha(1f);
            yield return fader.FadeTo(0f, 1.4f);
            if (LaunchOptions.AutoPlay)
            {
                StartGame();
            }
        }

        public void StartGame()
        {
            if (!_loading)
            {
                _loading = true;
                StartCoroutine(LoadGame());
            }
        }

        public void OpenGuide()
        {
            HideMenu();
            guidePanel.Open();
        }

        public void OpenSettings()
        {
            HideMenu();
            settingsPanel.Open();
        }

        public void OpenProfiles()
        {
            if (!_profilesOpen)
            {
                StartCoroutine(ShowProfiles());
            }
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator ShowProfiles()
        {
            _profilesOpen = true;
            HideMenu();
            bool endingSeen = SaveData.EndingSeen;
            var defeated = SaveData.GetDefeated();
            yield return profileUI.Show(profiles, profile => profile.IsUnlocked(defeated, endingSeen), null, "돌아가기");
            _profilesOpen = false;
            ShowMenu();
        }

        private void HideMenu()
        {
            if (menuRoot != null)
            {
                menuRoot.SetActive(false);
            }
        }

        private void ShowMenu()
        {
            if (menuRoot != null)
            {
                menuRoot.SetActive(true);
            }
        }

        private IEnumerator LoadGame()
        {
            yield return fader.FadeTo(1f, 1f);
            SceneManager.LoadScene(GameSceneName);
        }
    }
}

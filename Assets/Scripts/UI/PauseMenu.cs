using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>ESC로 여는 일시정지 메뉴: 계속 / 설정(소리) / 타이틀로 / 종료. 열려 있는 동안 게임 시간을 멈춘다.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public const string TitleSceneName = "Title";

        [SerializeField] private GameObject root;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button titleButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private SettingsPanel settingsPanel;

        private float _previousTimeScale = 1f;

        public bool IsOpen => root != null && root.activeSelf;

        private void Awake()
        {
            resumeButton.onClick.AddListener(Close);
            titleButton.onClick.AddListener(GoToTitle);
            quitButton.onClick.AddListener(TitleScreen.QuitGame);
            if (settingsButton != null && settingsPanel != null)
            {
                settingsButton.onClick.AddListener(() =>
                {
                    root.SetActive(false);
                    settingsPanel.Open();
                });
                settingsPanel.Closed += () =>
                {
                    if (Time.timeScale == 0f)
                    {
                        root.SetActive(true);
                    }
                };
            }

            root.SetActive(false);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Close();
            }
            else if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            _previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            root.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            Time.timeScale = _previousTimeScale;
            root.SetActive(false);
        }

        public static void GoToTitle()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(TitleSceneName);
        }
    }
}

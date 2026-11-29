using System.Collections;
using LastGamble.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastGamble.UI
{
    /// <summary>타이틀 화면: 시작 / 종료.</summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string GameSceneName = "Game";

        [SerializeField] private Button startButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private ScreenFader fader;

        private bool _loading;

        private void Awake()
        {
            Time.timeScale = 1f;
            startButton.onClick.AddListener(StartGame);
            quitButton.onClick.AddListener(QuitGame);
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

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator LoadGame()
        {
            yield return fader.FadeTo(1f, 1f);
            SceneManager.LoadScene(GameSceneName);
        }
    }
}

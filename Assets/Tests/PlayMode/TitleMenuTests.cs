using System.Collections;
using System.IO;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Tools;
using LastGamble.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastGamble.Tests
{
    /// <summary>
    /// 타이틀 메뉴 (플레이테스트 피드백으로 추가): 게임 설명 / 캐릭터 소개 / 설정.
    /// 명령줄에 -captureDir 경로를 주면 각 화면을 PNG로 저장한다.
    /// </summary>
    public class TitleMenuTests
    {
        private float _master;
        private float _music;
        private float _sfx;

        [SetUp]
        public void SetUp()
        {
            AudioListener.volume = 0f; // 테스트 중에는 소리를 내지 않는다
            _master = SoundSettings.Master;
            _music = SoundSettings.Music;
            _sfx = SoundSettings.Sfx;
            SaveData.Enabled = false; // 실제 해금 기록을 건드리지 않는다
            SaveData.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            AudioListener.volume = 1f;
            SoundSettings.Master = _master;
            SoundSettings.Music = _music;
            SoundSettings.Sfx = _sfx;
            SaveData.ResetAll();
            SaveData.Enabled = true;
        }

        [UnityTest]
        public IEnumerator TitleMenu_GuideProfilesSettings_Work()
        {
            string captureDir = CaptureUtil.GetCommandLineArg("-captureDir");
            SceneManager.LoadScene("Title");
            yield return null;
            yield return new WaitForSeconds(1.6f); // 페이드 인
            var title = Object.FindFirstObjectByType<TitleScreen>();
            Assert.That(title, Is.Not.Null);
            Capture(captureDir, "title-menu");

            // 게임 설명: 여러 쪽
            var guide = Object.FindFirstObjectByType<GuidePanel>();
            title.OpenGuide();
            yield return null;
            Assert.That(guide.IsOpen, Is.True);
            Assert.That(guide.PageCount, Is.GreaterThanOrEqualTo(13), "게임 설명 쪽 수 (족보 예시 포함)");
            Capture(captureDir, "title-guide");

            // 족보·승패 순서·예시 쪽 (글이 넘치지 않는지 캡처로 확인)
            for (int page = 7; page <= 10; page++)
            {
                guide.ShowPage(page);
                yield return null;
                Capture(captureDir, "title-guide-p" + (page + 1));
            }

            guide.Close();
            yield return null;

            // 설정: 값이 저장되고 다시 열면 그대로
            var settings = Object.FindFirstObjectByType<SettingsPanel>();
            title.OpenSettings();
            yield return null;
            Assert.That(settings.IsOpen, Is.True);
            SoundSettings.Music = 0.35f;
            SoundSettings.Sfx = 0.6f;
            settings.Close();
            title.OpenSettings();
            yield return null;
            Capture(captureDir, "title-settings");
            Assert.That(SoundSettings.Music, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(SoundSettings.MusicGain, Is.EqualTo(SoundSettings.Master * 0.35f).Within(0.001f));
            settings.Close();
            yield return null;

            // 캐릭터 소개: 이긴 상대(플레이어 2)만 열리고, 나머지는 실루엣
            SaveData.MarkDefeated(OpponentId.Player2);
            var profiles = Object.FindFirstObjectByType<ProfileUI>();
            title.OpenProfiles();
            yield return null;
            Assert.That(profiles.IsShown, Is.True);
            profiles.Select(1);
            yield return null;
            yield return null;
            Assert.That(profiles.Selected, Is.EqualTo(CharacterId.Player2));
            Capture(captureDir, "title-profile-player2");
            profiles.Select(4);
            yield return null;
            yield return null;
            Capture(captureDir, "title-profile-locked");
        }

        private static void Capture(string directory, string name)
        {
            if (directory != null)
            {
                CaptureUtil.Capture(Camera.main, Path.Combine(directory, name + ".png"));
            }
        }
    }
}

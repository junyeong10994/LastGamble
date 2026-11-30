using System.Collections;
using System.IO;
using System.Linq;
using LastGamble.Data;
using LastGamble.Tools;
using LastGamble.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LastGamble.Tests
{
    public class TitleMenuTests
    {
        private float _master;
        private float _music;
        private float _sfx;

        [SetUp]
        public void SetUp()
        {
            AudioListener.volume = 0f;
            _master = SoundSettings.Master;
            _music = SoundSettings.Music;
            _sfx = SoundSettings.Sfx;
            SaveData.Enabled = false;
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
        public IEnumerator TitleMenu_ThreeIllustratedGuidePagesAndSettings_Work()
        {
            string captureDir = CaptureUtil.GetCommandLineArg("-captureDir");
            SceneManager.LoadScene("Title");
            yield return null;
            yield return new WaitForSeconds(1.6f);
            var title = Object.FindFirstObjectByType<TitleScreen>();
            Assert.That(title, Is.Not.Null);
            Capture(captureDir, "title-menu");

            var guide = Object.FindFirstObjectByType<GuidePanel>();
            title.OpenGuide();
            yield return null;
            Assert.That(guide.IsOpen, Is.True);
            Assert.That(guide.PageCount, Is.EqualTo(3));
            int[] expectedCards = { 3, 18, 6 };
            for (int page = 0; page < expectedCards.Length; page++)
            {
                guide.ShowPage(page);
                yield return null;
                var images = guide.GetComponentsInChildren<RawImage>();
                Assert.That(images.Length, Is.EqualTo(expectedCards[page]));
                Assert.That(images.All(image => image.texture != null && image.texture.width == 52 && image.texture.height == 72), Is.True);
                var body = guide.transform.Find("Root/Body").GetComponent<Text>();
                Assert.That(body.preferredHeight, Is.LessThanOrEqualTo(body.rectTransform.rect.height));
                Capture(captureDir, "title-guide-p" + (page + 1));
            }

            guide.Close();
            yield return null;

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

            Assert.That(Object.FindFirstObjectByType<ProfileUI>(FindObjectsInactive.Include), Is.Null);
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

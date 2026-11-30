using System.Collections;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Game;
using LastGamble.Presentation;
using LastGamble.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastGamble.Tests
{
    public class HorrorAudioPlayTests
    {
        private float _listener, _master, _music, _sfx;

        [SetUp]
        public void SetUp()
        {
            _listener = AudioListener.volume;
            AudioListener.volume = 0f;
            _master = SoundSettings.Master;
            _music = SoundSettings.Music;
            _sfx = SoundSettings.Sfx;
            SoundSettings.Master = 1f;
            SoundSettings.Music = 1f;
            SoundSettings.Sfx = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            AudioListener.volume = _listener;
            SoundSettings.Master = _master;
            SoundSettings.Music = _music;
            SoundSettings.Sfx = _sfx;
            GameFlowManager.Test = null;
            SaveData.Enabled = true;
        }

        [UnityTest]
        public IEnumerator CandleLoopsRecoverAndSceneMusicChanges()
        {
            SceneManager.LoadScene("Title");
            yield return new WaitForSeconds(1.25f);
            AudioDirector title = FindDirector();
            AudioSource titleMusic = Source(title, "Music");
            AssertPlaying(titleMusic, "BGM_Title");
            Assert.That(titleMusic.clip.loadType, Is.EqualTo(AudioClipLoadType.Streaming));

            GameFlowManager.Test = new GameFlowManager.TestOptions();
            Object.FindFirstObjectByType<TitleScreen>().StartGame();
            yield return new WaitForSeconds(0.75f);
            Assert.That(titleMusic.isPlaying, Is.False, "Title music must fade before loading Game.");
            yield return new WaitForSeconds(1.35f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Game"));
            Assert.That(title == null, Is.True, "Title sources must be unloaded with their scene.");

            AudioDirector game = FindDirector();
            AudioSource music = Source(game, "Music");
            AudioSource room = Source(game, "Room");
            AudioSource tension = Source(game, "Tension");
            AudioSource slow = Source(game, "HeartbeatSlow");
            AudioSource fast = Source(game, "HeartbeatFast");
            AudioSource tinnitus = Source(game, "Tinnitus");
            AudioSource lamp = Source(game, "LampElectric");
            AudioSource weapon = Source(game, "Weapon");

            AssertPlaying(music, "BGM_Gambling");
            AssertPlaying(room, "Room_Ambience_Loop");
            AssertStopped(tension, slow, fast, tinnitus, lamp);
            game.PlayGunshot();
            AssertPlaying(weapon, "Revolver_Fire");
            game.PlayDryFire();
            AssertPlaying(weapon, "Revolver_DryFire");

            game.SetPlayerCandles(3);
            yield return new WaitForSeconds(0.55f);
            AssertPlaying(tension, "Tension_Low_Loop");
            AssertStopped(slow, fast, tinnitus);

            game.SetPlayerCandles(2);
            yield return new WaitForSeconds(0.55f);
            AssertPlaying(slow, "Heartbeat_Slow_Loop");
            AssertStopped(tension, fast, tinnitus);

            game.SetPlayerCandles(1);
            yield return new WaitForSeconds(0.55f);
            AssertPlaying(fast, "Heartbeat_Fast_Loop");
            AssertPlaying(tinnitus, "Tinnitus_Loop");
            AssertPlaying(lamp, "Lamp_Electric_Loop");
            Assert.That(tinnitus.volume, Is.LessThan(fast.volume));
            AssertStopped(slow);

            game.SetPlayerCandles(2);
            yield return new WaitForSeconds(0.55f);
            AssertPlaying(slow, "Heartbeat_Slow_Loop");
            AssertStopped(fast, tinnitus, lamp);

            SoundSettings.Music = 0f;
            yield return null;
            Assert.That(slow.volume, Is.Zero);
            Assert.That(music.volume, Is.Zero);
            Assert.That(weapon.volume, Is.GreaterThan(0f), "Music settings must not dim the weapon source.");
            SoundSettings.Music = 1f;

            game.SetPlayerCandles(0);
            yield return new WaitForSeconds(0.75f);
            AssertStopped(music, room, tension, slow, fast, tinnitus, lamp);

            game.PrepareMatch(OpponentId.Player4, 4);
            yield return new WaitForSeconds(0.60f);
            AssertPlaying(music, "BGM_Gambling");
            AssertPlaying(room, "Room_Ambience_Loop");
            AssertStopped(tension, slow, fast, tinnitus, lamp);

            game.BeginReaperTransition();
            game.PrepareMatch(OpponentId.Reaper, 4);
            yield return new WaitForSeconds(0.75f);
            AssertStopped(music, room, tension, slow, fast, tinnitus);
            AssertPlaying(lamp, "Lamp_Electric_Loop");

            game.RevealReaper();
            Assert.That(Source(game, "Sfx").isPlaying, Is.True);
            game.CompleteReaperTransition();
            yield return new WaitForSeconds(0.60f);
            AssertPlaying(music, "BGM_Reaper");
            AssertStopped(lamp);
            game.PlayGunshot();
            AssertPlaying(weapon, "Revolver_Fire_Reaper");

            game.EnterHospital();
            yield return new WaitForSeconds(1.0f);
            AssertPlaying(music, "BGM_Ending");
            AssertStopped(room, tension, slow, fast, tinnitus, lamp);

            PauseMenu.GoToTitle();
            yield return new WaitForSeconds(0.70f);
            Assert.That(game == null, Is.True, "The game director must be unloaded on return to title.");
            AssertPlaying(Source(FindDirector(), "Music"), "BGM_Title");
            Debug.Log("[AudioTest] Title, candles 4–0, relight, retry, Reaper, Ending, return, and weapon cues passed.");
        }

        [UnityTest]
        public IEnumerator ImportedHorrorCuesDecodeAndLoopCleanly()
        {
            var clips = Resources.Load<HorrorAudioClips>(HorrorAudioClips.ResourceName);
            Assert.That(clips, Is.Not.Null);
            foreach (AudioClip music in new[] { clips.Title, clips.Gambling, clips.Reaper, clips.Ending })
            {
                Assert.That(music, Is.Not.Null);
                Assert.That(music.loadType, Is.EqualTo(AudioClipLoadType.Streaming), music.name);
                Assert.That(music.channels, Is.EqualTo(2), music.name);
            }

            foreach (AudioClip effect in new[] { clips.RevolverFire, clips.RevolverFireReaper, clips.RevolverDryFire, clips.ReaperAppear })
            {
                Assert.That(effect, Is.Not.Null);
                float[] samples = new float[effect.samples];
                Assert.That(effect.GetData(samples, 0), Is.True, effect.name);
                float peak = 0f;
                foreach (float sample in samples)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                }

                Assert.That(peak, Is.InRange(0.05f, 0.98f), effect.name);
            }

            foreach (AudioClip loop in new[] { clips.RoomAmbience, clips.TensionLow, clips.HeartbeatSlow, clips.HeartbeatFast, clips.Tinnitus, clips.LampElectric })
            {
                Assert.That(loop, Is.Not.Null);
                Assert.That(loop.channels, Is.EqualTo(1), loop.name);
                float[] edge = new float[2];
                Assert.That(loop.GetData(edge, loop.samples - 1), Is.True, loop.name);
                Assert.That(Mathf.Abs(edge[0] - edge[1]), Is.LessThan(0.05f), loop.name);
            }

            Debug.Log("[AudioTest] Unity decoded the weapon and entrance PCM and checked the six ambience/horror loop boundaries.");
            yield return null;
        }

        private static AudioDirector FindDirector()
        {
            AudioDirector[] directors = Object.FindObjectsByType<AudioDirector>(FindObjectsSortMode.None);
            Assert.That(directors.Length, Is.EqualTo(1));
            return directors[0];
        }

        private static AudioSource Source(AudioDirector director, string child)
        {
            Transform transform = director.transform.Find(child);
            Assert.That(transform, Is.Not.Null, child);
            return transform.GetComponent<AudioSource>();
        }

        private static void AssertPlaying(AudioSource source, string clip)
        {
            Assert.That(source.clip?.name, Is.EqualTo(clip));
            Assert.That(source.isPlaying, Is.True, clip);
            Assert.That(source.volume, Is.GreaterThan(0f), clip);
        }

        private static void AssertStopped(params AudioSource[] sources)
        {
            foreach (AudioSource source in sources)
            {
                Assert.That(source.isPlaying, Is.False, source.name);
                Assert.That(source.volume, Is.Zero, source.name);
            }
        }
    }
}

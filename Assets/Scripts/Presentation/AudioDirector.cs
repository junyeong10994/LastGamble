using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 소리 연출 (CLAUDE.md 6-5, 11-2): 앰비언트 드론, 카드·촛불 효과음, 심장 소리, 멀리서 들리는 심전도 "삐-" 소리, 사신 대사 효과음.
    /// 심전도 소리는 평소 느리고 희미하다가 주인공 촛불이 줄수록 빨라지고 커진다 (현실의 혼수상태를 소리로만 암시).
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
        [Tooltip("심전도 소리 사용 (타이틀 화면에서는 끈다)")]
        [SerializeField] private bool ecgEnabled = true;
        [Tooltip("앰비언트 드론 기본 음량")]
        [SerializeField, Range(0f, 1f)] private float droneVolume = 0.22f;

        private AudioSource _ambient;
        private AudioSource _ecg;
        private AudioSource _heart;
        private AudioSource _sfx;
        private AudioSource _voice;
        private AudioClip _card;
        private AudioClip _flip;
        private AudioClip _candle;
        private AudioClip _extinguish;
        private AudioClip _relight;
        private AudioClip _ecgBeep;
        private AudioClip _heartbeat;
        private AudioClip _lighter;
        private AudioClip _cigarette;
        private AudioClip _stimulant;
        private AudioClip _drag;
        private AudioClip _gunshot;
        private AudioClip _dryFire;
        private AudioClip _hammer;
        private AudioClip _spin;
        private AudioClip _clink;
        private AudioClip _load;
        private AudioClip _tinnitus;
        private AudioClip[] _voices;
        private AudioLowPassFilter _muffle;
        private Coroutine _muffleRoutine;
        private float _silence = 1f;

        private int _playerCandles = 4;
        private float _nextEcg;
        private float _nextHeart;
        private bool _hospital;
        private int _intensity;

        private void OnEnable()
        {
            LastGamble.Data.SoundSettings.Changed += ApplyVolumes;
        }

        private void OnDisable()
        {
            LastGamble.Data.SoundSettings.Changed -= ApplyVolumes;
        }

        /// <summary>배경음(드론·심전도·심장) 배율 = 설정의 전체 × 배경음.</summary>
        private static float MusicGain => LastGamble.Data.SoundSettings.MusicGain;

        /// <summary>효과음 배율 = 설정의 전체 × 효과음.</summary>
        private static float SfxGain => LastGamble.Data.SoundSettings.SfxGain;

        private void ApplyVolumes()
        {
            if (_ambient != null)
            {
                _ambient.volume = (droneVolume + 0.05f * _intensity) * masterVolume * MusicGain * _silence;
            }
        }

        /// <summary>설정 화면에서 효과음 크기를 들어 볼 때.</summary>
        public void PlayPreview()
        {
            PlaySfx(_candle, 1f, 0f);
        }

        private void Awake()
        {
            // 자동 테스트·자동 진행 중에는 스피커로 소리가 나지 않게 한다 (에디터에서 직접 플레이할 때는 그대로)
            if (LastGamble.Game.LaunchOptions.Mute)
            {
                AudioListener.volume = 0f;
            }

            _ambient = CreateSource("Ambient", true);
            _ecg = CreateSource("Ecg", false);
            _heart = CreateSource("Heart", false);
            _sfx = CreateSource("Sfx", false);
            _voice = CreateSource("Voice", false);

            _ambient.clip = ProceduralAudio.Drone(7);
            _card = ProceduralAudio.NoiseBurst("Card", 11, 0.08f, 60f, 0.55f, 0.35f);
            _flip = ProceduralAudio.NoiseBurst("Flip", 12, 0.12f, 35f, 0.35f, 0.4f);
            _candle = ProceduralAudio.Thump("Candle", 420f, 260f, 0.12f, 0.25f);
            _extinguish = ProceduralAudio.NoiseBurst("Extinguish", 13, 0.45f, 7f, 0.12f, 0.45f);
            _relight = ProceduralAudio.NoiseBurst("Relight", 14, 0.3f, 9f, 0.25f, 0.3f);
            _ecgBeep = ProceduralAudio.Tone("EcgBeep", 980f, 0.14f, 0.008f, 0.04f, 0.5f);
            _heartbeat = ProceduralAudio.Heartbeat();
            _lighter = ProceduralAudio.NoiseBurst("Lighter", 15, 0.18f, 25f, 0.7f, 0.45f);
            _cigarette = ProceduralAudio.NoiseBurst("Cigarette", 16, 0.9f, 3f, 0.08f, 0.35f);
            _stimulant = ProceduralAudio.Stimulant();
            _drag = ProceduralAudio.Drag(17);
            _gunshot = ProceduralAudio.Gunshot(41);
            _dryFire = ProceduralAudio.DryFire();
            _hammer = ProceduralAudio.Hammer();
            _spin = ProceduralAudio.CylinderSpin(42);
            _clink = ProceduralAudio.Clink("BulletClink", 2900f, 0.25f, 0.35f);
            _load = ProceduralAudio.Clink("BulletLoad", 1700f, 0.18f, 0.5f);
            _tinnitus = ProceduralAudio.Tinnitus();
            _voices = new[] { ProceduralAudio.DealerVoice(1), ProceduralAudio.DealerVoice(2), ProceduralAudio.DealerVoice(3) };

            // 총에 맞았을 때 모든 소리가 먹먹해지도록 리스너에 저역 통과 필터를 달아 둔다 (평소에는 꺼 둔다)
            AudioListener listener = FindFirstObjectByType<AudioListener>();
            if (listener != null)
            {
                _muffle = listener.GetComponent<AudioLowPassFilter>();
                if (_muffle == null)
                {
                    _muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
                }

                _muffle.cutoffFrequency = 22000f;
                _muffle.enabled = false;
            }

            ApplyVolumes();
            _ambient.Play();
            _nextEcg = Time.time + 1.5f;
        }

        // ------------------------------------------------------------------ 상태

        /// <summary>주인공이 가진 촛불 수 (심장·심전도 소리의 빠르기와 크기).</summary>
        public void SetPlayerCandles(int count)
        {
            _playerCandles = Mathf.Max(0, count);
        }

        /// <summary>상대가 바뀔수록 드론이 커지고 낮아진다 (0 = 플레이어 2 … 3 = 사신).</summary>
        public void SetIntensity(int level)
        {
            _intensity = Mathf.Clamp(level, 0, 3);
            ApplyVolumes();
            _ambient.pitch = 1f - 0.04f * _intensity;
        }

        /// <summary>엔딩: 테이블의 소리가 멎고 병원 심전도 소리만 일정하게 들린다.</summary>
        public void EnterHospital()
        {
            _hospital = true;
            _ambient.Stop();
            _heart.Stop();
            _nextEcg = Time.time + 0.5f;
        }

        public void StopAll()
        {
            _hospital = false;
            ecgEnabled = false;
            _ambient.Stop();
            _heart.Stop();
            _ecg.Stop();
        }

        // ------------------------------------------------------------------ 효과음

        public void PlayCard()
        {
            PlaySfx(_card, 1f, 0.15f);
        }

        public void PlayFlip()
        {
            PlaySfx(_flip, 1f, 0.1f);
        }

        public void PlayCandle()
        {
            PlaySfx(_candle, 0.8f, 0.15f);
        }

        public void PlayExtinguish()
        {
            PlaySfx(_extinguish, 1f, 0.08f);
        }

        public void PlayRelight()
        {
            PlaySfx(_relight, 0.7f, 0.1f);
        }

        public void PlayItem(ItemType item)
        {
            switch (item)
            {
                case ItemType.Lighter:
                    PlaySfx(_lighter, 1f, 0.05f);
                    break;
                case ItemType.Cigarette:
                    PlaySfx(_lighter, 0.8f, 0.05f);
                    PlaySfx(_cigarette, 0.7f, 0.05f);
                    break;
                default:
                    PlaySfx(_stimulant, 1f, 0.02f);
                    break;
            }
        }

        // ------------------------------------------------------------------ 리볼버

        /// <summary>총알을 세우거나 옮길 때 나는 가벼운 쇳소리.</summary>
        public void PlayBulletClink()
        {
            PlaySfx(_clink, 0.6f, 0.12f);
        }

        /// <summary>총알이 약실에 들어가는 소리.</summary>
        public void PlayBulletLoad()
        {
            PlaySfx(_load, 0.8f, 0.06f);
        }

        public void PlayCylinderSpin()
        {
            PlaySfx(_spin, 0.9f, 0.03f);
        }

        public void PlayHammer()
        {
            PlaySfx(_hammer, 0.9f, 0.04f);
        }

        public void PlayDryFire()
        {
            PlaySfx(_dryFire, 1f, 0.03f);
        }

        public void PlayGunshot()
        {
            PlaySfx(_gunshot, 1f, 0.03f);
        }

        /// <summary>내가 맞았을 때: 소리가 먹먹해졌다가(저역 통과) 서서히 돌아오고, 이명이 들린다.</summary>
        public void Muffle(float duration)
        {
            _voice.PlayOneShot(_tinnitus, 0.5f * masterVolume * SfxGain);
            if (_muffle == null)
            {
                return;
            }

            if (_muffleRoutine != null)
            {
                StopCoroutine(_muffleRoutine);
            }

            _muffleRoutine = StartCoroutine(MuffleRoutine(duration));
        }

        private System.Collections.IEnumerator MuffleRoutine(float duration)
        {
            _muffle.enabled = true;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                // 처음엔 아주 먹먹하게(300Hz) 있다가 천천히 돌아온다
                _muffle.cutoffFrequency = Mathf.Lerp(300f, 22000f, k * k * k);
                yield return null;
            }

            _muffle.cutoffFrequency = 22000f;
            _muffle.enabled = false;
            _muffleRoutine = null;
        }

        /// <summary>잠깐의 정적: 배경음이 꺼졌다가 돌아온다 (상대가 쓰러진 직후).</summary>
        public System.Collections.IEnumerator Silence(float hold, float fade)
        {
            yield return FadeSilence(0f, 0.25f);
            yield return new WaitForSeconds(hold);
            yield return FadeSilence(1f, fade);
        }

        private System.Collections.IEnumerator FadeSilence(float target, float duration)
        {
            float from = _silence;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _silence = Mathf.Lerp(from, target, Mathf.Clamp01(elapsed / duration));
                ApplyVolumes();
                yield return null;
            }

            _silence = target;
            ApplyVolumes();
        }

        /// <summary>의자째 끌려가는(또는 다가오는) 소리.</summary>
        public void PlayDrag(float volume = 1f)
        {
            PlaySfx(_drag, volume, 0.04f);
        }

        /// <summary>사신 대사: 낮게 왜곡된 짧은 소리.</summary>
        public void PlayDealerVoice()
        {
            _voice.pitch = Random.Range(0.85f, 1.05f);
            _voice.PlayOneShot(_voices[Random.Range(0, _voices.Length)], 0.8f * masterVolume * SfxGain);
        }

        // ------------------------------------------------------------------ 주기적인 소리

        private void Update()
        {
            float now = Time.time;
            float danger = 1f - Mathf.Clamp01((_playerCandles - 1) / 3f); // 4개 이상 0 → 1개 이하 1

            if (ecgEnabled && now >= _nextEcg)
            {
                float volume = _hospital ? 0.45f : Mathf.Lerp(0.05f, 0.24f, danger);
                _ecg.PlayOneShot(_ecgBeep, volume * masterVolume * MusicGain * (_hospital ? 1f : _silence));
                _nextEcg = now + (_hospital ? 1.0f : Mathf.Lerp(2.2f, 0.6f, danger));
            }

            // 심장 소리: 주인공 촛불이 1~2개일 때 (0개 = 올인일 때 가장 빠르게)
            if (!_hospital && _playerCandles <= 2 && now >= _nextHeart)
            {
                float bpm = _playerCandles >= 2 ? 78f : _playerCandles == 1 ? 104f : 128f;
                _heart.PlayOneShot(_heartbeat, (_playerCandles >= 2 ? 0.35f : 0.55f) * masterVolume * MusicGain);
                _nextHeart = now + 60f / bpm;
            }
        }

        private void PlaySfx(AudioClip clip, float volume, float pitchJitter)
        {
            if (clip == null)
            {
                return;
            }

            _sfx.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _sfx.PlayOneShot(clip, volume * masterVolume * SfxGain);
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }
    }
}

using System;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// 소리 설정 (타이틀·일시정지 메뉴의 "설정"): 전체 음량, 배경음(드론·심전도·심장 소리), 효과음(카드·촛불·아이템·사신 목소리).
    /// PlayerPrefs에 저장되어 게임을 다시 켜도 유지된다.
    /// </summary>
    public static class SoundSettings
    {
        private const string MasterKey = "LastGamble.Volume.Master";
        private const string MusicKey = "LastGamble.Volume.Music";
        private const string SfxKey = "LastGamble.Volume.Sfx";

        private static bool s_loaded;
        private static float s_master = 1f;
        private static float s_music = 1f;
        private static float s_sfx = 1f;

        /// <summary>값이 바뀔 때마다 (소리 재생 중인 AudioDirector가 바로 반영한다).</summary>
        public static event Action Changed;

        public static float Master
        {
            get
            {
                Load();
                return s_master;
            }

            set => Set(ref s_master, MasterKey, value);
        }

        /// <summary>배경음: 앰비언트 드론, 심전도, 심장 소리.</summary>
        public static float Music
        {
            get
            {
                Load();
                return s_music;
            }

            set => Set(ref s_music, MusicKey, value);
        }

        /// <summary>효과음: 카드, 촛불, 아이템, 사신 목소리, 의자 끌리는 소리.</summary>
        public static float Sfx
        {
            get
            {
                Load();
                return s_sfx;
            }

            set => Set(ref s_sfx, SfxKey, value);
        }

        public static float MusicGain => Master * Music;

        public static float SfxGain => Master * Sfx;

        private static void Load()
        {
            if (s_loaded)
            {
                return;
            }

            s_loaded = true;
            s_master = PlayerPrefs.GetFloat(MasterKey, 1f);
            s_music = PlayerPrefs.GetFloat(MusicKey, 1f);
            s_sfx = PlayerPrefs.GetFloat(SfxKey, 1f);
        }

        private static void Set(ref float field, string key, float value)
        {
            Load();
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(field, value))
            {
                return;
            }

            field = value;
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}

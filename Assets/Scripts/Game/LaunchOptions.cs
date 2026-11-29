using System;
using System.Globalization;

namespace LastGamble.Game
{
    /// <summary>
    /// 실행 인수로 켜는 개발용 옵션. 빌드한 게임을 자동으로 끝까지 돌려 점검할 때 쓴다.
    /// 예: LastGamble.exe -autoplay -timescale 10 -logFile run.log
    /// </summary>
    public static class LaunchOptions
    {
        private static bool s_parsed;
        private static bool s_autoPlay;
        private static bool s_mute;
        private static float s_timeScale = 1f;

        /// <summary>-autoplay: 타이틀에서 바로 시작하고 주인공도 AI가 두며, 엔딩 후 종료한다.</summary>
        public static bool AutoPlay
        {
            get
            {
                Parse();
                return s_autoPlay;
            }
        }

        /// <summary>
        /// 소리를 끄는지: -mute 인수, 자동 진행(-autoplay), 배치 모드(명령줄 자동 테스트·캡처)에서는 끈다.
        /// 에디터에서 직접 플레이할 때는 켜져 있다.
        /// </summary>
        public static bool Mute
        {
            get
            {
                Parse();
                return s_mute || s_autoPlay || UnityEngine.Application.isBatchMode;
            }
        }

        /// <summary>-timescale N: 게임 속도 배율.</summary>
        public static float TimeScale
        {
            get
            {
                Parse();
                return s_timeScale;
            }
        }

        private static void Parse()
        {
            if (s_parsed)
            {
                return;
            }

            s_parsed = true;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-autoplay")
                {
                    s_autoPlay = true;
                }
                else if (args[i] == "-mute")
                {
                    s_mute = true;
                }
                else if (args[i] == "-timescale" && i + 1 < args.Length &&
                         float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value > 0f)
                {
                    s_timeScale = value;
                }
            }
        }
    }
}

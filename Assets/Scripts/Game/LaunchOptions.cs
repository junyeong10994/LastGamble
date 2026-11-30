using System;
using System.Globalization;
using LastGamble.Core;

namespace LastGamble.Game
{
    public static class LaunchOptions
    {
        private static bool s_parsed;
        private static bool s_autoPlay;
        private static bool s_mute;
        private static bool s_sound;
        private static int? s_seed;
        private static float s_titleHold;
        private static float s_demoFast;
        private static OpponentId? s_startAt;

        public static OpponentId? StartAt
        {
            get
            {
                Parse();
                return s_autoPlay ? s_startAt : null;
            }
        }
        private static float s_timeScale = 1f;

        public static bool AutoPlay
        {
            get
            {
                Parse();
                return s_autoPlay;
            }
        }

        public static bool Mute
        {
            get
            {
                Parse();
                return s_mute || (s_autoPlay && !s_sound) || UnityEngine.Application.isBatchMode;
            }
        }

        public static int? Seed
        {
            get
            {
                Parse();
                return s_seed;
            }
        }

        public static float TitleHold
        {
            get
            {
                Parse();
                return s_titleHold;
            }
        }

        public static float DemoFast
        {
            get
            {
                Parse();
                return s_autoPlay ? s_demoFast : 0f;
            }
        }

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
                else if (args[i] == "-sound")
                {
                    s_sound = true;
                }
                else if (args[i] == "-seed" && i + 1 < args.Length &&
                         int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                {
                    s_seed = seed;
                }
                else if (args[i] == "-startat" && i + 1 < args.Length &&
                         Enum.TryParse(args[i + 1], true, out OpponentId startAt))
                {
                    s_startAt = startAt;
                }
                else if (args[i] == "-demofast" && i + 1 < args.Length &&
                         float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float fast) && fast > 1f)
                {
                    s_demoFast = fast;
                }
                else if (args[i] == "-titlehold" && i + 1 < args.Length &&
                         float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hold) && hold > 0f)
                {
                    s_titleHold = hold;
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

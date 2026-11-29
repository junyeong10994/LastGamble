using System.Collections.Generic;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    /// <summary>
    /// 게임을 껐다 켜도 남는 기록 (PlayerPrefs): 이긴 상대(캐릭터 소개 해금)와 엔딩을 봤는지.
    /// 타이틀의 "캐릭터 소개"가 이 기록으로 열린 인물을 보여 준다.
    /// 자동 진행·테스트에서는 Enabled = false로 두어 실제 기록을 건드리지 않는다 (메모리에만 남는다).
    /// </summary>
    public static class SaveData
    {
        private const string DefeatedPrefix = "LastGamble.Defeated.";
        private const string EndingKey = "LastGamble.EndingSeen";

        private static readonly HashSet<string> s_memory = new HashSet<string>();

        /// <summary>false면 PlayerPrefs 대신 메모리에만 기록한다 (자동 진행·테스트).</summary>
        public static bool Enabled { get; set; } = true;

        public static bool IsDefeated(OpponentId opponent)
        {
            return Get(DefeatedPrefix + opponent);
        }

        public static void MarkDefeated(OpponentId opponent)
        {
            Set(DefeatedPrefix + opponent);
        }

        public static bool EndingSeen => Get(EndingKey);

        public static void MarkEndingSeen()
        {
            Set(EndingKey);
        }

        /// <summary>지금까지 이긴 상대 목록.</summary>
        public static List<OpponentId> GetDefeated()
        {
            var defeated = new List<OpponentId>();
            foreach (OpponentId opponent in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                if (IsDefeated(opponent))
                {
                    defeated.Add(opponent);
                }
            }

            return defeated;
        }

        /// <summary>기록을 모두 지운다 (메모리 기록 포함).</summary>
        public static void ResetAll()
        {
            s_memory.Clear();
            if (!Enabled)
            {
                return;
            }

            foreach (OpponentId opponent in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                PlayerPrefs.DeleteKey(DefeatedPrefix + opponent);
            }

            PlayerPrefs.DeleteKey(EndingKey);
            PlayerPrefs.Save();
        }

        private static bool Get(string key)
        {
            return Enabled ? PlayerPrefs.GetInt(key, 0) == 1 : s_memory.Contains(key);
        }

        private static void Set(string key)
        {
            if (!Enabled)
            {
                s_memory.Add(key);
                return;
            }

            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }
    }
}

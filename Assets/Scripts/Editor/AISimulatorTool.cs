using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using LastGamble.AI;
using LastGamble.Core;
using LastGamble.Data;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// AI 대전 시뮬레이터 (CLAUDE.md 9장 5번, 에디터 전용): 성향별 AI끼리 자동 대전해 승률을 CSV로 저장한다.
    /// 메뉴 Tools > Last Gamble > Run AI Simulation → Docs/Balance/ai_simulation.csv
    /// 성향 수치는 Assets/Data/AI의 AIProfile 에셋(조정한 값)을 읽는다.
    /// </summary>
    public static class AISimulatorTool
    {
        public const string OutputPath = "Docs/Balance/ai_simulation.csv";

        /// <summary>주인공 자리를 대신 두는 "보통 플레이어" 성향 (난이도 곡선 측정용): 1발 남기고 장전, 상대가 1개면 끝내기.</summary>
        public static readonly AIPersonality StandardPlayer = new AIPersonality(0.35, 0.60, 0.10, 1, 1, true);

        [MenuItem("Tools/Last Gamble/Run AI Simulation", priority = 40)]
        public static void RunFromMenu()
        {
            string summary = Run(200, 100);
            EditorUtility.DisplayDialog("AI 시뮬레이션 완료", summary, "확인");
            EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>명령줄(-executeMethod)용.</summary>
        public static void RunFromCommandLine()
        {
            Run(200, 100);
        }

        public static string Run(int curveMatches, int roundRobinMatches)
        {
            var watch = Stopwatch.StartNew();
            var personalities = LoadPersonalities();
            RuleConfig rules = LoadRules();
            ItemConfig items = LoadItems();
            var rows = new List<SimulationSummary>();

            // 1. 난이도 곡선: 보통 플레이어 vs 각 상대 (실제 승부 설정: 촛불 수, 사신전 규칙, 아이템, 총알 수치)
            int seed = 1000;
            foreach (OpponentId opponent in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                rows.Add(MatchSimulator.RunMany("standard_vs_" + opponent, MatchConfig.For(opponent, rules), StandardPlayer, personalities[opponent], curveMatches, seed++, 200, items));
                EditorUtility.DisplayProgressBar("AI 시뮬레이션", opponent.ToString(), rows.Count / 10f);
            }

            // 2. 성향끼리 리그전: 같은 조건(일반 상대 촛불 대 촛불, 아이템 있음, 일반 규칙)
            var neutral = new MatchConfig(rules.PlayerCandles, rules.OpponentCandles, false, true, rules);
            var ids = new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper };
            for (int i = 0; i < ids.Length; i++)
            {
                for (int j = i + 1; j < ids.Length; j++)
                {
                    rows.Add(MatchSimulator.RunMany(ids[i] + "_vs_" + ids[j], neutral, personalities[ids[i]], personalities[ids[j]], roundRobinMatches, seed++, 200, items));
                    EditorUtility.DisplayProgressBar("AI 시뮬레이션", ids[i] + " vs " + ids[j], rows.Count / 10f);
                }
            }

            EditorUtility.ClearProgressBar();
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var csv = new StringBuilder();
            csv.AppendLine(SimulationSummary.CsvHeader);
            foreach (SimulationSummary row in rows)
            {
                csv.AppendLine(row.ToCsv());
            }

            File.WriteAllText(OutputPath, csv.ToString(), new UTF8Encoding(false));

            var report = new StringBuilder();
            report.AppendLine("[AISimulator] " + rows.Count + "개 대진, " + watch.Elapsed.TotalSeconds.ToString("F0") + "초 → " + OutputPath);
            foreach (SimulationSummary row in rows)
            {
                report.AppendLine("  " + row.Name + ": 주인공 자리 승률 " + (row.PlayerWinRate * 100).ToString("F1") + "%, 평균 " + row.AverageHands.ToString("F1")
                    + "판 (최대 " + row.MaxHands + "), 판당 발사 " + row.ShotsPerHand.ToString("F2") + ", 발사당 꺼진 촛불 " + row.CandlesPerShotAll.ToString("F2")
                    + ", 평균 장전 " + row.AverageLoad(Seat.Player).ToString("F1") + "/" + row.AverageLoad(Seat.Opponent).ToString("F1")
                    + ", 판당 포기 " + row.FoldsPerHand(Seat.Player).ToString("F2") + "/" + row.FoldsPerHand(Seat.Opponent).ToString("F2"));
            }

            Debug.Log(report.ToString());
            return report.ToString();
        }

        private static RuleConfig LoadRules()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RuleConfigAsset>(RuleConfigAsset.AssetPath);
            return asset != null ? asset.ToConfig() : RuleConfig.Default;
        }

        private static ItemConfig LoadItems()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ItemConfigAsset>("Assets/Data/ItemConfig.asset");
            return asset != null ? asset.ToConfig() : ItemConfig.Default;
        }

        private static Dictionary<OpponentId, AIPersonality> LoadPersonalities()
        {
            var result = new Dictionary<OpponentId, AIPersonality>();
            foreach (OpponentId id in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                var profile = AssetDatabase.LoadAssetAtPath<AIProfile>("Assets/Data/AI/AI_" + id + ".asset");
                result[id] = profile != null ? profile.Personality : AIPersonality.Default(id);
            }

            return result;
        }
    }
}

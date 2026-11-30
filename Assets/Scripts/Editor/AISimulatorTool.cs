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
    public static class AISimulatorTool
    {
        public const string OutputPath = "Docs/Balance/ai_simulation.csv";

        public static readonly AIPersonality StandardPlayer = new AIPersonality(0.35, 0.60, 0.10, 1, 1, true);

        [MenuItem("Tools/Last Gamble/Run AI Simulation", priority = 40)]
        public static void RunFromMenu()
        {
            string summary = Run(200, 100);
            EditorUtility.DisplayDialog("AI 시뮬레이션 완료", summary, "확인");
            EditorUtility.RevealInFinder(OutputPath);
        }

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

            int seed = 1000;
            foreach (OpponentId opponent in new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper })
            {
                rows.Add(MatchSimulator.RunMany("standard_vs_" + opponent, MatchConfig.For(opponent, rules), StandardPlayer, personalities[opponent], curveMatches, seed++, 200, items));
                EditorUtility.DisplayProgressBar("AI 시뮬레이션", opponent.ToString(), rows.Count / 10f);
            }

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

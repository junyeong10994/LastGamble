using System.Collections;
using System.IO;
using LastGamble.Core;
using LastGamble.Game;
using LastGamble.Tools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastGamble.Tests
{
    /// <summary>
    /// Game 씬을 실제로 열고 자동 진행으로 끝까지 돌려 본다 (연출·흐름 통합 테스트).
    /// 명령줄에 -captureDir 경로를 주면 주요 장면을 PNG로 저장한다.
    /// </summary>
    public class GameFlowPlayTests
    {
        private const float TimeScale = 8f;
        private const float TimeoutSeconds = 300f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameFlowManager.Test = null;
        }

        [UnityTest]
        public IEnumerator AutoPlay_FirstMatch_RunsToTheEnd_WithCandlesInSync()
        {
            GameFlowManager.Test = new GameFlowManager.TestOptions { AutoPlay = true, Seed = 20261129 };
            Time.timeScale = TimeScale;
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;

            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            Assert.That(flow, Is.Not.Null, "Game 씬에 GameFlowManager가 없다");
            MatchController controller = flow.MatchController;

            string captureDir = CaptureUtil.GetCommandLineArg("-captureDir");
            var captured = new System.Collections.Generic.HashSet<string>();
            controller.Step += step =>
            {
                if (captureDir != null && (step == "TurnOrderShown" || step == "Dealt" || step == "Community" || step == "Showdown") && captured.Add(step))
                {
                    CaptureUtil.Capture(Camera.main, Path.Combine(captureDir, "flow-" + step + ".png"));
                }
            };

            int hands = 0;
            controller.HandFinished += hand =>
            {
                hands++;
                CandleLedger ledger = controller.Match.Candles;
                Assert.That(ledger.Pot, Is.EqualTo(0), "판이 끝났는데 판돈이 남아 있다");
                Assert.That(controller.Table.GetCandleCount(Seat.Player), Is.EqualTo(ledger.Get(Seat.Player)), "주인공 촛불 연출 불일치");
                Assert.That(controller.Table.GetCandleCount(Seat.Opponent), Is.EqualTo(ledger.Get(Seat.Opponent)), "상대 촛불 연출 불일치");
            };

            float start = Time.realtimeSinceStartup;
            while (!flow.IsFinished)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(TimeoutSeconds), "승부가 제한 시간 안에 끝나지 않았다");
                yield return null;
            }

            Assert.That(flow.LastOutcome, Is.Not.Null);
            Assert.That(flow.LastOutcome.Value, Is.Not.EqualTo(MatchOutcome.InProgress));
            Assert.That(hands, Is.GreaterThan(0));
            Debug.Log("[Test] 승부 결과 " + flow.LastOutcome + ", 판 수 " + hands + ", 실제 소요 " + (Time.realtimeSinceStartup - start).ToString("F1") + "초");
        }
    }
}

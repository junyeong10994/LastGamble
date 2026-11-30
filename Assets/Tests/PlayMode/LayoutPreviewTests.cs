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
    [Explicit("화면 구성 확인용 캡처")]
    public class LayoutPreviewTests
    {
        [SetUp]
        public void SetUp()
        {
            AudioListener.volume = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            AudioListener.volume = 1f;
            Time.timeScale = 1f;
            GameFlowManager.Test = null;
            LastGamble.Data.SaveData.ResetAll();
            LastGamble.Data.SaveData.Enabled = true;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Capture_Table([Values(OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper)] OpponentId opponent)
        {
            string directory = CaptureUtil.GetCommandLineArg("-captureDir") ?? "Temp/Preview";
            GameFlowManager.Test = new GameFlowManager.TestOptions { AutoPlay = true, Seed = 11, Pace = 0.5f, StartAt = opponent };
            Time.timeScale = 6f;
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;

            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            MatchController controller = flow.MatchController;
            int dealt = 0;
            bool showdown = false;
            bool turnOrder = false;
            controller.Step += step =>
            {
                if (step == "Dealt")
                {
                    dealt++;
                }
                else if (step == "Showdown")
                {
                    showdown = true;
                }
                else if (step == "TurnOrderShown")
                {
                    turnOrder = true;
                }
            };

            float start = Time.realtimeSinceStartup;
            while (!turnOrder && Time.realtimeSinceStartup - start < 120f)
            {
                yield return null;
            }

            Capture(directory, opponent + "-turnorder");
            while (dealt < 2 && Time.realtimeSinceStartup - start < 200f)
            {
                yield return null;
            }

            Capture(directory, opponent + "-dealt");
            while (!showdown && Time.realtimeSinceStartup - start < 260f)
            {
                yield return null;
            }

            if (showdown)
            {
                Capture(directory, opponent + "-showdown");
            }

            flow.StopAllCoroutines();
            controller.StopAllCoroutines();
            controller.Table.StopAllCoroutines();
            controller.Table.SetupBullets(17, 9);
            yield return null;
            Capture(directory, opponent + "-bullets");

            var revolver = controller.Table.Revolver;
            TablePose(revolver, controller.Table.Layout.PlayerAim.position, controller.Table.Layout.OpponentHead.position, 1f);
            for (int i = 0; i < 3; i++)
            {
                revolver.ShowRound(i);
            }

            yield return null;
            Capture(directory, opponent + "-aim-player");
            TablePose(revolver, controller.Table.Layout.OpponentAim.position, Camera.main.transform.position + new Vector3(0.2f, -0.05f, 0f), 1.6f);
            yield return null;
            Capture(directory, opponent + "-aim-opponent");
            revolver.SnapToRest();
            yield return null;
            Capture(directory, opponent + "-revolver-rest");

            var fire = Object.FindFirstObjectByType<LastGamble.UI.FireUI>();
            fire.Show(6, 8, true, 4);
            yield return null;
            Capture(directory, opponent + "-fire-buttons");
            fire.ShowFoldShot(2, 5, 4);
            yield return null;
            Capture(directory, opponent + "-fold-shot-buttons");
            fire.Hide();

            var opponentView = Object.FindFirstObjectByType<LastGamble.Presentation.OpponentView>();
            yield return opponentView.Slump();
            yield return null;
            Capture(directory, opponent + "-slump");
        }

        private static void TablePose(LastGamble.Presentation.RevolverView revolver, Vector3 position, Vector3 target, float scale)
        {
            revolver.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, Vector3.up));
            revolver.transform.localScale = Vector3.one * scale;
        }

        private static void Capture(string directory, string name)
        {
            CaptureUtil.Capture(Camera.main, Path.Combine(directory, "preview-" + name + ".png"));
        }
    }
}

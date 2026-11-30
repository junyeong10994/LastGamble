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
    /// 화면 구성 확인용 캡처 (테이블·카드·촛불·아이템·인물 배치). 평소 테스트에서는 건너뛰고,
    /// 명령줄에서 -testFilter LastGamble.Tests.LayoutPreviewTests -captureDir 경로 로 직접 실행한다.
    /// </summary>
    [Explicit("화면 구성 확인용 캡처")]
    public class LayoutPreviewTests
    {
        [SetUp]
        public void SetUp()
        {
            AudioListener.volume = 0f; // 테스트 중에는 소리를 내지 않는다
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

            // 총알이 많이 쌓였을 때 (6발씩 줄 짓기) 확인: 진행을 멈추고 총알만 늘려 찍는다
            flow.StopAllCoroutines();
            controller.StopAllCoroutines();
            controller.Table.StopAllCoroutines();
            controller.Table.SetupBullets(17, 9);
            yield return null;
            Capture(directory, opponent + "-bullets");

            // 리볼버를 든 모습 (내가 쏠 때 / 상대가 쏠 때)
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

            // 장전 버튼: 쇼다운에서 이겼을 때 / 상대가 포기했을 때
            var fire = Object.FindFirstObjectByType<LastGamble.UI.FireUI>();
            fire.Show(6, 8, true, 4);
            yield return null;
            Capture(directory, opponent + "-fire-buttons");
            fire.ShowFoldShot(2, 5, 4);
            yield return null;
            Capture(directory, opponent + "-fold-shot-buttons");
            fire.Hide();

            // 상대가 쓰러진 모습 (뒤로 젖혀져야 하고, 팔이 테이블을 뚫으면 안 된다)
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

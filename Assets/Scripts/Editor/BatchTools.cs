using LastGamble.Core;
using LastGamble.Tools;
using LastGamble.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 명령줄(배치 모드) 도구. 씬을 만들고 카메라 화면을 PNG로 저장해 구성을 확인한다 (보고서 스크린샷 용도로도 사용).
    /// 예: Unity.exe -batchmode -projectPath . -executeMethod LastGamble.EditorTools.BatchTools.BuildAndCapture -captureOut C:\shot.png -quit
    /// </summary>
    public static class BatchTools
    {
        public static void BuildAndCapture()
        {
            GameSceneBuilder.Build();
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            ShowUiPreview();
            CaptureUtil.Capture(Camera.main, CaptureUtil.GetCommandLineArg("-captureOut") ?? "Temp/capture.png");
        }

        /// <summary>두 씬을 모두 만들고 타이틀 화면을 캡처한다.</summary>
        public static void BuildAllAndCaptureTitle()
        {
            BuildTools.BuildAllScenes();
            EditorSceneManager.OpenScene(TitleSceneBuilder.ScenePath);
            CaptureUtil.Capture(Camera.main, CaptureUtil.GetCommandLineArg("-captureOut") ?? "Temp/title.png");
        }

        /// <summary>UI가 어떻게 보이는지 확인하기 위한 예시 내용.</summary>
        private static void ShowUiPreview()
        {
            var hud = Object.FindFirstObjectByType<HUD>();
            hud.SetOpponent("플레이어 2 (47세, 가정주부)");
            hud.SetHandInfo(3, Seat.Player);
            hud.SetCounts(4, 3, 5);
            hud.ShowAction("상대: 레이즈 (+1)");
            hud.ShowResult("내 패: 행렬 (합 12)\n상대 패: 쌍 (합 9)\n이겼다 · 판돈 4개를 가져온다");
            Object.FindFirstObjectByType<SubtitleUI>().ShowStatic("살고 싶다면, 이기면 된다.");
            Object.FindFirstObjectByType<BettingUI>().Show(new[] { BetAction.CheckCall, BetAction.Fold }, true, "첫 번째 베팅 · 상대가 레이즈했다",
                new[] { ItemType.Cigarette, ItemType.Lighter, ItemType.Lighter, ItemType.Bacchus }, new[] { ItemType.Cigarette, ItemType.Lighter, ItemType.Bacchus });
            hud.ShowNote("엿본 상대 카드: 검 7");
        }
    }
}

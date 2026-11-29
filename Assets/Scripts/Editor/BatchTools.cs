using System;
using System.IO;
using LastGamble.Core;
using LastGamble.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
            Capture(Camera.main, GetArg("-captureOut") ?? "Temp/capture.png", 1600, 900);
        }

        /// <summary>UI가 어떻게 보이는지 확인하기 위한 예시 내용.</summary>
        private static void ShowUiPreview()
        {
            var hud = Object.FindFirstObjectByType<HUD>();
            hud.SetOpponent("플레이어 2 (47세, 가정주부)");
            hud.SetHandInfo(3, Seat.Player);
            hud.SetCounts(4, 3, 5);
            hud.ShowAction("상대: 레이즈 (+1)");
            hud.ShowResult("내 패: 행렬 (합 12)\n상대 패: 쌍 (합 9)\n내가 이겼다 · 촛불 +4");
            Object.FindFirstObjectByType<SubtitleUI>().ShowStatic("살고 싶다면, 이기면 된다.");
            Object.FindFirstObjectByType<BettingUI>().Show(new[] { BetAction.CheckCall, BetAction.Fold }, true, "당신의 차례");
        }

        /// <summary>카메라 화면(UI 포함)을 PNG로 저장한다. 오버레이 캔버스는 잠시 카메라 캔버스로 바꿔서 함께 찍는다.</summary>
        public static void Capture(Camera camera, string outPath, int width, int height)
        {
            if (camera == null)
            {
                throw new InvalidOperationException("캡처할 카메라가 없다.");
            }

            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;

            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas)
                {
                    continue;
                }

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 0.4f;
                var fonts = canvas.GetComponent<KoreanFontApplier>();
                if (fonts != null)
                {
                    fonts.Apply();
                }

                var scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
            }

            Canvas.ForceUpdateCanvases();

            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else
            {
                camera.Render();
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            camera.targetTexture = null;

            string directory = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(outPath, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
            Debug.Log("[BatchTools] 캡처 저장: " + outPath);
        }

        public static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}

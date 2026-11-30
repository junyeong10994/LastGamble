using LastGamble.Core;
using LastGamble.Tools;
using LastGamble.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastGamble.EditorTools
{
    public static class BatchTools
    {
        public static void BuildAndCapture()
        {
            GameSceneBuilder.Build();
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            ShowUiPreview();
            CaptureUtil.Capture(Camera.main, CaptureUtil.GetCommandLineArg("-captureOut") ?? "Temp/capture.png");
        }

        public static void BuildAllAndCaptureTitle()
        {
            BuildTools.BuildAllScenes();
            EditorSceneManager.OpenScene(TitleSceneBuilder.ScenePath);
            CaptureUtil.Capture(Camera.main, CaptureUtil.GetCommandLineArg("-captureOut") ?? "Temp/title.png");
        }

        public static void CaptureCharacterLineup()
        {
            string directory = CaptureUtil.GetCommandLineArg("-captureDir") ?? "Temp/Lineup";
            CharacterModelBuilder.ResetCache();
            GameArt art = GameArtBuilder.Build();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.08f, 0.07f, 0.07f);
            RenderSettings.fog = false;

            var kinds = new[] { CharacterKind.Protagonist, CharacterKind.Player2, CharacterKind.Player3, CharacterKind.Player4, CharacterKind.Reaper };
            for (int i = 0; i < kinds.Length; i++)
            {
                GameObject model = CharacterModelBuilder.BuildSeated(kinds[i], kinds[i].ToString(), null, art, true);
                model.transform.position = new Vector3((i - 2) * 0.9f, 0f, 0f);
            }

            GameObject dealer = CharacterModelBuilder.BuildReaperDealer("Dealer", null, art);
            dealer.transform.position = new Vector3(2.8f, 0f, -0.2f);

            var keyGo = new GameObject("Key");
            keyGo.transform.SetPositionAndRotation(new Vector3(0.6f, 2.4f, 2.6f), Quaternion.Euler(35f, 200f, 0f));
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.1f;
            key.color = new Color(1f, 0.86f, 0.7f);

            var cameraGo = new GameObject("LineupCamera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.05f;
            cameraGo.transform.position = new Vector3(0.35f, 1.15f, 5.6f);
            cameraGo.transform.LookAt(new Vector3(0.35f, 0.95f, 0f));
            CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "lineup.png"), 1800, 800);

            camera.fieldOfView = 26f;
            for (int i = 0; i < kinds.Length; i++)
            {
                var head = new Vector3((i - 2) * 0.9f, CharacterModelBuilder.SeatedHead.y, CharacterModelBuilder.SeatedHead.z);
                cameraGo.transform.position = head + new Vector3(0.12f, 0.02f, 0.75f);
                cameraGo.transform.LookAt(head + new Vector3(0f, -0.12f, 0f));
                CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "face-" + kinds[i] + ".png"), 800, 800);
            }

            cameraGo.transform.position = dealer.transform.position + new Vector3(0.3f, 1.3f, 1.6f);
            cameraGo.transform.LookAt(dealer.transform.position + new Vector3(0f, 1.2f, 0f));
            camera.fieldOfView = 50f;
            CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "dealer.png"), 800, 900);
        }

        public static void SetupFinalArt()
        {
            LastGambleArtSetup.Run();
            BuildTools.BuildAllScenes();
        }

        public static void SetupAndCaptureFinalArt()
        {
            SetupFinalArt();
            CaptureFinalArt();
        }

        public static void CaptureFinalArt()
        {
            string directory = CaptureUtil.GetCommandLineArg("-captureDir") ?? "Temp/FinalArt";
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                foreach (Transform child in canvas.transform)
                {
                    child.gameObject.SetActive(child.name == "LowResView");
                }
            }

            Camera camera = Camera.main;
            var view = Object.FindFirstObjectByType<LastGamble.Presentation.OpponentView>();
            var so = new UnityEditor.SerializedObject(view);
            string[] fields = { "player2", "player3", "player4", "reaper" };
            var models = new GameObject[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                models[i] = (GameObject)so.FindProperty(fields[i]).objectReferenceValue;
            }

            Vector3 home = camera.transform.position;
            Quaternion homeRotation = camera.transform.rotation;
            for (int i = 0; i < fields.Length; i++)
            {
                for (int j = 0; j < models.Length; j++)
                {
                    models[j].SetActive(i == j);
                }

                camera.transform.SetPositionAndRotation(home, homeRotation);
                CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "seat-" + fields[i] + ".png"));
                camera.transform.position = new Vector3(1.45f, 1.05f, 0.95f);
                camera.transform.LookAt(new Vector3(0f, 0.85f, 0.85f));
                CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "side-" + fields[i] + ".png"));
                camera.transform.position = new Vector3(0.05f, 1.32f, 0.35f);
                camera.transform.LookAt(new Vector3(0f, 1.3f, 1.0f));
                CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "face-" + fields[i] + ".png"));
            }

            Transform dealer = GameObject.Find("Dealer").transform;
            camera.transform.position = dealer.position + new Vector3(0.9f, 1.25f, -0.9f);
            camera.transform.LookAt(dealer.position + new Vector3(0f, 1.15f, 0f));
            CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "dealer.png"));

            Transform ending = GameObject.Find("EndingCamera").transform;
            camera.transform.SetPositionAndRotation(ending.position, ending.rotation);
            RenderSettings.fogDensity = 0.12f;
            CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "ending.png"));

            EditorSceneManager.OpenScene(TitleSceneBuilder.ScenePath);
            CaptureUtil.Capture(Camera.main, System.IO.Path.Combine(directory, "title.png"));
        }

        private static void ShowUiPreview()
        {
            var hud = Object.FindFirstObjectByType<HUD>();
            hud.SetOpponent("플레이어 2 (47세, 가정주부)");
            hud.SetHandInfo(3, Seat.Player);
            hud.SetCounts(4, 3, 4, 5, 2);
            hud.ShowPlayerHand(HandEvaluator.Evaluate(Card.White(3), Card.Black(4), Card.White(5)));
            hud.ShowResult("내 패: 행렬 (합 12)\n상대 패: 쌍 (합 9)\n이겼다 · 걸린 총알 4발을 가져오고 쏜다");
            Object.FindFirstObjectByType<SubtitleUI>().ShowStatic("살고 싶다면, 이기면 된다.");
            var context = new LastGamble.Game.BetDecisionContext(Seat.Player, OpponentId.Player2, new[] { Card.White(3), Card.Black(7) }, null, 0, false,
                new[] { BetAction.CheckCall, BetAction.Raise, BetAction.Fold }, true, 1, 3, 4, 5, 2, 1, 2, 2,
                new[] { ItemType.Cigarette, ItemType.Stimulant }, new[] { ItemType.Cigarette });
            Object.FindFirstObjectByType<BettingUI>().Show(context, "첫 번째 베팅 · 상대가 레이즈했다 · 내 총알 5발 · 판돈 1발");
            hud.ShowNote("엿본 상대 카드: 검 7");
        }
    }
}

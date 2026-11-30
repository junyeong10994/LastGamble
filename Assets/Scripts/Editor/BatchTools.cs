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

        /// <summary>
        /// 인물 모델 확인용: 빈 씬에 앉은 인물 5명과 서 있는 사신을 늘어놓고 전체·얼굴 사진을 찍는다 (씬은 저장하지 않음).
        /// -captureDir 폴더에 lineup.png, face-*.png를 남긴다.
        /// </summary>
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

        /// <summary>최종 에셋 적용 (DEVLOG 19): 임포트·머티리얼·프리팹·카드·후처리를 만든 뒤 두 씬을 다시 만든다.</summary>
        public static void SetupFinalArt()
        {
            LastGambleArtSetup.Run();
            BuildTools.BuildAllScenes();
        }

        /// <summary>SetupFinalArt 다음에 CaptureFinalArt.</summary>
        public static void SetupAndCaptureFinalArt()
        {
            SetupFinalArt();
            CaptureFinalArt();
        }

        /// <summary>
        /// 최종 에셋 확인용 정지 화면 (에디터 모드, 씬은 저장하지 않음): 게임 시점의 상대 4명, 옆에서 본 착석·테이블 간격,
        /// 딜러, 엔딩, 타이틀, 캐릭터 소개 사진. -captureDir 폴더에 PNG를 남긴다.
        /// </summary>
        public static void CaptureFinalArt()
        {
            string directory = CaptureUtil.GetCommandLineArg("-captureDir") ?? "Temp/FinalArt";
            EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                // 저해상도 화면(LowResView)만 남기고 HUD·버튼은 숨긴다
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
            RenderSettings.fogDensity = 0.12f; // 엔딩에서는 GameFlowManager가 안개를 옅게 한다 (endingFogDensity)
            CaptureUtil.Capture(camera, System.IO.Path.Combine(directory, "ending.png"));

            EditorSceneManager.OpenScene(TitleSceneBuilder.ScenePath);
            CaptureUtil.Capture(Camera.main, System.IO.Path.Combine(directory, "title.png"));
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                canvas.gameObject.SetActive(false);
            }

            var studio = Object.FindFirstObjectByType<LastGamble.Presentation.PortraitStudio>();
            var studioSo = new UnityEditor.SerializedObject(studio);
            UnityEditor.SerializedProperty list = studioSo.FindProperty("models");
            var portraitCamera = (Camera)studioSo.FindProperty("portraitCamera").objectReferenceValue;
            for (int i = 0; i < list.arraySize; i++)
            {
                for (int j = 0; j < list.arraySize; j++)
                {
                    ((GameObject)list.GetArrayElementAtIndex(j).objectReferenceValue).SetActive(i == j);
                }

                CaptureUtil.Capture(portraitCamera, System.IO.Path.Combine(directory, "portrait-" + i + ".png"), 640, 800);
            }
        }

        /// <summary>UI가 어떻게 보이는지 확인하기 위한 예시 내용.</summary>
        private static void ShowUiPreview()
        {
            var hud = Object.FindFirstObjectByType<HUD>();
            hud.SetOpponent("플레이어 2 (47세, 가정주부)");
            hud.SetHandInfo(3, Seat.Player);
            hud.SetCounts(4, 3, 4, 5, 2);
            hud.ShowAction("상대: 레이즈 (총알 1발)");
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

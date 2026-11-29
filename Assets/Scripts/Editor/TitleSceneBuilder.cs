using System.IO;
using LastGamble.Presentation;
using LastGamble.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static LastGamble.EditorTools.BuildUtil;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// Title 씬 자동 구성: 어둠 속 촛불 하나가 놓인 테이블 귀퉁이 + 제목 + 시작/종료 버튼.
    /// 메뉴 Tools > Last Gamble > Build Title Scene.
    /// </summary>
    public static class TitleSceneBuilder
    {
        public const string ScenePath = BuildSettingsUtil.TitleScenePath;

        [MenuItem("Tools/Last Gamble/Build Title Scene", priority = 2)]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Title 씬 다시 만들기", ScenePath + "를 새로 만들어 덮어씁니다.", "만들기", "취소"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
            EditorUtility.DisplayDialog("완료", "Title 씬을 만들었습니다.\n" + ScenePath, "확인");
        }

        public static void Build()
        {
            GameArt art = GameArtBuilder.Build();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameSceneBuilder.ConfigureRenderSettings();
            RenderSettings.ambientLight = new Color(0.02f, 0.018f, 0.018f);

            // 테이블 귀퉁이와 촛불 하나
            Transform environment = Empty("Environment", null, Vector3.zero).transform;
            Prim(PrimitiveType.Cube, "Table", environment, new Vector3(0.1f, 0.74f, 0.1f), new Vector3(1.2f, 0.05f, 0.8f), art.Wood);
            Prim(PrimitiveType.Cube, "Cloth", environment, new Vector3(0.1f, 0.7655f, 0.1f), new Vector3(1.1f, 0.004f, 0.7f), art.Cloth);
            Transform candle = Empty("Candle", environment, new Vector3(-0.12f, GameSceneBuilder.TableSurfaceY, 0.05f)).transform;
            Prim(PrimitiveType.Cylinder, "Body", candle, new Vector3(0f, 0.05f, 0f), new Vector3(0.032f, 0.05f, 0.032f), art.Wax);
            GameObject flame = Prim(PrimitiveType.Sphere, "Flame", candle, new Vector3(0f, 0.12f, 0f), new Vector3(0.016f, 0.032f, 0.016f), art.Flame);
            flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cube, "Deck", environment, new Vector3(0.12f, GameSceneBuilder.TableSurfaceY + 0.012f, -0.02f), new Vector3(0.09f, 0.024f, 0.126f), art.Robe, new Vector3(0f, 18f, 0f));

            GameObject glow = Empty("CandleLight", environment, new Vector3(-0.12f, 0.92f, 0.02f));
            Light light = AddLight(glow, LightType.Point, new Color(1f, 0.66f, 0.36f), 0.3f, 1.3f, LightShadows.Soft);
            light.shadowStrength = 0.8f;
            glow.AddComponent<LampFlicker>();

            GameObject cameraGo = Empty("Camera", null, new Vector3(0.05f, 1.02f, -0.62f));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.fieldOfView = 48f;
            camera.nearClipPlane = 0.03f;
            cameraGo.transform.LookAt(new Vector3(0.05f, 0.8f, 0.05f));
            cameraGo.AddComponent<AudioListener>();

            // UI
            var canvasGo = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<KoreanFontApplier>();
            Transform ui = canvasGo.transform;

            Text title = Label("Title", ui, "Last Gamble", 110, TextAnchor.MiddleCenter, new Color(0.93f, 0.84f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1400f, 160f));
            title.fontStyle = FontStyle.Bold;
            Button start = Button("Start", ui, "시작", new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(320f, 76f), out _, 32);
            Button quit = Button("Quit", ui, "종료", new Vector2(0.5f, 0.5f), new Vector2(0f, -270f), new Vector2(320f, 76f), out _, 32);
            Label("Hint", ui, "마우스로 진행 · ESC 일시정지", 22, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(900f, 34f));

            Image fadeImage = StretchPanel("Fader", ui, Color.black);
            var fadeGroup = fadeImage.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            var fader = fadeImage.gameObject.AddComponent<ScreenFader>();
            Wire(fader, "image", fadeImage);
            Wire(fader, "group", fadeGroup);

            var titleScreen = canvasGo.AddComponent<TitleScreen>();
            Wire(titleScreen, "startButton", start);
            Wire(titleScreen, "quitButton", quit);
            Wire(titleScreen, "fader", fader);

            SetLayerRecursively(canvasGo, LayerMask.NameToLayer("UI"));
            GameSceneBuilder.BuildEventSystem();

            // 타이틀: 낮은 드론만 (심전도 소리 없음)
            var audio = Empty("Audio", null, Vector3.zero).AddComponent<AudioDirector>();
            SetBool(audio, "ecgEnabled", false);
            SetFloat(audio, "droneVolume", 0.16f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildSettingsUtil.EnsureScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[TitleSceneBuilder] " + ScenePath + " 생성 완료");
        }
    }
}

using System.IO;
using LastGamble.Data;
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
            CharacterModelBuilder.ResetCache();
            GameArt art = GameArtBuilder.Build();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameSceneBuilder.ConfigureRenderSettings();
            RenderSettings.ambientLight = new Color(0.02f, 0.018f, 0.018f);

            Transform environment = Empty("Environment", null, Vector3.zero).transform;
            Prim(PrimitiveType.Plane, "Floor", environment, Vector3.zero, new Vector3(2f, 1f, 2f), art.Floor);
            GameSceneBuilder.BuildTable(environment, art);
            Transform candle = Empty("Candle", environment, new Vector3(-0.12f, GameSceneBuilder.TableSurfaceY, -0.2f)).transform;
            GameObject candleModel = InstantiateOverride("Candle", candle);
            if (candleModel != null)
            {
                candle.localScale = Vector3.one * 1.25f;
                GameObject flameModel = InstantiateOverride("CandleFlame", candle);
                flameModel.transform.localPosition = new Vector3(0f, 0.096f, 0f);
            }
            else
            {
                Prim(PrimitiveType.Cylinder, "Body", candle, new Vector3(0f, 0.05f, 0f), new Vector3(0.032f, 0.05f, 0.032f), art.Wax);
                GameObject flame = Prim(PrimitiveType.Sphere, "Flame", candle, new Vector3(0f, 0.12f, 0f), new Vector3(0.016f, 0.032f, 0.016f), art.Flame);
                flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Prim(PrimitiveType.Cube, "Deck", environment, new Vector3(0.12f, GameSceneBuilder.TableSurfaceY + 0.012f, -0.27f), new Vector3(0.1f, 0.024f, 0.14f), art.Robe, new Vector3(0f, 18f, 0f));

            GameObject glow = Empty("CandleLight", environment, new Vector3(-0.12f, 0.92f, -0.23f));
            Light light = AddLight(glow, LightType.Point, new Color(1f, 0.66f, 0.36f), 0.3f, 1.3f, LightShadows.Soft);
            light.shadowStrength = 0.8f;
            glow.AddComponent<LampFlicker>();

            GameObject cameraGo = Empty("Camera", null, new Vector3(0.05f, 1.02f, -0.88f));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.fieldOfView = 48f;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 20f;
            cameraGo.transform.LookAt(new Vector3(0.05f, 0.8f, -0.2f));
            cameraGo.AddComponent<AudioListener>();
            LastGambleArtSetup.AddPostProcessing(camera);

            var audio = Empty("Audio", null, Vector3.zero).AddComponent<AudioDirector>();
            SetBool(audio, "ecgEnabled", false);
            SetFloat(audio, "droneVolume", 0.16f);


            var canvasGo = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<KoreanFontApplier>();
            Transform ui = canvasGo.transform;

            RectTransform menu = Stretch("Menu", ui);
            Text title = Label("Title", menu, "Last Gamble", 110, TextAnchor.MiddleCenter, new Color(0.93f, 0.84f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(0f, 290f), new Vector2(1400f, 160f));
            title.fontStyle = FontStyle.Bold;
            string[] labels = { "시작", "게임 설명", "설정", "종료" };
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                buttons[i] = Button("Menu" + i, menu, labels[i], new Vector2(0.5f, 0.5f), new Vector2(0f, -10f - i * 86f), new Vector2(340f, 70f), out _, 32);
            }

            Label("Hint", menu, "마우스로 진행 · ESC 일시정지", 22, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(900f, 34f));

            TextAsset guideText = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Story/Guide.txt");
            var cardArt = AssetDatabase.LoadAssetAtPath<CardArt>(LastGambleArtSetup.CardArtPath)
                ?? AssetDatabase.LoadAssetAtPath<CardArt>(GameArtBuilder.DataDir + "/CardArt.asset");
            GuidePanel guide = MenuPanelBuilder.BuildGuidePanel(ui, guideText, cardArt);
            SettingsPanel settings = MenuPanelBuilder.BuildSettingsPanel(ui, audio);

            Image fadeImage = StretchPanel("Fader", ui, Color.black);
            var fadeGroup = fadeImage.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            var fader = fadeImage.gameObject.AddComponent<ScreenFader>();
            Wire(fader, "image", fadeImage);
            Wire(fader, "group", fadeGroup);

            var titleScreen = canvasGo.AddComponent<TitleScreen>();
            Wire(titleScreen, "startButton", buttons[0]);
            Wire(titleScreen, "guideButton", buttons[1]);
            Wire(titleScreen, "settingsButton", buttons[2]);
            Wire(titleScreen, "quitButton", buttons[3]);
            Wire(titleScreen, "menuRoot", menu.gameObject);
            Wire(titleScreen, "fader", fader);
            Wire(titleScreen, "guidePanel", guide);
            Wire(titleScreen, "settingsPanel", settings);

            SetLayerRecursively(canvasGo, LayerMask.NameToLayer("UI"));
            GameSceneBuilder.BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildSettingsUtil.EnsureScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[TitleSceneBuilder] " + ScenePath + " 생성 완료");
        }
    }
}

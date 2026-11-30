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
    /// <summary>
    /// Title 씬 자동 구성: 어둠 속 촛불 하나가 놓인 포커 테이블 귀퉁이 + 제목 + 메뉴
    /// (시작 / 게임 설명 / 캐릭터 소개 / 설정 / 종료 — 플레이테스트 피드백으로 추가).
    /// 캐릭터 소개용 인물 모델은 화면 밖 어두운 "사진관"에 앉혀 두고 카메라로 찍어 보여 준다.
    /// 메뉴 Tools > Last Gamble > Build Title Scene.
    /// </summary>
    public static class TitleSceneBuilder
    {
        public const string ScenePath = BuildSettingsUtil.TitleScenePath;

        /// <summary>캐릭터 소개 사진관 위치 (타이틀 카메라에서 보이지 않는 먼 곳).</summary>
        private static readonly Vector3 StudioPosition = new Vector3(40f, 0f, 0f);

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

            // 포커 테이블 귀퉁이와 촛불 하나
            Transform environment = Empty("Environment", null, Vector3.zero).transform;
            Prim(PrimitiveType.Plane, "Floor", environment, Vector3.zero, new Vector3(2f, 1f, 2f), art.Floor);
            GameSceneBuilder.BuildTable(environment, art);
            Transform candle = Empty("Candle", environment, new Vector3(-0.12f, GameSceneBuilder.TableSurfaceY, -0.2f)).transform;
            GameObject candleModel = InstantiateOverride("Candle", candle);
            if (candleModel != null)
            {
                // 최종 에셋 촛불 (본체 + 따로 둔 불꽃, DEVLOG 19). 타이틀에서는 조금 크게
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

            // 타이틀: 낮은 드론만 (심전도 소리 없음)
            var audio = Empty("Audio", null, Vector3.zero).AddComponent<AudioDirector>();
            SetBool(audio, "ecgEnabled", false);
            SetFloat(audio, "droneVolume", 0.16f);

            PortraitStudio studio = BuildPortraitStudio(art);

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

            RectTransform menu = Stretch("Menu", ui);
            Text title = Label("Title", menu, "Last Gamble", 110, TextAnchor.MiddleCenter, new Color(0.93f, 0.84f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(0f, 290f), new Vector2(1400f, 160f));
            title.fontStyle = FontStyle.Bold;
            string[] labels = { "시작", "게임 설명", "캐릭터 소개", "설정", "종료" };
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                buttons[i] = Button("Menu" + i, menu, labels[i], new Vector2(0.5f, 0.5f), new Vector2(0f, -10f - i * 86f), new Vector2(340f, 70f), out _, 32);
            }

            Label("Hint", menu, "마우스로 진행 · ESC 일시정지", 22, TextAnchor.MiddleCenter, DimTextColor, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(900f, 34f));

            TextAsset guideText = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Story/Guide.txt");
            GuidePanel guide = MenuPanelBuilder.BuildGuidePanel(ui, guideText);
            SettingsPanel settings = MenuPanelBuilder.BuildSettingsPanel(ui, audio);
            ProfileUI profiles = MenuPanelBuilder.BuildProfilePanel(ui, studio, out RawImage portrait);
            Wire(studio, "output", portrait);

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
            Wire(titleScreen, "profilesButton", buttons[2]);
            Wire(titleScreen, "settingsButton", buttons[3]);
            Wire(titleScreen, "quitButton", buttons[4]);
            Wire(titleScreen, "menuRoot", menu.gameObject);
            Wire(titleScreen, "fader", fader);
            Wire(titleScreen, "guidePanel", guide);
            Wire(titleScreen, "settingsPanel", settings);
            Wire(titleScreen, "profileUI", profiles);
            WireArray(titleScreen, "profiles", GameSceneBuilder.BuildProfiles());

            SetLayerRecursively(canvasGo, LayerMask.NameToLayer("UI"));
            GameSceneBuilder.BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildSettingsUtil.EnsureScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[TitleSceneBuilder] " + ScenePath + " 생성 완료");
        }

        /// <summary>캐릭터 소개 사진관: 의자에 앉은 인물 5명(한 번에 한 명만 켠다) + 조명 + 사진 카메라.</summary>
        private static PortraitStudio BuildPortraitStudio(GameArt art)
        {
            Transform studio = Empty("PortraitStudio", null, StudioPosition).transform;
            Prim(PrimitiveType.Plane, "Floor", studio, Vector3.zero, new Vector3(0.4f, 1f, 0.4f), art.Floor);
            var kinds = new[] { CharacterKind.Protagonist, CharacterKind.Player2, CharacterKind.Player3, CharacterKind.Player4, CharacterKind.Reaper };
            var ids = new[] { CharacterId.Protagonist, CharacterId.Player2, CharacterId.Player3, CharacterId.Player4, CharacterId.Reaper };
            var models = new Object[kinds.Length];
            // 최종 에셋 인물 (주인공은 무릎에 손을 둔 타이틀용 착석 모델, 상대는 대전용 착석 모델, DEVLOG 19). 없으면 코드로 만든 인물
            var prefabs = new[] { "Protagonist_Title", "Opponent_Player2", "Opponent_Player3", "Opponent_Player4", "Opponent_Reaper" };
            for (int i = 0; i < kinds.Length; i++)
            {
                GameObject model;
                if (LastGambleArtSetup.LoadPrefab(prefabs[i]) != null)
                {
                    model = Empty(kinds[i].ToString(), studio, Vector3.zero);
                    GameSceneBuilder.BuildChair(model.transform, art);
                    InstantiateOverride(prefabs[i], model.transform);
                }
                else
                {
                    model = CharacterModelBuilder.BuildSeated(kinds[i], kinds[i].ToString(), studio, art, true);
                }

                model.SetActive(false);
                models[i] = model;
            }

            GameObject keyGo = Empty("KeyLight", studio, new Vector3(0.45f, 2.0f, 1.15f));
            keyGo.transform.LookAt(studio.position + new Vector3(0f, 1.2f, 0f));
            Light key = AddLight(keyGo, LightType.Spot, new Color(1f, 0.82f, 0.64f), 2.4f, 3.2f, LightShadows.Soft);
            key.spotAngle = 55f;
            key.innerSpotAngle = 30f;
            GameObject rimGo = Empty("RimLight", studio, new Vector3(-0.45f, 1.75f, -0.45f));
            Light rim = AddLight(rimGo, LightType.Point, new Color(0.75f, 0.24f, 0.2f), 0.6f, 1.6f, LightShadows.None);

            GameObject cameraGo = Empty("PortraitCamera", studio, new Vector3(0.06f, 1.28f, 1.42f));
            cameraGo.transform.LookAt(studio.position + new Vector3(0f, 1.15f, 0f));
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.025f, 0.025f);
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 6f;
            camera.depth = -20f;

            var portrait = studio.gameObject.AddComponent<PortraitStudio>();
            Wire(portrait, "portraitCamera", camera);
            Wire(portrait, "keyLight", key);
            Wire(portrait, "rimLight", rim);
            WireArray(portrait, "models", models);
            var so = new SerializedObject(portrait);
            SerializedProperty idsProp = so.FindProperty("ids");
            idsProp.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                idsProp.GetArrayElementAtIndex(i).enumValueIndex = (int)ids[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return portrait;
        }
    }
}

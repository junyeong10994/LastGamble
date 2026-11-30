using System.IO;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Game;
using LastGamble.Presentation;
using LastGamble.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static LastGamble.EditorTools.BuildUtil;

namespace LastGamble.EditorTools
{
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        public const string LightingPath = "Assets/Settings/GameLighting.lighting";

        public const float TableSurfaceY = 0.768f;

        [MenuItem("Tools/Last Gamble/Build Game Scene", priority = 1)]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Game 씬 다시 만들기", ScenePath + "를 새로 만들어 덮어씁니다.\n씬을 직접 고친 내용은 사라집니다.", "만들기", "취소"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
            EditorUtility.DisplayDialog("완료", "Game 씬을 만들었습니다.\n" + ScenePath, "확인");
        }

        public static void BuildFromCommandLine()
        {
            Build();
        }

        public static void Build()
        {
            CharacterModelBuilder.ResetCache();
            GameArt art = GameArtBuilder.Build();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureRenderSettings();

            var refs = new SceneRefs();
            BuildEnvironment(art, refs);
            BuildCharacters(art, refs);
            BuildLayout(refs);
            BuildCamera(refs);
            BuildEndingStage(art, refs);
            BuildUI(refs);
            BuildEventSystem();
            BuildTableView(art, refs);
            BuildSystems(refs);

            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildSettingsUtil.EnsureScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneBuilder] " + ScenePath + " 생성 완료");
        }


        internal static void ConfigureRenderSettings()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.03f, 0.03f);
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.3f;
            RenderSettings.fogColor = Color.black;

            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (lighting == null)
            {
                lighting = new LightingSettings { name = "GameLighting" };
                AssetDatabase.CreateAsset(lighting, LightingPath);
            }

            lighting.bakedGI = false;
            lighting.realtimeGI = false;
            Lightmapping.lightingSettings = lighting;
        }


        public const float LampShadeBottomY = 1.46f;

        private static void BuildEnvironment(GameArt art, SceneRefs refs)
        {
            Transform environment = Empty("Environment", null, Vector3.zero).transform;
            Prim(PrimitiveType.Plane, "Floor", environment, Vector3.zero, new Vector3(2f, 1f, 2f), art.Floor);

            BuildTable(environment, art);

            Light spotLight = TableModelBuilder.BuildLamp(environment, art, new Vector3(0f, 0f, -0.1f), LampShadeBottomY, out GameObject lampRoot);
            ApplyLampModel(lampRoot);
            spotLight.gameObject.AddComponent<LampFlicker>();
            refs.Lamp = spotLight;

            GameObject bounce = Empty("BounceLight", environment, new Vector3(0f, 1.2f, 0.15f));
            AddLight(bounce, LightType.Point, new Color(1f, 0.85f, 0.7f), 0.38f, 2.6f, LightShadows.None);

            refs.PlayerGlow = Glow("PlayerCandleGlow", environment, new Vector3(-0.44f, 0.95f, -0.38f), 1.0f);
            refs.OpponentGlow = Glow("OpponentCandleGlow", environment, new Vector3(0.44f, 0.98f, 0.4f), 1.4f);
            refs.PotGlow = Glow("PotCandleGlow", environment, new Vector3(-0.24f, 0.92f, 0f), 0.8f);
        }

        internal static void BuildTable(Transform environment, GameArt art)
        {
            GameObject table = InstantiateOverride("CasinoTable", environment);
            if (table != null)
            {
                table.name = "Table";
                return;
            }

            TableModelBuilder.Build(environment, art, TableSurfaceY);
        }

        internal static void ApplyLampModel(GameObject lampRoot)
        {
            GameObject model = InstantiateOverride("CeilingLamp", lampRoot.transform);
            if (model == null)
            {
                return;
            }

            model.transform.localPosition = Vector3.zero;
            foreach (string part in new[] { "Cord", "Shade", "ShadeInner", "Bulb" })
            {
                Transform old = lampRoot.transform.Find(part);
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }
            }
        }

        internal static void BuildChair(Transform parent, GameArt art)
        {
            GameObject chair = InstantiateOverride("WoodenChair", parent);
            if (chair != null)
            {
                chair.name = "Chair";
                chair.transform.localPosition = Vector3.zero;
                return;
            }

            CharacterModelBuilder.BuildChair(parent, art);
        }

        private static Light Glow(string name, Transform parent, Vector3 position, float range)
        {
            GameObject go = Empty(name, parent, position);
            return AddLight(go, LightType.Point, new Color(1f, 0.7f, 0.42f), 0.15f, range, LightShadows.None);
        }


        private static void BuildCharacters(GameArt art, SceneRefs refs)
        {
            Transform characters = Empty("Characters", null, Vector3.zero).transform;

            Transform seat = Empty("OpponentSeat", characters, new Vector3(0f, 0f, OpponentSeatZ), new Vector3(0f, 180f, 0f)).transform;
            BuildChair(seat, art);
            var view = seat.gameObject.AddComponent<OpponentView>();
            GameObject player2 = InstantiateOverride("Opponent_Player2", seat) ?? CharacterModelBuilder.BuildSeated(CharacterKind.Player2, "Player2", seat, art, false);
            GameObject player3 = InstantiateOverride("Opponent_Player3", seat) ?? CharacterModelBuilder.BuildSeated(CharacterKind.Player3, "Player3", seat, art, false);
            GameObject player4 = InstantiateOverride("Opponent_Player4", seat) ?? CharacterModelBuilder.BuildSeated(CharacterKind.Player4, "Player4", seat, art, false);
            GameObject reaper = InstantiateOverride("Opponent_Reaper", seat) ?? CharacterModelBuilder.BuildSeated(CharacterKind.Reaper, "Reaper", seat, art, false);
            Wire(view, "player2", player2);
            Wire(view, "player3", player3);
            Wire(view, "player4", player4);
            Wire(view, "reaper", reaper);
            player3.SetActive(false);
            player4.SetActive(false);
            reaper.SetActive(false);
            refs.Opponent = view;

            Vector3 toTable = new Vector3(0f, 0f, 0.05f) - DealerPosition;
            float yaw = Mathf.Atan2(toTable.x, toTable.z) * Mathf.Rad2Deg;
            Transform dealer = Empty("Dealer", characters, DealerPosition, new Vector3(0f, yaw, 0f)).transform;
            GameObject dealerModel = InstantiateOverride("Dealer", dealer) ?? CharacterModelBuilder.BuildReaperDealer("Model", dealer, art);
            var dealerView = dealer.gameObject.AddComponent<DealerView>();
            Wire(dealerView, "model", dealerModel);
            refs.Dealer = dealerView;
            refs.DeckAnchor = Empty("DeckAnchor", dealer, new Vector3(0f, 1.0f, 0.36f)).transform;
            Prim(PrimitiveType.Cube, "DeckStack", dealerModel.transform, new Vector3(0f, 0.985f, 0.36f), new Vector3(0.1f, 0.025f, 0.14f), art.Robe);

            GameObject rim = Empty("DealerRimLight", dealerModel.transform, new Vector3(0.3f, 1.95f, -0.5f));
            AddLight(rim, LightType.Point, new Color(0.6f, 0.24f, 0.22f), LastGambleArtSetup.LoadPrefab("Dealer") != null ? 0.85f : 0.45f, 1.5f, LightShadows.None);

            refs.ReaperDeckAnchor = Empty("ReaperDeckAnchor", characters, new Vector3(-0.27f, TableSurfaceY + 0.014f, 0.4f), new Vector3(0f, 196f, 0f)).transform;
            refs.ReaperDeckVisual = Prim(PrimitiveType.Cube, "ReaperDeck", refs.ReaperDeckAnchor, new Vector3(0f, -0.002f, 0f), new Vector3(0.1f, 0.024f, 0.14f), art.Robe);
            refs.ReaperDeckVisual.SetActive(false);
        }

        public const float OpponentSeatZ = 1.0f;

        public static readonly Vector3 DealerPosition = new Vector3(-0.98f, 0f, 0.95f);


        private static void BuildLayout(SceneRefs refs)
        {
            float y = TableSurfaceY;
            Transform root = Empty("TableLayout", null, Vector3.zero).transform;
            var layout = root.gameObject.AddComponent<TableLayout>();
            Transform community = Empty("Community", root, new Vector3(0f, y, 0f)).transform;
            Transform pot = Empty("Pot", root, new Vector3(-0.25f, y, 0f)).transform;
            Transform playerCard0 = Empty("PlayerCard0", root, new Vector3(-0.066f, y, -0.29f), new Vector3(0f, -4f, 0f)).transform;
            Transform playerCard1 = Empty("PlayerCard1", root, new Vector3(0.066f, y, -0.29f), new Vector3(0f, 4f, 0f)).transform;
            Transform opponentCard0 = Empty("OpponentCard0", root, new Vector3(0.066f, y, 0.29f), new Vector3(0f, 4f, 0f)).transform;
            Transform opponentCard1 = Empty("OpponentCard1", root, new Vector3(-0.066f, y, 0.29f), new Vector3(0f, -4f, 0f)).transform;
            Transform playerDraw = Empty("PlayerDraw", root, new Vector3(0f, y, -0.13f)).transform;
            Transform opponentDraw = Empty("OpponentDraw", root, new Vector3(0f, y, 0.13f)).transform;

            Transform playerCandles = Empty("PlayerCandles", root, new Vector3(-0.44f, y, -0.3f)).transform;
            Transform opponentCandles = Empty("OpponentCandles", root, new Vector3(0.44f, y, 0.3f), new Vector3(0f, 180f, 0f)).transform;

            Wire(layout, "deck", refs.DeckAnchor);
            Wire(layout, "reaperDeck", refs.ReaperDeckAnchor);
            Wire(layout, "reaperDeckVisual", refs.ReaperDeckVisual);
            Wire(layout, "community", community);
            Wire(layout, "pot", pot);
            WireArray(layout, "playerCards", playerCard0, playerCard1);
            WireArray(layout, "opponentCards", opponentCard0, opponentCard1);
            Wire(layout, "playerDraw", playerDraw);
            Wire(layout, "opponentDraw", opponentDraw);
            Wire(layout, "playerCandles", playerCandles);
            Wire(layout, "opponentCandles", opponentCandles);
            SetFloat(layout, "candleSpacing", 0.045f);
            SetFloat(layout, "candleRowSpacing", 0.055f);

            Wire(layout, "playerItems", Empty("PlayerItems", root, new Vector3(0.3f, y, -0.3f)).transform);
            Wire(layout, "opponentItems", Empty("OpponentItems", root, new Vector3(-0.3f, y, 0.3f), new Vector3(0f, 180f, 0f)).transform);

            Wire(layout, "playerBullets", Empty("PlayerBullets", root, new Vector3(0.15f, y, -0.24f)).transform);
            Wire(layout, "opponentBullets", Empty("OpponentBullets", root, new Vector3(-0.15f, y, 0.24f), new Vector3(0f, 180f, 0f)).transform);

            Wire(layout, "revolverRest", Empty("RevolverRest", root, new Vector3(0.21f, y + 0.026f, 0.04f), new Vector3(0f, -90f, 90f)).transform);
            Wire(layout, "playerAim", Empty("PlayerAim", root, PlayerAimPosition).transform);
            Wire(layout, "opponentAim", Empty("OpponentAim", root, OpponentAimPosition).transform);
            Wire(layout, "opponentHead", Empty("OpponentHead", root, OpponentHeadPosition).transform);
            refs.Layout = layout;
        }

        public static readonly Vector3 PlayerAimPosition = new Vector3(0.13f, 1.04f, -0.47f);

        public static readonly Vector3 OpponentAimPosition = new Vector3(0.1f, 1.06f, 0.5f);

        public static readonly Vector3 OpponentHeadPosition = new Vector3(0f, 1.33f, 0.92f);


        public static readonly Vector3 CameraPosition = new Vector3(0f, 1.17f, -0.98f);
        public static readonly Vector3 CameraLookAt = new Vector3(0f, 0.95f, 0.42f);
        public const float CameraFieldOfView = 60f;

        private static void BuildCamera(SceneRefs refs)
        {
            GameObject go = Empty("PlayerCamera", null, CameraPosition);
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.fieldOfView = CameraFieldOfView;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 25f;
            go.transform.LookAt(CameraLookAt);
            go.AddComponent<AudioListener>();
            LastGambleArtSetup.AddPostProcessing(camera);
            var director = go.AddComponent<CameraDirector>();
            Wire(director, "lamp", refs.Lamp);
            Wire(director, "lampFlicker", refs.Lamp.GetComponent<LampFlicker>());
            refs.Camera = camera;
            refs.Director = director;
        }

        private static void BuildEndingStage(GameArt art, SceneRefs refs)
        {
            Transform stage = Empty("EndingStage", null, new Vector3(0f, 0f, 60f)).transform;
            Prim(PrimitiveType.Plane, "Ground", stage, new Vector3(0f, 0f, 2f), new Vector3(0.4f, 1f, 1.4f), art.Floor);
            Prim(PrimitiveType.Cube, "WallL", stage, new Vector3(-1.5f, 1.5f, 2f), new Vector3(0.1f, 3f, 14f), art.DarkWood);
            Prim(PrimitiveType.Cube, "WallR", stage, new Vector3(1.5f, 1.5f, 2f), new Vector3(0.1f, 3f, 14f), art.DarkWood);
            Prim(PrimitiveType.Cube, "BackL", stage, new Vector3(-0.95f, 1.5f, 5.5f), new Vector3(1.1f, 3f, 0.1f), art.DarkWood);
            Prim(PrimitiveType.Cube, "BackR", stage, new Vector3(0.95f, 1.5f, 5.5f), new Vector3(1.1f, 3f, 0.1f), art.DarkWood);
            Prim(PrimitiveType.Cube, "BackTop", stage, new Vector3(0f, 2.65f, 5.5f), new Vector3(0.8f, 0.7f, 0.1f), art.DarkWood);
            Prim(PrimitiveType.Quad, "DoorLight", stage, new Vector3(0f, 1.15f, 5.53f), new Vector3(0.8f, 2.3f, 1f), art.Bulb);
            GameObject doorGlow = Empty("DoorGlow", stage, new Vector3(0f, 1.4f, 4.9f));
            AddLight(doorGlow, LightType.Point, new Color(1f, 0.72f, 0.45f), 2.2f, 6f, LightShadows.Soft);

            GameObject walker = InstantiateOverride("Protagonist_Ending", stage) ?? CharacterModelBuilder.BuildWalkingProtagonist("Protagonist", stage, art);
            walker.name = "Protagonist";
            walker.transform.localPosition = new Vector3(0.1f, 0f, 2.6f);

            Transform anchor = Empty("EndingCamera", stage, new Vector3(0f, 1.45f, -1.3f)).transform;
            anchor.LookAt(stage.position + new Vector3(0f, 1.25f, 4f));
            refs.EndingAnchor = anchor;
        }


        private static void BuildUI(SceneRefs refs)
        {
            var canvasGo = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<KoreanFontApplier>();
            Transform ui = canvasGo.transform;
            refs.Canvas = canvas;

            RectTransform lowResRect = Stretch("LowResView", ui);
            var lowResImage = lowResRect.gameObject.AddComponent<RawImage>();
            lowResImage.raycastTarget = false;
            lowResImage.enabled = false;
            GameObject screenCameraGo = Empty("ScreenCamera", null, Vector3.zero);
            var screenCamera = screenCameraGo.AddComponent<Camera>();
            screenCamera.clearFlags = CameraClearFlags.SolidColor;
            screenCamera.backgroundColor = Color.black;
            screenCamera.cullingMask = 1 << LayerMask.NameToLayer("UI");
            screenCamera.depth = -10f;
            var lowRes = refs.Camera.gameObject.AddComponent<LowResCamera>();
            Wire(lowRes, "output", lowResImage);
            Wire(lowRes, "outputCamera", screenCamera);

            RectTransform hudRect = Stretch("HUD", ui);
            var hud = hudRect.gameObject.AddComponent<HUD>();
            Wire(hud, "root", hudRect.gameObject);
            Wire(hud, "opponentText", Label("Opponent", hudRect, string.Empty, 28, TextAnchor.UpperLeft, TextColor, new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(1000f, 40f)));
            Wire(hud, "handInfoText", Label("HandInfo", hudRect, string.Empty, 22, TextAnchor.UpperLeft, DimTextColor, new Vector2(0f, 1f), new Vector2(36f, -72f), new Vector2(1000f, 34f)));
            Wire(hud, "potText", Label("Pot", hudRect, string.Empty, 28, TextAnchor.UpperRight, AccentColor, new Vector2(1f, 1f), new Vector2(-36f, -30f), new Vector2(700f, 40f)));
            Wire(hud, "candleText", Label("Candles", hudRect, string.Empty, 22, TextAnchor.UpperRight, DimTextColor, new Vector2(1f, 1f), new Vector2(-36f, -72f), new Vector2(700f, 34f)));
            Wire(hud, "playerHandText", Label("PlayerHand", hudRect, string.Empty, 27, TextAnchor.UpperLeft, AccentColor, new Vector2(0f, 1f), new Vector2(36f, -110f), new Vector2(500f, 40f)));
            Wire(hud, "resultText", Label("Result", hudRect, string.Empty, 30, TextAnchor.UpperRight, AccentColor, new Vector2(1f, 0.5f), new Vector2(-40f, 190f), new Vector2(640f, 200f)));
            Wire(hud, "noteText", Label("Note", hudRect, string.Empty, 24, TextAnchor.UpperRight, new Color(0.95f, 0.6f, 0.45f), new Vector2(1f, 0.5f), new Vector2(-40f, -20f), new Vector2(640f, 120f)));
            refs.Hud = hud;

            RectTransform bettingRoot = Stretch("Betting", ui);
            var betting = bettingRoot.gameObject.AddComponent<BettingUI>();
            RectTransform panel = Rect("Panel", bettingRoot, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(900f, 160f));
            Text prompt = Label("Prompt", panel, "당신의 차례", 26, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(1200f, 36f));
            Button checkCall = Button("CheckCall", panel, "체크", new Vector2(0.5f, 0f), new Vector2(-295f, 10f), new Vector2(275f, 88f), out Text checkCallLabel, 26);
            Button raise = Button("Raise", panel, "레이즈 (총알 1발)", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(275f, 88f), out Text raiseLabel, 26);
            Button fold = Button("Fold", panel, "포기", new Vector2(0.5f, 0f), new Vector2(295f, 10f), new Vector2(275f, 88f), out Text foldLabel, 26);
            Wire(betting, "panel", panel.gameObject);
            Wire(betting, "checkCallButton", checkCall);
            Wire(betting, "raiseButton", raise);
            Wire(betting, "foldButton", fold);
            Wire(betting, "checkCallLabel", checkCallLabel);
            Wire(betting, "raiseLabel", raiseLabel);
            Wire(betting, "foldLabel", foldLabel);
            Wire(betting, "promptText", prompt);

            Button item0 = Button("Item0", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 206f), new Vector2(300f, 74f), out Text item0Label, 26);
            Button item1 = Button("Item1", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 120f), new Vector2(300f, 74f), out Text item1Label, 26);
            Button item2 = Button("Item2", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 34f), new Vector2(300f, 74f), out Text item2Label, 26);
            WireArray(betting, "itemButtons", item0, item1, item2);
            WireArray(betting, "itemLabels", item0Label, item1Label, item2Label);
            refs.Betting = betting;

            RectTransform swapRoot = Stretch("ItemSwap", ui);
            var swap = swapRoot.gameObject.AddComponent<ItemSwapUI>();
            RectTransform swapPanel = Rect("Panel", swapRoot, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(900f, 150f));
            Text swapPrompt = Label("Prompt", swapPanel, string.Empty, 26, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(1200f, 36f));
            var swapButtons = new Object[3];
            var swapLabels = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                swapButtons[i] = Button("Choice" + i, swapPanel, "선택", new Vector2(0.5f, 0f), new Vector2((i - 1) * 290f, 10f), new Vector2(270f, 72f), out Text swapLabel, 26);
                swapLabels[i] = swapLabel;
            }

            Wire(swap, "panel", swapPanel.gameObject);
            Wire(swap, "promptText", swapPrompt);
            WireArray(swap, "buttons", swapButtons);
            WireArray(swap, "labels", swapLabels);
            swapPanel.gameObject.SetActive(false);
            refs.ItemSwap = swap;

            RectTransform fireRoot = Stretch("Fire", ui);
            var fire = fireRoot.gameObject.AddComponent<FireUI>();
            RectTransform firePanel = Rect("Panel", fireRoot, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1000f, 170f));
            Text firePrompt = Label("Prompt", firePanel, string.Empty, 26, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1400f, 36f));
            var loadButtons = new Object[6];
            var loadLabels = new Object[6];
            for (int i = 0; i < 6; i++)
            {
                loadButtons[i] = Button("Load" + (i + 1), firePanel, (i + 1) + "발", new Vector2(0.5f, 0f), new Vector2((i - 2.5f) * 162f, 10f), new Vector2(150f, 106f), out Text loadLabel, 28);
                loadLabels[i] = loadLabel;
            }

            Button stimulant = Button("Stimulant", firePanel, "각성제", new Vector2(1f, 0f), new Vector2(330f, 10f), new Vector2(300f, 106f), out Text stimulantLabel, 24);
            Button decline = Button("Decline", firePanel, "안 쏜다", new Vector2(0.5f, 0f), new Vector2(100f, 10f), new Vector2(150f, 106f), out Text declineLabel, 28);
            decline.gameObject.SetActive(false);
            Wire(fire, "declineButton", decline);
            Wire(fire, "declineLabel", declineLabel);
            Wire(fire, "panel", firePanel.gameObject);
            Wire(fire, "promptText", firePrompt);
            WireArray(fire, "loadButtons", loadButtons);
            WireArray(fire, "loadLabels", loadLabels);
            Wire(fire, "stimulantButton", stimulant);
            Wire(fire, "stimulantLabel", stimulantLabel);
            firePanel.gameObject.SetActive(false);
            refs.Fire = fire;

            Image fadeImage = StretchPanel("Fader", ui, Color.black);
            var fadeGroup = fadeImage.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            var fader = fadeImage.gameObject.AddComponent<ScreenFader>();
            Wire(fader, "image", fadeImage);
            Wire(fader, "group", fadeGroup);
            refs.Fader = fader;

            RectTransform subtitleRect = Rect("Subtitle", ui, new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(1500f, 70f));
            var subtitleGroup = subtitleRect.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.blocksRaycasts = false;
            subtitleGroup.interactable = false;
            Text subtitleText = StretchLabel("Text", subtitleRect, string.Empty, 34, TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 0.8f));
            subtitleText.fontStyle = FontStyle.Italic;
            var subtitle = subtitleRect.gameObject.AddComponent<SubtitleUI>();
            Wire(subtitle, "text", subtitleText);
            Wire(subtitle, "group", subtitleGroup);
            refs.Subtitle = subtitle;

            refs.Choice = BuildChoicePanel(ui);

            BuildPauseMenu(ui, refs);
            SetLayerRecursively(canvasGo, LayerMask.NameToLayer("UI"));
        }

        private static void BuildPauseMenu(Transform ui, SceneRefs refs)
        {
            RectTransform host = Stretch("PauseMenu", ui);
            var menu = host.gameObject.AddComponent<PauseMenu>();
            Image dim = StretchPanel("Root", host, new Color(0f, 0f, 0f, 0.8f));
            Label("Title", dim.transform, "일시정지", 48, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(800f, 70f));
            Button resume = Button("Resume", dim.transform, "계속", new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(320f, 72f), out _);
            Button settings = Button("Settings", dim.transform, "설정", new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(320f, 72f), out _);
            Button title = Button("Title", dim.transform, "타이틀로", new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(320f, 72f), out _);
            Button quit = Button("Quit", dim.transform, "게임 종료", new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(320f, 72f), out _);
            refs.Settings = MenuPanelBuilder.BuildSettingsPanel(ui, null);
            Wire(menu, "root", dim.gameObject);
            Wire(menu, "resumeButton", resume);
            Wire(menu, "settingsButton", settings);
            Wire(menu, "titleButton", title);
            Wire(menu, "quitButton", quit);
            Wire(menu, "settingsPanel", refs.Settings);
            dim.gameObject.SetActive(false);
        }

        internal static ChoicePanel BuildChoicePanel(Transform ui)
        {
            RectTransform host = Stretch("ChoicePanel", ui);
            var panel = host.gameObject.AddComponent<ChoicePanel>();
            Image dim = StretchPanel("Root", host, new Color(0.02f, 0.015f, 0.015f, 0.84f));
            var group = dim.gameObject.AddComponent<CanvasGroup>();
            Text title = Label("Title", dim.transform, string.Empty, 56, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1400f, 90f));
            Text body = Label("Body", dim.transform, string.Empty, 30, TextAnchor.MiddleCenter, TextColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1300f, 220f));
            var buttons = new Object[3];
            var labels = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                buttons[i] = Button("Button" + i, dim.transform, "선택", new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 340f, -170f), new Vector2(300f, 76f), out Text label, 30);
                labels[i] = label;
            }

            Wire(panel, "root", dim.gameObject);
            Wire(panel, "group", group);
            Wire(panel, "titleText", title);
            Wire(panel, "bodyText", body);
            WireArray(panel, "buttons", buttons);
            WireArray(panel, "labels", labels);
            dim.gameObject.SetActive(false);
            return panel;
        }

        internal static void BuildEventSystem()
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }


        private static void BuildTableView(GameArt art, SceneRefs refs)
        {
            refs.Audio = Empty("Audio", null, Vector3.zero).AddComponent<AudioDirector>();
            Wire(refs.Settings, "audioDirector", refs.Audio);
            var tableView = refs.Layout.gameObject.AddComponent<TableView>();
            Wire(tableView, "audioDirector", refs.Audio);
            Wire(tableView, "layout", refs.Layout);
            var cardArt = AssetDatabase.LoadAssetAtPath<CardArt>(LastGambleArtSetup.CardArtPath)
                ?? AssetDatabase.LoadAssetAtPath<CardArt>(GameArtBuilder.DataDir + "/CardArt.asset");
            Wire(tableView, "cardArt", cardArt);
            Wire(tableView, "cardFaceMaterial", art.CardFace);
            Wire(tableView, "cardEdgeMaterial", art.CardEdge);
            Wire(tableView, "waxMaterial", art.Wax);
            Wire(tableView, "flameMaterial", art.Flame);
            Wire(tableView, "litMaterial", art.Lit);
            Wire(tableView, "smokeMaterial", art.Smoke);
            Wire(tableView, "lamp", refs.Lamp.GetComponent<LampFlicker>());
            Wire(tableView, "playerGlow", refs.PlayerGlow);
            Wire(tableView, "opponentGlow", refs.OpponentGlow);
            Wire(tableView, "potGlow", refs.PotGlow);
            refs.Table = tableView;

            var visuals = refs.Layout.gameObject.AddComponent<LastGambleAssetVisuals>();
            Wire(visuals, "lighter", LastGambleArtSetup.LoadPrefab("Lighter"));
            Wire(visuals, "cigarettePack", LastGambleArtSetup.LoadPrefab("CigarettePack"));
            Wire(visuals, "stimulant", LastGambleArtSetup.LoadPrefab("VitaBTonic"));
            Wire(visuals, "ammoToken", LastGambleArtSetup.LoadPrefab("AmmoToken"));
            Wire(visuals, "candle", LastGambleArtSetup.LoadPrefab("Candle"));
            Wire(visuals, "candleFlame", LastGambleArtSetup.LoadPrefab("CandleFlame"));
            Wire(visuals, "revolver", LastGambleArtSetup.LoadPrefab("RevolverVisual"));
        }

        private static void BuildSystems(SceneRefs refs)
        {
            GameObject systems = Empty("GameSystems", null, Vector3.zero);
            systems.AddComponent<LastGamble.Tools.FpsLogger>();

            var match = systems.AddComponent<MatchController>();
            Wire(match, "table", refs.Table);
            Wire(match, "hud", refs.Hud);
            Wire(match, "subtitle", refs.Subtitle);
            Wire(match, "opponentView", refs.Opponent);
            Wire(match, "dealer", refs.Dealer);
            Wire(match, "dealerLines", LoadText(StoryDir + "/DealerLines.txt"));
            Wire(match, "audioDirector", refs.Audio);
            Wire(match, "cameraDirector", refs.Director);
            Wire(match, "fader", refs.Fader);
            refs.Match = match;

            var flow = systems.AddComponent<GameFlowManager>();
            Wire(flow, "matchController", match);
            Wire(flow, "betting", refs.Betting);
            Wire(flow, "itemSwap", refs.ItemSwap);
            Wire(flow, "fireUI", refs.Fire);
            Wire(flow, "ruleConfig", GetOrCreateAsset<RuleConfigAsset>(RuleConfigAsset.AssetPath));
            Wire(flow, "hud", refs.Hud);
            Wire(flow, "subtitle", refs.Subtitle);
            Wire(flow, "fader", refs.Fader);
            Wire(flow, "choicePanel", refs.Choice);
            Wire(flow, "cameraDirector", refs.Director);
            Wire(flow, "endingAnchor", refs.EndingAnchor);
            Wire(flow, "introText", LoadText(StoryDir + "/Intro.txt"));
            Wire(flow, "endingText", LoadText(StoryDir + "/Ending.txt"));
            WireArray(flow, "aiProfiles", BuildAIProfiles());
            Wire(flow, "itemConfig", GetOrCreateAsset<ItemConfigAsset>("Assets/Data/ItemConfig.asset"));
            refs.Flow = flow;
        }

        private static Object[] BuildAIProfiles()
        {
            const string directory = "Assets/Data/AI";
            EnsureFolder(directory);
            var opponents = new[] { OpponentId.Player2, OpponentId.Player3, OpponentId.Player4, OpponentId.Reaper };
            var profiles = new Object[opponents.Length];
            for (int i = 0; i < opponents.Length; i++)
            {
                string path = directory + "/AI_" + opponents[i] + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<AIProfile>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<AIProfile>();
                    profile.ResetToDesignDefaults(opponents[i]);
                    AssetDatabase.CreateAsset(profile, path);
                }

                profiles[i] = profile;
            }

            return profiles;
        }

        private const string StoryDir = "Assets/Data/Story";

        private static TextAsset LoadText(string path)
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (text == null)
            {
                throw new FileNotFoundException("텍스트 데이터가 없다: " + path);
            }

            return text;
        }

        internal sealed class SceneRefs
        {
            public Light Lamp;
            public Light PlayerGlow;
            public Light OpponentGlow;
            public Light PotGlow;
            public OpponentView Opponent;
            public DealerView Dealer;
            public Transform DeckAnchor;
            public Transform ReaperDeckAnchor;
            public GameObject ReaperDeckVisual;
            public TableLayout Layout;
            public Camera Camera;
            public CameraDirector Director;
            public Transform EndingAnchor;
            public Canvas Canvas;
            public HUD Hud;
            public SubtitleUI Subtitle;
            public BettingUI Betting;
            public ItemSwapUI ItemSwap;
            public FireUI Fire;
            public ScreenFader Fader;
            public ChoicePanel Choice;
            public SettingsPanel Settings;
            public TableView Table;
            public AudioDirector Audio;
            public MatchController Match;
            public GameFlowManager Flow;
        }
    }
}

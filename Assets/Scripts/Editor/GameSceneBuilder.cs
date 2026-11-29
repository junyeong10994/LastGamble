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
    /// <summary>
    /// Game 씬 자동 구성 (CLAUDE.md 7장 "에디터 작업 줄이기").
    /// 메뉴 Tools > Last Gamble > Build Game Scene: 테이블, 의자, 상대·사신 임시 모델, 조명, 카메라,
    /// 카드·촛불 배치 지점, UI 캔버스를 만들고 참조를 연결한 뒤 Assets/Scenes/Game.unity로 저장한다.
    /// 씬은 매번 새로 만들어지므로, 씬을 손으로 고친 내용은 다시 빌드하면 사라진다.
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        public const string LightingPath = "Assets/Settings/GameLighting.lighting";

        /// <summary>테이블보 윗면 높이. 카드·촛불은 이 높이에 놓인다.</summary>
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

        /// <summary>명령줄(-executeMethod)용.</summary>
        public static void BuildFromCommandLine()
        {
            Build();
        }

        public static void Build()
        {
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

        // ------------------------------------------------------------------ 조명·안개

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

        // ------------------------------------------------------------------ 환경

        /// <summary>조명 갓 아랫단 높이 (플레이테스트 피드백: 조명을 내려 화면 위쪽에 살짝 보이게. 이전 1.69).</summary>
        public const float LampShadeBottomY = 1.5f;

        private static void BuildEnvironment(GameArt art, SceneRefs refs)
        {
            Transform environment = Empty("Environment", null, Vector3.zero).transform;
            Prim(PrimitiveType.Plane, "Floor", environment, Vector3.zero, new Vector3(2f, 1f, 2f), art.Floor);

            // 타원형 포커 테이블 (참고 사진 느낌, 더 어둡고 칙칙하게)
            TableModelBuilder.Build(environment, art, TableSurfaceY);

            // 테이블 위에 낮게 매달린 조명 하나 (CLAUDE.md 6-2)
            Light spotLight = TableModelBuilder.BuildLamp(environment, art, new Vector3(0f, 0f, 0.02f), LampShadeBottomY, out GameObject _);
            spotLight.gameObject.AddComponent<LampFlicker>();
            refs.Lamp = spotLight;

            // 테이블에서 튀어 오르는 아주 약한 빛 (인물 윤곽이 겨우 보이는 정도)
            GameObject bounce = Empty("BounceLight", environment, new Vector3(0f, 1.2f, 0.15f));
            AddLight(bounce, LightType.Point, new Color(1f, 0.85f, 0.7f), 0.38f, 2.6f, LightShadows.None);

            // 촛불 불빛: 자리별로 하나씩 두고 촛불 수에 따라 밝기를 바꾼다 (아래에서 얼굴을 비춘다)
            refs.PlayerGlow = Glow("PlayerCandleGlow", environment, new Vector3(-0.44f, 0.95f, -0.38f), 1.0f);
            refs.OpponentGlow = Glow("OpponentCandleGlow", environment, new Vector3(0.44f, 0.98f, 0.4f), 1.4f);
            refs.PotGlow = Glow("PotCandleGlow", environment, new Vector3(-0.24f, 0.92f, 0f), 0.8f);
        }

        private static Light Glow(string name, Transform parent, Vector3 position, float range)
        {
            GameObject go = Empty(name, parent, position);
            return AddLight(go, LightType.Point, new Color(1f, 0.7f, 0.42f), 0.15f, range, LightShadows.None);
        }

        // ------------------------------------------------------------------ 인물

        private static void BuildCharacters(GameArt art, SceneRefs refs)
        {
            Transform characters = Empty("Characters", null, Vector3.zero).transform;

            // 맞은편 자리 (로컬 +z가 주인공 쪽)
            Transform seat = Empty("OpponentSeat", characters, new Vector3(0f, 0f, OpponentSeatZ), new Vector3(0f, 180f, 0f)).transform;
            BuildChair(seat, art);
            var view = seat.gameObject.AddComponent<OpponentView>();
            GameObject player2 = InstantiateOverride("Opponent_Player2", seat) ?? BuildPerson("Player2", seat, art, art.Cardigan, art.Skin, art.Hair, PersonStyle.Bun);
            GameObject player3 = InstantiateOverride("Opponent_Player3", seat) ?? BuildPerson("Player3", seat, art, art.Leather, art.Skin, art.Hair, PersonStyle.Broad);
            GameObject player4 = InstantiateOverride("Opponent_Player4", seat) ?? BuildPerson("Player4", seat, art, art.Suit, art.PaleSkin, art.GreyHair, PersonStyle.Suit);
            GameObject reaper = InstantiateOverride("Opponent_Reaper", seat) ?? BuildReaper("Reaper", seat, art, 0f);
            Wire(view, "player2", player2);
            Wire(view, "player3", player3);
            Wire(view, "player4", player4);
            Wire(view, "reaper", reaper);
            player3.SetActive(false);
            player4.SetActive(false);
            reaper.SetActive(false);
            refs.Opponent = view;

            // 테이블 왼쪽에 서 있는 사신 (딜러). 플레이테스트 피드백: 화면 왼쪽 가운데에 보이게 (이전에는 오른쪽 끝에 잘려 보였다)
            Vector3 toTable = new Vector3(0f, 0f, 0.05f) - DealerPosition;
            float yaw = Mathf.Atan2(toTable.x, toTable.z) * Mathf.Rad2Deg;
            Transform dealer = Empty("Dealer", characters, DealerPosition, new Vector3(0f, yaw, 0f)).transform;
            GameObject dealerModel = InstantiateOverride("Dealer", dealer) ?? BuildReaper("Model", dealer, art, 0.3f);
            var dealerView = dealer.gameObject.AddComponent<DealerView>();
            Wire(dealerView, "model", dealerModel);
            refs.Dealer = dealerView;
            refs.DeckAnchor = Empty("DeckAnchor", dealer, new Vector3(0f, 1.0f, 0.36f)).transform;
            Prim(PrimitiveType.Cube, "DeckStack", dealerModel.transform, new Vector3(0f, 0.985f, 0.36f), new Vector3(0.1f, 0.025f, 0.14f), art.Robe);

            // 사신전: 사신이 맞은편에 앉으므로 덱은 사신의 오른손 옆 테이블 위에 놓인다
            refs.ReaperDeckAnchor = Empty("ReaperDeckAnchor", characters, new Vector3(-0.27f, TableSurfaceY + 0.014f, 0.4f), new Vector3(0f, 196f, 0f)).transform;
            refs.ReaperDeckVisual = Prim(PrimitiveType.Cube, "ReaperDeck", refs.ReaperDeckAnchor, new Vector3(0f, -0.002f, 0f), new Vector3(0.1f, 0.024f, 0.14f), art.Robe);
            refs.ReaperDeckVisual.SetActive(false);
        }

        /// <summary>맞은편 의자 위치 (z).</summary>
        public const float OpponentSeatZ = 1.0f;

        /// <summary>딜러(사신)가 서는 자리: 테이블 왼쪽 끝, 조금 안쪽.</summary>
        public static readonly Vector3 DealerPosition = new Vector3(-0.98f, 0f, 0.95f);

        private enum PersonStyle
        {
            Bun,
            Broad,
            Suit,
        }

        private static void BuildChair(Transform seat, GameArt art)
        {
            Transform chair = Empty("Chair", seat, Vector3.zero).transform;
            Prim(PrimitiveType.Cube, "Seat", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.05f, 0.44f), art.DarkWood);
            Prim(PrimitiveType.Cube, "Back", chair, new Vector3(0f, 0.8f, -0.21f), new Vector3(0.46f, 0.64f, 0.05f), art.DarkWood);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Prim(PrimitiveType.Cube, "Leg", chair, new Vector3(sx * 0.2f, 0.22f, sz * 0.19f), new Vector3(0.04f, 0.44f, 0.04f), art.DarkWood);
                }
            }
        }

        /// <summary>임시 인물 모델 (캡슐 몸통 + 구 머리, 테이블에 손을 올린 자세).</summary>
        private static GameObject BuildPerson(string name, Transform parent, GameArt art, Material clothes, Material skin, Material hair, PersonStyle style)
        {
            Transform root = Empty(name, parent, Vector3.zero).transform;
            float width = style == PersonStyle.Broad ? 0.5f : style == PersonStyle.Suit ? 0.4f : 0.42f;
            Prim(PrimitiveType.Capsule, "Torso", root, new Vector3(0f, 0.98f, 0f), new Vector3(width, 0.36f, 0.3f), clothes);
            Prim(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 1.5f, 0.02f), new Vector3(0.22f, 0.27f, 0.24f), skin);
            Prim(PrimitiveType.Sphere, "Hair", root, new Vector3(0f, 1.565f, -0.015f), new Vector3(0.236f, 0.2f, 0.25f), hair);
            Prim(PrimitiveType.Sphere, "EyeL", root, new Vector3(-0.045f, 1.52f, 0.128f), new Vector3(0.03f, 0.018f, 0.02f), art.Void);
            Prim(PrimitiveType.Sphere, "EyeR", root, new Vector3(0.045f, 1.52f, 0.128f), new Vector3(0.03f, 0.018f, 0.02f), art.Void);
            if (style == PersonStyle.Bun)
            {
                Prim(PrimitiveType.Sphere, "Bun", root, new Vector3(0f, 1.6f, -0.13f), new Vector3(0.11f, 0.11f, 0.11f), hair);
            }
            else if (style == PersonStyle.Suit)
            {
                Prim(PrimitiveType.Cube, "Collar", root, new Vector3(0f, 1.3f, 0.1f), new Vector3(0.13f, 0.07f, 0.05f), art.Shirt);
            }

            float shoulder = width * 0.48f;
            Limb("ArmL", root, new Vector3(-shoulder, 1.22f, 0f), new Vector3(-0.17f, 0.81f, 0.47f), 0.09f, clothes);
            Limb("ArmR", root, new Vector3(shoulder, 1.22f, 0f), new Vector3(0.17f, 0.81f, 0.47f), 0.09f, clothes);
            Prim(PrimitiveType.Sphere, "HandL", root, new Vector3(-0.17f, 0.79f, 0.5f), new Vector3(0.07f, 0.045f, 0.09f), skin);
            Prim(PrimitiveType.Sphere, "HandR", root, new Vector3(0.17f, 0.79f, 0.5f), new Vector3(0.07f, 0.045f, 0.09f), skin);
            return root.gameObject;
        }

        /// <summary>후드를 쓴 사신. standingLift가 0이면 앉은 자세, 0보다 크면 서 있는 자세.</summary>
        private static GameObject BuildReaper(string name, Transform parent, GameArt art, float standingLift)
        {
            Transform root = Empty(name, parent, Vector3.zero).transform;
            bool standing = standingLift > 0f;
            if (standing)
            {
                Prim(PrimitiveType.Capsule, "Robe", root, new Vector3(0f, 0.9f, 0f), new Vector3(0.52f, 0.9f, 0.44f), art.Robe);
            }
            else
            {
                Prim(PrimitiveType.Capsule, "Robe", root, new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 0.42f, 0.38f), art.Robe);
            }

            float headY = standing ? 1.84f : 1.56f;
            Prim(PrimitiveType.Sphere, "Hood", root, new Vector3(0f, headY, -0.02f), new Vector3(0.36f, 0.42f, 0.38f), art.Robe);
            Prim(PrimitiveType.Sphere, "Face", root, new Vector3(0f, headY - 0.04f, 0.12f), new Vector3(0.22f, 0.26f, 0.12f), art.Void);
            Prim(PrimitiveType.Sphere, "EyeL", root, new Vector3(-0.045f, headY - 0.02f, 0.175f), new Vector3(0.028f, 0.028f, 0.02f), art.EyeGlow);
            Prim(PrimitiveType.Sphere, "EyeR", root, new Vector3(0.045f, headY - 0.02f, 0.175f), new Vector3(0.028f, 0.028f, 0.02f), art.EyeGlow);

            if (standing)
            {
                // 오른손으로 덱을 들고 테이블 쪽으로 내민 자세
                Limb("ArmR", root, new Vector3(0.18f, 1.5f, 0.04f), new Vector3(0.03f, 1.0f, 0.36f), 0.1f, art.Robe);
                Limb("ArmL", root, new Vector3(-0.22f, 1.5f, 0f), new Vector3(-0.26f, 1.0f, 0.06f), 0.1f, art.Robe);
                Prim(PrimitiveType.Sphere, "HandR", root, new Vector3(0.02f, 0.96f, 0.4f), new Vector3(0.06f, 0.04f, 0.1f), art.PaleSkin);
            }
            else
            {
                Limb("ArmL", root, new Vector3(-0.23f, 1.24f, 0f), new Vector3(-0.17f, 0.81f, 0.47f), 0.1f, art.Robe);
                Limb("ArmR", root, new Vector3(0.23f, 1.24f, 0f), new Vector3(0.17f, 0.81f, 0.47f), 0.1f, art.Robe);
                Prim(PrimitiveType.Sphere, "HandL", root, new Vector3(-0.17f, 0.79f, 0.5f), new Vector3(0.05f, 0.035f, 0.1f), art.PaleSkin);
                Prim(PrimitiveType.Sphere, "HandR", root, new Vector3(0.17f, 0.79f, 0.5f), new Vector3(0.05f, 0.035f, 0.1f), art.PaleSkin);
            }

            return root.gameObject;
        }

        // ------------------------------------------------------------------ 배치 지점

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

            // 촛불: 각자의 왼쪽 앞에 5개씩 줄을 짓고, 5개가 넘으면 다음 줄(자기 쪽)에 쌓는다 (플레이테스트 피드백)
            // 상대 기준점은 180도 돌려 두어 "오른쪽·자기 쪽" 방향이 상대 시점이 되게 한다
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

            // 아이템 자리: 주인공은 오른쪽 앞, 상대는 (주인공이 볼 때) 왼쪽 뒤 — 서로 볼 수 있다. 4개씩 줄을 지어 계속 쌓인다
            Wire(layout, "playerItems", Empty("PlayerItems", root, new Vector3(0.3f, y, -0.3f)).transform);
            Wire(layout, "opponentItems", Empty("OpponentItems", root, new Vector3(-0.3f, y, 0.3f), new Vector3(0f, 180f, 0f)).transform);
            refs.Layout = layout;
        }

        // ------------------------------------------------------------------ 카메라

        public static readonly Vector3 CameraPosition = new Vector3(0f, 1.17f, -0.98f);
        public static readonly Vector3 CameraLookAt = new Vector3(0f, 0.95f, 0.42f);
        public const float CameraFieldOfView = 60f;

        private static void BuildCamera(SceneRefs refs)
        {
            // 고정 시점 (플레이테스트 피드백): 내 카드·공용 카드·상대 카드와 상대 얼굴, 왼쪽의 사신, 위쪽의 조명이 한 화면에 들어온다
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
            var director = go.AddComponent<CameraDirector>();
            Wire(director, "lamp", refs.Lamp);
            Wire(director, "lampFlicker", refs.Lamp.GetComponent<LampFlicker>());
            refs.Camera = camera;
            refs.Director = director;
        }

        /// <summary>
        /// 엔딩 마지막 정지 장면 (CLAUDE.md 2장): 어두운 골목 끝, 불 켜진 문으로 다시 걸어가는 주인공의 뒷모습.
        /// 테이블에서 멀리 떨어진 곳에 두어 평소에는 안개에 가려 보이지 않는다.
        /// </summary>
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

            // 걸어가는 뒷모습 (카메라 반대쪽을 본다)
            Transform figure = Empty("Protagonist", stage, new Vector3(0.1f, 0f, 2.6f)).transform;
            Limb("LegL", figure, new Vector3(-0.09f, 0.9f, 0f), new Vector3(-0.1f, 0.05f, 0.2f), 0.13f, art.Suit);
            Limb("LegR", figure, new Vector3(0.09f, 0.9f, 0f), new Vector3(0.1f, 0.05f, -0.18f), 0.13f, art.Suit);
            Prim(PrimitiveType.Capsule, "Torso", figure, new Vector3(0f, 1.2f, 0f), new Vector3(0.42f, 0.34f, 0.26f), art.Suit);
            Prim(PrimitiveType.Sphere, "Head", figure, new Vector3(0f, 1.68f, 0f), new Vector3(0.2f, 0.24f, 0.22f), art.Hair);
            Limb("ArmL", figure, new Vector3(-0.22f, 1.45f, 0f), new Vector3(-0.26f, 0.95f, -0.08f), 0.09f, art.Suit);
            Limb("ArmR", figure, new Vector3(0.22f, 1.45f, 0f), new Vector3(0.25f, 0.95f, 0.1f), 0.09f, art.Suit);

            Transform anchor = Empty("EndingCamera", stage, new Vector3(0f, 1.45f, -1.3f)).transform;
            anchor.LookAt(stage.position + new Vector3(0f, 1.25f, 4f));
            refs.EndingAnchor = anchor;
        }

        // ------------------------------------------------------------------ UI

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

            // 로파이 렌더링 (CLAUDE.md 6-1): 게임 카메라의 저해상도 화면을 UI 맨 뒤에 전체 화면으로 깐다
            RectTransform lowResRect = Stretch("LowResView", ui);
            var lowResImage = lowResRect.gameObject.AddComponent<RawImage>();
            lowResImage.raycastTarget = false;
            lowResImage.enabled = false;
            GameObject screenCameraGo = Empty("ScreenCamera", null, Vector3.zero);
            var screenCamera = screenCameraGo.AddComponent<Camera>();
            screenCamera.clearFlags = CameraClearFlags.SolidColor;
            screenCamera.backgroundColor = Color.black;
            screenCamera.cullingMask = 1 << LayerMask.NameToLayer("UI"); // 월드는 비추지 않는다 (캡처 시 UI만 그림)
            screenCamera.depth = -10f;
            var lowRes = refs.Camera.gameObject.AddComponent<LowResCamera>();
            Wire(lowRes, "output", lowResImage);
            Wire(lowRes, "outputCamera", screenCamera);

            // HUD
            RectTransform hudRect = Stretch("HUD", ui);
            var hud = hudRect.gameObject.AddComponent<HUD>();
            Wire(hud, "root", hudRect.gameObject);
            Wire(hud, "opponentText", Label("Opponent", hudRect, string.Empty, 28, TextAnchor.UpperLeft, TextColor, new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(1000f, 40f)));
            Wire(hud, "handInfoText", Label("HandInfo", hudRect, string.Empty, 22, TextAnchor.UpperLeft, DimTextColor, new Vector2(0f, 1f), new Vector2(36f, -72f), new Vector2(1000f, 34f)));
            Wire(hud, "potText", Label("Pot", hudRect, string.Empty, 28, TextAnchor.UpperRight, AccentColor, new Vector2(1f, 1f), new Vector2(-36f, -30f), new Vector2(700f, 40f)));
            Wire(hud, "candleText", Label("Candles", hudRect, string.Empty, 22, TextAnchor.UpperRight, DimTextColor, new Vector2(1f, 1f), new Vector2(-36f, -72f), new Vector2(700f, 34f)));
            // 행동 기록과 판정 결과는 상대 얼굴·테이블을 가리지 않도록 비어 있는 왼쪽 어둠에 둔다
            Wire(hud, "actionText", Label("Action", hudRect, string.Empty, 30, TextAnchor.UpperLeft, TextColor, new Vector2(0f, 0.5f), new Vector2(40f, 340f), new Vector2(620f, 44f)));
            Wire(hud, "resultText", Label("Result", hudRect, string.Empty, 30, TextAnchor.UpperLeft, AccentColor, new Vector2(0f, 0.5f), new Vector2(40f, 190f), new Vector2(620f, 200f)));
            Wire(hud, "noteText", Label("Note", hudRect, string.Empty, 24, TextAnchor.UpperLeft, new Color(0.95f, 0.6f, 0.45f), new Vector2(0f, 0.5f), new Vector2(40f, -20f), new Vector2(620f, 120f)));
            refs.Hud = hud;

            // 베팅 버튼
            RectTransform bettingRoot = Stretch("Betting", ui);
            var betting = bettingRoot.gameObject.AddComponent<BettingUI>();
            RectTransform panel = Rect("Panel", bettingRoot, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(860f, 150f));
            Text prompt = Label("Prompt", panel, "당신의 차례", 26, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(840f, 36f));
            Button checkCall = Button("CheckCall", panel, "체크", new Vector2(0.5f, 0f), new Vector2(-280f, 10f), new Vector2(250f, 72f), out Text checkCallLabel);
            Button raise = Button("Raise", panel, "레이즈 (+1)", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(250f, 72f), out Text raiseLabel);
            Button fold = Button("Fold", panel, "포기", new Vector2(0.5f, 0f), new Vector2(280f, 10f), new Vector2(250f, 72f), out Text foldLabel);
            Wire(betting, "panel", panel.gameObject);
            Wire(betting, "checkCallButton", checkCall);
            Wire(betting, "raiseButton", raise);
            Wire(betting, "foldButton", fold);
            Wire(betting, "checkCallLabel", checkCallLabel);
            Wire(betting, "raiseLabel", raiseLabel);
            Wire(betting, "foldLabel", foldLabel);
            Wire(betting, "promptText", prompt);

            // 아이템 버튼 (오른쪽 아래, 종류별 1개 = 최대 3개, 개수 표시)
            Button item0 = Button("Item0", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 206f), new Vector2(300f, 74f), out Text item0Label, 26);
            Button item1 = Button("Item1", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 120f), new Vector2(300f, 74f), out Text item1Label, 26);
            Button item2 = Button("Item2", bettingRoot, "아이템", new Vector2(1f, 0f), new Vector2(-36f, 34f), new Vector2(300f, 74f), out Text item2Label, 26);
            WireArray(betting, "itemButtons", item0, item1, item2);
            WireArray(betting, "itemLabels", item0Label, item1Label, item2Label);
            refs.Betting = betting;

            // 화면 페이드 (항상 맨 위)
            Image fadeImage = StretchPanel("Fader", ui, Color.black);
            var fadeGroup = fadeImage.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            var fader = fadeImage.gameObject.AddComponent<ScreenFader>();
            Wire(fader, "image", fadeImage);
            Wire(fader, "group", fadeGroup);
            refs.Fader = fader;

            // 자막 (사신 대사·인트로·엔딩): 검은/흰 화면 위에도 보이도록 페이드보다 위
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

            // 로비·게임오버·엔딩 안내 패널 (엔딩의 흰 화면 위에도 보이도록 페이드보다 위)
            refs.Choice = BuildChoicePanel(ui);
            refs.Profiles = BuildProfileUI(ui);

            // ESC 일시정지 메뉴 (맨 위)
            BuildPauseMenu(ui);
            SetLayerRecursively(canvasGo, LayerMask.NameToLayer("UI"));
        }

        private static ProfileUI BuildProfileUI(Transform ui)
        {
            RectTransform host = Stretch("ProfileUI", ui);
            var profileUI = host.gameObject.AddComponent<ProfileUI>();
            Image dim = StretchPanel("Root", host, new Color(0.02f, 0.015f, 0.015f, 0.92f));
            Label("Title", dim.transform, "캐릭터 소개", 44, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(1000f, 70f));
            var buttons = new Object[5];
            var labels = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                buttons[i] = Button("Entry" + i, dim.transform, "???", new Vector2(0.5f, 0.5f), new Vector2(-600f, 230f - i * 100f), new Vector2(380f, 80f), out Text label, 28);
                labels[i] = label;
            }

            Text name = Label("Name", dim.transform, string.Empty, 38, TextAnchor.UpperLeft, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(170f, 250f), new Vector2(1000f, 60f));
            Text story = Label("Story", dim.transform, string.Empty, 30, TextAnchor.UpperLeft, TextColor, new Vector2(0.5f, 0.5f), new Vector2(170f, 20f), new Vector2(1000f, 380f));
            story.lineSpacing = 1.25f;
            Button close = Button("Close", dim.transform, "돌아가기", new Vector2(0.5f, 0.5f), new Vector2(0f, -400f), new Vector2(320f, 76f), out Text closeLabel, 30);
            Wire(profileUI, "root", dim.gameObject);
            WireArray(profileUI, "entryButtons", buttons);
            WireArray(profileUI, "entryLabels", labels);
            Wire(profileUI, "nameText", name);
            Wire(profileUI, "storyText", story);
            Wire(profileUI, "closeButton", close);
            Wire(profileUI, "closeLabel", closeLabel);
            dim.gameObject.SetActive(false);
            return profileUI;
        }

        /// <summary>캐릭터 소개 에셋 (CLAUDE.md 3장 초안). 이미 있으면 사용자가 고친 문구를 그대로 둔다.</summary>
        private static Object[] BuildProfiles()
        {
            const string directory = "Assets/Data/Characters";
            EnsureFolder(directory);
            var drafts = new[]
            {
                (CharacterId.Protagonist, "주인공", 33, "회사원", "지인이 \"나도 이걸로 돈 많이 벌었다\"며 권한 도박에 손을 댔다. 점점 빠져들어 가족의 돈과 지인의 돈까지 끌어다 썼고, 결국 모든 것을 잃었다.", ProfileUnlock.AfterEnding),
                (CharacterId.Player2, "플레이어 2", 47, "가정주부", "생활이 힘들던 중, 지인이 큰돈을 벌었다는 소식에 비결을 묻다가 도박에 빠졌다. 생활비와 여러 대출까지 끌어다 썼고, 남편에게 이혼을 당한 뒤에도 도박을 멈추지 못해 모든 것을 잃었다.", ProfileUnlock.DefeatInMatch),
                (CharacterId.Player3, "플레이어 3", 28, "건달", "주변 건달들과 여러 사람에게 큰 빚을 지고, 사기로 얻은 돈까지 도박에 쏟아부었다가 모두 잃었다.", ProfileUnlock.DefeatInMatch),
                (CharacterId.Player4, "플레이어 4", 62, "사업가", "도박으로 빚이 쌓이는 와중에도 도박에 빠져 사업을 소홀히 했고, 결국 사업까지 무너졌다.", ProfileUnlock.DefeatInMatch),
                (CharacterId.Reaper, "사신", 0, string.Empty, "삶과 죽음 사이에서 게임을 관리하는 존재.", ProfileUnlock.DefeatInMatch),
            };

            var profiles = new Object[drafts.Length];
            for (int i = 0; i < drafts.Length; i++)
            {
                var draft = drafts[i];
                string path = directory + "/Profile_" + draft.Item1 + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<CharacterProfile>();
                    profile.Initialize(draft.Item1, draft.Item2, draft.Item3, draft.Item4, draft.Item5, draft.Item6);
                    AssetDatabase.CreateAsset(profile, path);
                }

                profiles[i] = profile;
            }

            return profiles;
        }

        private static void BuildPauseMenu(Transform ui)
        {
            RectTransform host = Stretch("PauseMenu", ui);
            var menu = host.gameObject.AddComponent<PauseMenu>();
            Image dim = StretchPanel("Root", host, new Color(0f, 0f, 0f, 0.8f));
            Label("Title", dim.transform, "일시정지", 48, TextAnchor.MiddleCenter, AccentColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(800f, 70f));
            Button resume = Button("Resume", dim.transform, "계속", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(320f, 72f), out _);
            Button title = Button("Title", dim.transform, "타이틀로", new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(320f, 72f), out _);
            Button quit = Button("Quit", dim.transform, "게임 종료", new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(320f, 72f), out _);
            Wire(menu, "root", dim.gameObject);
            Wire(menu, "resumeButton", resume);
            Wire(menu, "titleButton", title);
            Wire(menu, "quitButton", quit);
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
            // 입력 액션은 비워 둔다: InputSystemUIInputModule이 시작할 때 기본 UI 액션을 스스로 연결한다.
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // ------------------------------------------------------------------ 카드·촛불 연출, 게임 진행

        private static void BuildTableView(GameArt art, SceneRefs refs)
        {
            refs.Audio = Empty("Audio", null, Vector3.zero).AddComponent<AudioDirector>();
            var tableView = refs.Layout.gameObject.AddComponent<TableView>();
            Wire(tableView, "audioDirector", refs.Audio);
            Wire(tableView, "layout", refs.Layout);
            Wire(tableView, "cardArt", art.CardArt);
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
            refs.Match = match;

            var flow = systems.AddComponent<GameFlowManager>();
            Wire(flow, "matchController", match);
            Wire(flow, "betting", refs.Betting);
            Wire(flow, "hud", refs.Hud);
            Wire(flow, "subtitle", refs.Subtitle);
            Wire(flow, "fader", refs.Fader);
            Wire(flow, "choicePanel", refs.Choice);
            Wire(flow, "profileUI", refs.Profiles);
            WireArray(flow, "profiles", BuildProfiles());
            Wire(flow, "cameraDirector", refs.Director);
            Wire(flow, "endingAnchor", refs.EndingAnchor);
            Wire(flow, "introText", LoadText(StoryDir + "/Intro.txt"));
            Wire(flow, "endingText", LoadText(StoryDir + "/Ending.txt"));
            WireArray(flow, "aiProfiles", BuildAIProfiles());
            Wire(flow, "itemConfig", GetOrCreateAsset<ItemConfigAsset>("Assets/Data/ItemConfig.asset"));
            refs.Flow = flow;
        }

        /// <summary>상대별 AI 성향 에셋. 이미 있으면 사용자가 조정한 값을 그대로 둔다.</summary>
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

        /// <summary>빌드 중 만든 주요 컴포넌트 (서로 연결할 때 사용).</summary>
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
            public ScreenFader Fader;
            public ChoicePanel Choice;
            public ProfileUI Profiles;
            public TableView Table;
            public AudioDirector Audio;
            public MatchController Match;
            public GameFlowManager Flow;
        }
    }
}

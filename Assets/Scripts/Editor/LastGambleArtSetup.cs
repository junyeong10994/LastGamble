using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LastGamble.Core;
using LastGamble.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 최종 제출용 신규 에셋(Assets/LastGambleArt) 적용 (DEVLOG 19):
    /// FBX·PNG 임포트 설정 → URP 머티리얼 → 프리팹(Assets/LastGambleArt/Prefabs) → 카드 그림 22종 → 후처리 프로필.
    /// 프리팹이 있으면 씬 빌더가 코드로 만든 모델 대신 프리팹을 쓴다 (BuildUtil.InstantiateOverride). 없으면 예전 모델 그대로.
    /// 메뉴 Tools > Last Gamble > Setup Final Art, 명령줄 -executeMethod LastGamble.EditorTools.LastGambleArtSetup.Run
    /// </summary>
    public static class LastGambleArtSetup
    {
        public const string Root = "Assets/LastGambleArt";
        public const string PrefabDir = Root + "/Prefabs";
        public const string MaterialDir = Root + "/Materials";
        public const string CardDir = Root + "/Cards";
        public const string CardArtPath = CardDir + "/CardArt_LastGamble.asset";
        public const string PostProfilePath = Root + "/Lighting/LG_PostProfile.asset";
        private const string TextureDir = Root + "/Textures";

        /// <summary>텍스처 임포트 설정 판. 설정을 바꾸면 올려서 다시 가져오게 한다.</summary>
        private const string ImportVersion = "LGArt-tex-1";

        /// <summary>카드 그림: false면 52×72 원본, true면 520×720 확대본 (밉맵 사용).</summary>
        public const bool UseUpscaledCards = false;

        /// <summary>테이블·소품 FBX와 바꿔 쓸 프리팹 이름.</summary>
        private static readonly (string Fbx, string Prefab, bool Shadows)[] Props =
        {
            ("GrimReaper/Reaper_Seated", "Opponent_Reaper", true),
            ("GrimReaper/Reaper_Dealer", "Dealer", true),
            ("Furniture/CasinoTable", "CasinoTable", true),
            ("Furniture/WoodenChair", "WoodenChair", true),
            ("Props/CeilingLamp", "CeilingLamp", false), // 전구가 갓 안에 있어 그림자를 끄지 않으면 스스로 가린다
            ("Props/Candle", "Candle", true),
            ("Props/CandleFlameFX", "CandleFlame", false),
            ("Props/AmmoToken", "AmmoToken", false),
            ("Props/Lighter", "Lighter", true),
            ("Props/CigarettePack", "CigarettePack", true),
            ("Props/VitaBTonic", "VitaBTonic", true),
            ("Props/RevolverVisual", "RevolverVisual", false),
        };

        /// <summary>인물: (폴더, FBX, 프리팹). 대전용은 루트 바로 아래 Head가 있는 착석 정지 모델.</summary>
        private static readonly (string Folder, string Fbx, string Prefab)[] Characters =
        {
            ("Housewife", "Housewife_Seated_Game", "Opponent_Player2"),
            ("Gangster", "Gangster_Seated_Game", "Opponent_Player3"),
            ("Businessman", "Businessman_Seated_Game", "Opponent_Player4"),
            ("Protagonist", "Protagonist_Title_Seated", "Protagonist_Title"),
            ("Protagonist", "Protagonist_Ending_Walk_Still", "Protagonist_Ending"),
        };

        [MenuItem("Tools/Last Gamble/Setup Final Art", priority = 3)]
        public static void Run()
        {
            BuildUtil.EnsureFolder(PrefabDir);
            BuildUtil.EnsureFolder(MaterialDir);
            BuildUtil.EnsureFolder(Root + "/Lighting");
            ConfigureTextures();
            Dictionary<string, Material> shared = BuildSharedMaterials();
            var report = new StringBuilder();

            foreach (var (folder, fbx, prefab) in Characters)
            {
                Material body = CharacterMaterial(folder);
                string path = Root + "/Characters/" + folder + "/" + fbx + ".fbx";
                ConfigureModel(path, true, null, body);
                MakePrefab(path, prefab, true, report);
            }

            foreach (var (fbx, prefab, shadows) in Props)
            {
                string path = Root + "/" + fbx + ".fbx";
                ConfigureModel(path, false, shared, null);
                MakePrefab(path, prefab, shadows, report);
            }

            BuildCardArt();
            BuildPostProfile();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LGArt] 완료\n" + report);
        }

        // ------------------------------------------------------------------ 텍스처

        private static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                if (importer.userData == ImportVersion)
                {
                    continue; // 이미 이 설정으로 가져왔다 (다시 돌릴 때 시간 절약)
                }

                string file = System.IO.Path.GetFileNameWithoutExtension(path);
                importer.userData = ImportVersion;
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Point; // 로파이: 픽셀이 뭉개지지 않고 거칠게
                importer.anisoLevel = 0;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;

                if (path.StartsWith(CardDir))
                {
                    // 카드: 숫자 가독성 우선 (압축 없음, Clamp). 52×72는 밉맵 없이, 확대본은 밉맵으로 축소 시 깜빡임을 줄인다
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = path.Contains("Upscaled");
                    importer.filterMode = path.Contains("Upscaled") ? FilterMode.Bilinear : FilterMode.Point;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                }
                else if (file.EndsWith("_Normal"))
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                    importer.filterMode = FilterMode.Bilinear;
                }
                else if (file.Contains("MetallicSmoothness"))
                {
                    importer.sRGBTexture = false; // 데이터 텍스처: R = Metallic, A = Smoothness
                    importer.filterMode = FilterMode.Bilinear;
                }
                else if (path.StartsWith(TextureDir))
                {
                    importer.maxTextureSize = 512; // 작은 소품·가구 (사신 로브만 1024)
                    if (file.StartsWith("Robe") || file.StartsWith("Cloth"))
                    {
                        importer.maxTextureSize = 1024;
                    }
                }

                importer.SaveAndReimport();
            }
        }

        private static Texture2D Tex(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogError("[LGArt] 텍스처 없음: " + path);
            }

            return texture;
        }

        // ------------------------------------------------------------------ 머티리얼

        private static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("URP Lit 셰이더가 없다.");

        /// <summary>FBX 머티리얼 이름별 URP/Lit 설정 (설명서 2장 값: 천 0.1~0.2, 나무·가죽 0.15~0.3, 낡은 금속 0.45~0.7 / 0.22~0.35).</summary>
        private static Dictionary<string, Material> BuildSharedMaterials()
        {
            var specs = new (string Name, float Metallic, float Smoothness, bool DoubleSided)[]
            {
                ("Felt", 0f, 0.1f, false), ("Leather", 0f, 0.22f, false), ("WoodEdge", 0f, 0.18f, false), ("Wood", 0f, 0.18f, false),
                ("KeyMetal", 0.55f, 0.28f, false), ("Robe", 0f, 0.06f, true), ("ClothEdge", 0f, 0.06f, true), ("ClothBlack", 0f, 0.04f, true),
                ("Boot", 0f, 0.18f, false), ("Hands", 0f, 0.2f, false), ("Nails", 0f, 0.28f, false), ("HoodVoid", 0f, 0f, true),
                ("FaceShadow", 0f, 0.08f, true), ("MouthShadow", 0f, 0f, true), ("Brass", 0.55f, 0.3f, false), ("Copper", 0.5f, 0.26f, false),
                ("Paper", 0f, 0.1f, false), ("PackRed", 0f, 0.12f, false), ("PackLabel", 0f, 0.12f, false), ("Tobacco", 0f, 0.04f, false),
                ("Steel", 0.6f, 0.3f, false), ("SteelDark", 0.6f, 0.24f, false), ("Glass", 0f, 0.42f, false), ("TonicLabel", 0f, 0.14f, false),
                ("Wax", 0f, 0.22f, false), ("Wick", 0f, 0.04f, false), ("ShadeInside", 0f, 0.2f, true),
            };

            // 사신: 후드 안과 얼굴은 거의 보이지 않게, 로브는 검은색에 가깝게 (게임 조명 아래에서 갈색으로 떠 보였다)
            var tints = new Dictionary<string, float>
            {
                { "Robe", 0.42f }, { "ClothEdge", 0.5f }, { "ClothBlack", 0.4f }, { "FaceShadow", 0.3f }, { "HoodVoid", 0.12f }, { "MouthShadow", 0.25f },
                { "ShadeInside", 0.5f }, // 전등 갓 안쪽이 화면 위에서 너무 밝게 보였다
            };

            var materials = new Dictionary<string, Material>();
            foreach (var spec in specs)
            {
                Material material = Lit("LGA_" + spec.Name, Tex(TextureDir + "/" + spec.Name + "_BaseColor.png"), spec.Metallic, spec.Smoothness, spec.DoubleSided);
                if (tints.TryGetValue(spec.Name, out float tint))
                {
                    material.SetColor("_BaseColor", new Color(tint, tint, tint, 1f));
                }

                materials[spec.Name] = material;
            }

            // 발광: 바탕은 검게 두고 Emission만 (조명을 받아 번들거리지 않게). HDR 값이라 약한 Bloom에 걸린다
            materials["Eyes_Emission"] = Emissive("LGA_Eyes_Emission", Tex(TextureDir + "/Eyes_Emission_BaseColor.png"), new Color(1f, 0.07f, 0.03f) * 5f);
            materials["Flame_Emission"] = Emissive("LGA_Flame_Emission", Tex(TextureDir + "/Flame_Emission_BaseColor.png"), new Color(1f, 0.52f, 0.16f) * 2.4f);
            materials["Flame_Core_Emission"] = Emissive("LGA_Flame_Core_Emission", Tex(TextureDir + "/Flame_Core_Emission_BaseColor.png"), new Color(1f, 0.82f, 0.45f) * 3.2f);
            materials["Bulb_Emission"] = Emissive("LGA_Bulb_Emission", Tex(TextureDir + "/Bulb_Emission_BaseColor.png"), new Color(1f, 0.72f, 0.42f) * 2.4f);
            return materials;
        }

        private static Material CharacterMaterial(string folder)
        {
            string dir = Root + "/Characters/" + folder + "/Textures/" + folder;
            // 양면: 리메시 결과에 작은 구멍(가슴 장신구 등)이 있어 뒷면이 비치면 검게 뚫려 보인다
            Material material = Lit("LGA_" + folder, Tex(dir + "_BaseColor.png"), 0f, 0.35f, true);
            material.SetTexture("_BumpMap", Tex(dir + "_Normal.png"));
            material.SetFloat("_BumpScale", 0.8f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", Tex(dir + "_MetallicSmoothness_URP.png"));
            material.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Lit(string name, Texture2D baseMap, float metallic, float smoothness, bool doubleSided)
        {
            Material material = BuildUtil.GetOrCreateMaterial(MaterialDir + "/" + name + ".mat", LitShader);
            material.SetFloat("_WorkflowMode", 1f);
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness); // 금속·광택 맵이 있으면 알파에 곱하는 배율
            material.SetFloat("_Cull", doubleSided ? 0f : 2f);
            material.doubleSidedGI = doubleSided;
            material.SetFloat("_EnvironmentReflections", 0f); // 반사 제거 (지하 도박장에 비칠 하늘이 없다)
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.SetTexture("_BumpMap", null);
            material.DisableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            material.SetColor("_EmissionColor", Color.black);
            material.SetTexture("_EmissionMap", null);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Emissive(string name, Texture2D map, Color hdr)
        {
            Material material = Lit(name, map, 0f, 0f, true);
            material.SetColor("_BaseColor", Color.black);
            material.SetTexture("_EmissionMap", map);
            material.SetColor("_EmissionColor", hdr);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetFloat("_ReceiveShadows", 0f);
            material.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------ 모델

        /// <summary>단위 변환(cm → m)·축 변환, 애니메이션·콜라이더 끔, FBX 머티리얼을 URP 머티리얼로 다시 연결.</summary>
        private static void ConfigureModel(string path, bool skinned, Dictionary<string, Material> byName, Material all)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new InvalidOperationException("FBX를 찾을 수 없다: " + path);
            }

            if (importer.userData == ImportVersion)
            {
                return; // 이미 이 설정으로 가져왔고 머티리얼 연결도 되어 있다 (머티리얼 값은 에셋에서 바뀐다)
            }

            importer.userData = ImportVersion;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importBlendShapes = false;
            importer.importAnimation = false;
            importer.animationType = skinned ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = skinned ? ModelImporterAvatarSetup.NoAvatar : importer.avatarSetup;
            importer.optimizeGameObjects = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.SaveAndReimport();

            var names = new HashSet<string>(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name));
            foreach (var pair in importer.GetExternalObjectMap())
            {
                if (pair.Key.type == typeof(Material))
                {
                    names.Add(pair.Key.name);
                }
            }

            foreach (string name in names)
            {
                Material target = all;
                if (byName != null && !byName.TryGetValue(name, out target))
                {
                    Debug.LogWarning("[LGArt] 연결할 머티리얼이 없다: " + path + " / " + name);
                    continue;
                }

                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), target);
            }

            importer.SaveAndReimport();
        }

        /// <summary>모델을 풀어(언팩) 프리팹으로 저장한다. Animator는 지운다 (OpponentView가 루트·Head를 직접 움직인다).</summary>
        private static void MakePrefab(string fbxPath, string prefabName, bool shadows, StringBuilder report)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = prefabName;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
            {
                Object.DestroyImmediate(animator);
            }

            // 제작 도구(오른손 좌표)에서 +Z가 앞이던 모델이 Unity로 오면 앞이 -Z가 된다 (임포트 결과 Z 범위가 뒤집힘).
            // 루트는 그대로 두고 바로 아래 자식들만 Y축으로 180도 돌려, 기존 코드의 약속대로 모델 로컬 +Z가 앞(테이블 쪽)이 되게 한다.
            // 루트를 돌리면 OpponentView의 젖혀짐·쓰러짐 방향(모델 로컬 기준)이 거꾸로 되어 테이블 쪽으로 쓰러진다.
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f);
            foreach (Transform child in instance.transform)
            {
                child.localPosition = turn * child.localPosition;
                child.localRotation = turn * child.localRotation;
            }

            int triangles = 0;
            var bounds = new Bounds();
            bool first = true;
            int pink = 0;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null)
                {
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        triangles += (int)mesh.GetIndexCount(i) / 3;
                    }
                }

                if (renderer is SkinnedMeshRenderer skin)
                {
                    skin.updateWhenOffscreen = false;
                }

                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null || material.shader.name.Contains("InternalError") || !material.shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        pink++;
                    }
                }

                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            Transform head = instance.transform.Find("Head");
            string path = PrefabDir + "/" + prefabName + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, path);
            report.AppendLine(string.Format("[LGArt] {0,-20} tris={1,6} min=({2:F3},{3:F3},{4:F3}) max=({5:F3},{6:F3},{7:F3}) head={8} badMaterials={9} children={10}",
                prefabName, triangles, bounds.min.x, bounds.min.y, bounds.min.z, bounds.max.x, bounds.max.y, bounds.max.z,
                head != null ? head.localPosition.ToString("F3") : "-", pink, string.Join(",", instance.transform.Cast<Transform>().Select(t => t.name))));
            Object.DestroyImmediate(instance);
        }

        // ------------------------------------------------------------------ 카드

        /// <summary>카드 22종 (흰 1~10, 검 1~10, 사신 2장은 같은 그림) + 공통 뒷면. Card.Id 순서로 넣는다.</summary>
        private static void BuildCardArt()
        {
            string dir = UseUpscaledCards ? CardDir + "/Upscaled_520x720" : CardDir;
            var faces = new Texture2D[Card.TotalCount];
            foreach (Card card in Card.All)
            {
                string file = card.IsReaper ? "card_reaper" : (card.Color == CardColor.White ? "card_white_" : "card_black_") + card.Number.ToString("00");
                faces[card.Id] = Tex(dir + "/" + file + ".png");
            }

            var cardArt = BuildUtil.GetOrCreateAsset<CardArt>(CardArtPath);
            cardArt.SetTextures(faces, Tex(dir + "/card_back.png"));
            EditorUtility.SetDirty(cardArt);
        }

        // ------------------------------------------------------------------ 후처리

        /// <summary>로파이 공포 톤: 필름 그레인, 비네트, 약한 Bloom(눈·불꽃·전구만), 낮은 채도·조금 높은 대비.</summary>
        private static void BuildPostProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            foreach (VolumeComponent component in profile.components.ToList())
            {
                Object.DestroyImmediate(component, true);
            }

            profile.components.Clear();
            Add<FilmGrain>(profile, c =>
            {
                c.type.Override(FilmGrainLookup.Medium3);
                c.intensity.Override(0.32f);
                c.response.Override(0.7f);
            });
            Add<Vignette>(profile, c =>
            {
                c.color.Override(Color.black);
                c.intensity.Override(0.34f);
                c.smoothness.Override(0.42f);
            });
            Add<Bloom>(profile, c =>
            {
                c.threshold.Override(1.1f);
                c.intensity.Override(0.45f);
                c.scatter.Override(0.55f);
                c.tint.Override(new Color(1f, 0.85f, 0.7f));
            });
            Add<ColorAdjustments>(profile, c =>
            {
                c.saturation.Override(-24f);
                c.contrast.Override(16f);
                c.postExposure.Override(0.1f);
                c.colorFilter.Override(new Color(1f, 0.93f, 0.84f));
            });
            EditorUtility.SetDirty(profile);
        }

        private static void Add<T>(VolumeProfile profile, Action<T> setup) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            setup(component);
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        /// <summary>씬에 전역 후처리 볼륨을 두고 카메라의 후처리를 켠다 (프로필이 없으면 아무것도 하지 않는다).</summary>
        internal static void AddPostProcessing(Camera camera)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null || camera == null)
            {
                return;
            }

            var go = new GameObject("PostProcessVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
        }

        internal static GameObject LoadPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + name + ".prefab");
        }
    }
}

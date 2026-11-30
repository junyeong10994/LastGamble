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
    public static class LastGambleArtSetup
    {
        public const string Root = "Assets/LastGambleArt";
        public const string PrefabDir = Root + "/Prefabs";
        public const string MaterialDir = Root + "/Materials";
        public const string CardDir = Root + "/Cards";
        public const string CardArtPath = CardDir + "/CardArt_LastGamble.asset";
        public const string PostProfilePath = Root + "/Lighting/LG_PostProfile.asset";
        private const string TextureDir = Root + "/Textures";

        private const string ImportVersion = "LGArt-tex-1";

        public const bool UseUpscaledCards = false;

        private static readonly (string Fbx, string Prefab, bool Shadows)[] Props =
        {
            ("GrimReaper/Reaper_Seated", "Opponent_Reaper", true),
            ("GrimReaper/Reaper_Dealer", "Dealer", true),
            ("Furniture/CasinoTable", "CasinoTable", true),
            ("Furniture/WoodenChair", "WoodenChair", true),
            ("Props/CeilingLamp", "CeilingLamp", false),
            ("Props/Candle", "Candle", true),
            ("Props/CandleFlameFX", "CandleFlame", false),
            ("Props/AmmoToken", "AmmoToken", false),
            ("Props/Lighter", "Lighter", true),
            ("Props/CigarettePack", "CigarettePack", true),
            ("Props/VitaBTonic", "VitaBTonic", true),
            ("Props/RevolverVisual", "RevolverVisual", false),
        };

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
                    continue;
                }

                string file = System.IO.Path.GetFileNameWithoutExtension(path);
                importer.userData = ImportVersion;
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Point;
                importer.anisoLevel = 0;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;

                if (path.StartsWith(CardDir))
                {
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
                    importer.sRGBTexture = false;
                    importer.filterMode = FilterMode.Bilinear;
                }
                else if (path.StartsWith(TextureDir))
                {
                    importer.maxTextureSize = 512;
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


        private static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("URP Lit 셰이더가 없다.");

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

            var tints = new Dictionary<string, float>
            {
                { "Robe", 0.42f }, { "ClothEdge", 0.5f }, { "ClothBlack", 0.4f }, { "FaceShadow", 0.3f }, { "HoodVoid", 0.12f }, { "MouthShadow", 0.25f },
                { "ShadeInside", 0.5f },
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

            materials["Eyes_Emission"] = Emissive("LGA_Eyes_Emission", Tex(TextureDir + "/Eyes_Emission_BaseColor.png"), new Color(1f, 0.07f, 0.03f) * 5f);
            materials["Flame_Emission"] = Emissive("LGA_Flame_Emission", Tex(TextureDir + "/Flame_Emission_BaseColor.png"), new Color(1f, 0.52f, 0.16f) * 2.4f);
            materials["Flame_Core_Emission"] = Emissive("LGA_Flame_Core_Emission", Tex(TextureDir + "/Flame_Core_Emission_BaseColor.png"), new Color(1f, 0.82f, 0.45f) * 3.2f);
            materials["Bulb_Emission"] = Emissive("LGA_Bulb_Emission", Tex(TextureDir + "/Bulb_Emission_BaseColor.png"), new Color(1f, 0.72f, 0.42f) * 2.4f);
            return materials;
        }

        private static Material CharacterMaterial(string folder)
        {
            string dir = Root + "/Characters/" + folder + "/Textures/" + folder;
            Material material = Lit("LGA_" + folder, Tex(dir + "_BaseColor.png"), 0f, 0.35f, true);
            material.SetTexture("_BumpMap", Tex(dir + "_Normal.png"));
            material.SetFloat("_BumpScale", 0.8f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", Tex(dir + "_MetallicSmoothness_URP.png"));
            material.SetFloat("_SmoothnessTextureChannel", 0f);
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
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cull", doubleSided ? 0f : 2f);
            material.doubleSidedGI = doubleSided;
            material.SetFloat("_EnvironmentReflections", 0f);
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


        private static void ConfigureModel(string path, bool skinned, Dictionary<string, Material> byName, Material all)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new InvalidOperationException("FBX를 찾을 수 없다: " + path);
            }

            if (importer.userData == ImportVersion)
            {
                return;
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

using System;
using System.IO;
using LastGamble.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastGamble.EditorTools
{
    /// <summary>씬 빌더 공용 도우미: 폴더, 기본 도형, 참조 연결, UI 생성, 텍스처·머티리얼 에셋.</summary>
    internal static class BuildUtil
    {
        public static readonly Color TextColor = new Color(0.92f, 0.87f, 0.78f);
        public static readonly Color DimTextColor = new Color(0.62f, 0.58f, 0.52f);
        public static readonly Color AccentColor = new Color(0.96f, 0.76f, 0.46f);

        // ----------------------------------------------------------------- 폴더 / 경로

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static string ToFullPath(string assetPath)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        }

        // ----------------------------------------------------------------- 오브젝트

        public static GameObject Empty(string name, Transform parent, Vector3 localPosition, Vector3? localEuler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localEulerAngles = localEuler ?? Vector3.zero;
            return go;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler ?? Vector3.zero;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>두 점을 잇는 캡슐 (팔 등).</summary>
        public static GameObject Limb(string name, Transform parent, Vector3 from, Vector3 to, float thickness, Material material)
        {
            Vector3 direction = to - from;
            GameObject go = Prim(PrimitiveType.Capsule, name, parent, (from + to) * 0.5f, new Vector3(thickness, direction.magnitude * 0.5f, thickness), material);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            return go;
        }

        public static Light AddLight(GameObject go, LightType type, Color color, float intensity, float range, LightShadows shadows)
        {
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        /// <summary>
        /// 교체용 모델 프리팹이 있으면 그것을 쓴다: 최종 에셋(Assets/LastGambleArt/Prefabs/{name}.prefab, DEVLOG 19)을 먼저,
        /// 없으면 Assets/Art/Models/{name}.prefab. 둘 다 없으면 null (코드로 만든 모델을 쓴다).
        /// </summary>
        public static GameObject InstantiateOverride(string name, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LastGambleArtSetup.PrefabDir + "/" + name + ".prefab")
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/" + name + ".prefab");
            if (prefab == null)
            {
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            return instance;
        }

        /// <summary>코드로 만든 UI는 Default 레이어라서 UI 레이어로 바꿔 준다.</summary>
        public static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        // ----------------------------------------------------------------- 직렬화 필드 연결

        public static void Wire(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = Find(so, target, property);
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireArray(Object target, string property, params Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = Find(so, target, property);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(Object target, string property, bool value)
        {
            var so = new SerializedObject(target);
            Find(so, target, property).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            Find(so, target, property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty Find(SerializedObject so, Object target, string property)
        {
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null)
            {
                throw new ArgumentException(target.GetType().Name + "에 '" + property + "' 필드가 없다.");
            }

            return prop;
        }

        // ----------------------------------------------------------------- UI

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return rect;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
        {
            return Rect(name, parent, anchor, anchor, anchor, anchoredPosition, size);
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            return Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        public static Text Label(string name, Transform parent, string content, int size, TextAnchor alignment, Color color, Vector2 anchor, Vector2 position, Vector2 boxSize, bool shadow = true)
        {
            RectTransform rect = Rect(name, parent, anchor, position, boxSize);
            return SetupText(rect.gameObject, content, size, alignment, color, shadow);
        }

        public static Text StretchLabel(string name, Transform parent, string content, int size, TextAnchor alignment, Color color, bool shadow = true)
        {
            RectTransform rect = Stretch(name, parent);
            return SetupText(rect.gameObject, content, size, alignment, color, shadow);
        }

        private static Text SetupText(GameObject go, string content, int size, TextAnchor alignment, Color color, bool shadow)
        {
            var text = go.AddComponent<Text>();
            text.font = UIFonts.Builtin;
            text.text = content;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;
            if (shadow)
            {
                var effect = go.AddComponent<Shadow>();
                effect.effectColor = new Color(0f, 0f, 0f, 0.9f);
                effect.effectDistance = new Vector2(2f, -2f);
            }

            return text;
        }

        public static Image Panel(string name, Transform parent, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Rect(name, parent, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Image StretchPanel(string name, Transform parent, Color color)
        {
            RectTransform rect = Stretch(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Button Button(string name, Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size, out Text labelText, int fontSize = 28)
        {
            RectTransform rect = Rect(name, parent, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.09f, 0.08f, 0.08f, 0.92f);
            colors.highlightedColor = new Color(0.24f, 0.18f, 0.14f, 0.96f);
            colors.pressedColor = new Color(0.38f, 0.26f, 0.18f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.05f, 0.05f, 0.05f, 0.55f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.55f, 0.44f, 0.34f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            labelText = StretchLabel("Label", rect, label, fontSize, TextAnchor.MiddleCenter, TextColor);
            return button;
        }

        // ----------------------------------------------------------------- 에셋

        public static Material GetOrCreateMaterial(string path, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        public static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        /// <summary>런타임에 만든 텍스처를 PNG 에셋으로 저장하고 로파이 설정(Point, 밉맵 없음)으로 가져온다.</summary>
        public static Texture2D SaveTexture(Texture2D texture, string path, TextureWrapMode wrap)
        {
            return SaveTexture(texture, path, wrap, false);
        }

        public static Texture2D SaveTexture(Texture2D texture, string path, TextureWrapMode wrap, bool hasAlpha)
        {
            File.WriteAllBytes(ToFullPath(path), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = wrap;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaSource = hasAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = hasAlpha;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}

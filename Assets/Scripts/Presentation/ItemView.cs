using System;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 아이템 실물 (서로 볼 수 있다, CLAUDE.md 4-8). 임시 모델은 기본 도형으로 만든다.
    /// 박카스 병은 실제 상품 디자인·로고를 따라 하지 않은 일반 갈색 병이다.
    /// </summary>
    public sealed class ItemView : MonoBehaviour
    {
        public ItemType Item { get; private set; }

        /// <param name="tint">색을 입힌 머티리얼을 돌려주는 함수 (머티리얼을 공유해 개수를 줄인다)</param>
        public static ItemView Create(Transform parent, ItemType item, Func<Color, float, Material> tint)
        {
            var root = new GameObject("Item " + item);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<ItemView>();
            view.Item = item;
            switch (item)
            {
                case ItemType.Lighter:
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.022f, 0f), new Vector3(0.024f, 0.044f, 0.012f), tint(new Color(0.55f, 0.1f, 0.08f), 0.5f));
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.024f, 0.012f, 0.012f), tint(new Color(0.6f, 0.6f, 0.62f), 0.7f));
                    break;
                case ItemType.Cigarette:
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.033f, 0f), new Vector3(0.046f, 0.066f, 0.02f), tint(new Color(0.85f, 0.84f, 0.8f), 0.2f));
                    Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.047f, 0.014f, 0.021f), tint(new Color(0.45f, 0.08f, 0.08f), 0.2f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0.01f, 0.074f, 0f), new Vector3(0.006f, 0.012f, 0.006f), tint(new Color(0.92f, 0.9f, 0.86f), 0.1f));
                    break;
                default:
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.032f, 0f), new Vector3(0.028f, 0.032f, 0.028f), tint(new Color(0.32f, 0.16f, 0.05f), 0.8f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.072f, 0f), new Vector3(0.014f, 0.01f, 0.014f), tint(new Color(0.32f, 0.16f, 0.05f), 0.8f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.084f, 0f), new Vector3(0.016f, 0.003f, 0.016f), tint(new Color(0.7f, 0.58f, 0.22f), 0.6f));
                    break;
            }

            return view;
        }

        private static void Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}

using System;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 아이템 실물 (서로 볼 수 있다, CLAUDE.md 4-8). 임시 모델은 기본 도형으로 만든다.
    /// 라이터, 담배 갑, 각성제 주사기.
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
                    // 각성제: 테이블에 눕혀 둔 주사기 (뿌연 통 + 붉은 약 + 바늘 + 밀대)
                    Quaternion lying = Quaternion.Euler(0f, 0f, 90f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.009f, 0f), new Vector3(0.016f, 0.028f, 0.016f), tint(new Color(0.78f, 0.8f, 0.76f), 0.85f), lying);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0.006f, 0.009f, 0f), new Vector3(0.012f, 0.02f, 0.012f), tint(new Color(0.55f, 0.04f, 0.04f), 0.7f), lying);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0.036f, 0.009f, 0f), new Vector3(0.0025f, 0.012f, 0.0025f), tint(new Color(0.72f, 0.72f, 0.74f), 0.9f), lying);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(-0.034f, 0.009f, 0f), new Vector3(0.006f, 0.008f, 0.006f), tint(new Color(0.85f, 0.85f, 0.82f), 0.4f), lying);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(-0.043f, 0.009f, 0f), new Vector3(0.018f, 0.0015f, 0.018f), tint(new Color(0.85f, 0.85f, 0.82f), 0.4f), lying);
                    break;
            }

            return view;
        }

        private static void Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation ?? Quaternion.identity;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}

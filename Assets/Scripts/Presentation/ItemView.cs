using System;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 아이템 실물 (서로 볼 수 있다, CLAUDE.md 4-8). 임시 모델은 기본 도형으로 만든다.
    /// 라이터, 담배 갑, 각성제 드링크병.
    /// </summary>
    public sealed class ItemView : MonoBehaviour
    {
        public ItemType Item { get; private set; }

        /// <summary>테이블 위 칸 번호. 아이템을 쓰거나 바꿔도 다른 아이템은 제자리에 있다 (플레이테스트 2차 의견).</summary>
        public int Slot { get; set; }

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
                    // 각성제: 작은 갈색 유리병 음료 (플레이테스트 2차 의견: 주사기 대신 드링크병).
                    // 실제 상품의 병 디자인·로고는 따라 하지 않는다 — 무늬 없는 띠지와 금색 뚜껑만.
                    Color glass = new Color(0.3f, 0.15f, 0.05f);
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.028f, 0.03f, 0.028f), tint(glass, 0.85f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.031f, 0f), new Vector3(0.0285f, 0.012f, 0.0285f), tint(new Color(0.82f, 0.78f, 0.66f), 0.2f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.065f, 0f), new Vector3(0.02f, 0.006f, 0.02f), tint(glass, 0.85f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.076f, 0f), new Vector3(0.013f, 0.008f, 0.013f), tint(glass, 0.85f));
                    Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.087f, 0f), new Vector3(0.015f, 0.004f, 0.015f), tint(new Color(0.72f, 0.6f, 0.24f), 0.6f));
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

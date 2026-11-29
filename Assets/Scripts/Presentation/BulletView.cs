using System;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 총알 한 발 (= 판돈, CLAUDE.md 6-2). 각자 앞에 세워 두고, 베팅하면 테이블 가운데로 눕혀 옮긴다.
    /// 기본 도형(놋쇠 탄피 + 구리 탄두)으로 만든다.
    /// </summary>
    public sealed class BulletView : MonoBehaviour
    {
        public const float Height = 0.03f;

        /// <summary>판에 이 총알을 건 자리 (판돈에 있을 때만 의미 있음).</summary>
        public Seat? Origin { get; set; }

        /// <param name="tint">색을 입힌 머티리얼을 돌려주는 함수 (머티리얼을 공유해 개수를 줄인다)</param>
        public static BulletView Create(Transform parent, Func<Color, float, Material> tint)
        {
            var root = new GameObject("Bullet");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<BulletView>();
            Material brass = tint(new Color(0.72f, 0.56f, 0.26f), 0.75f);
            Material copper = tint(new Color(0.62f, 0.33f, 0.2f), 0.6f);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.011f, 0f), new Vector3(0.0105f, 0.011f, 0.0105f), brass);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.0008f, 0f), new Vector3(0.0118f, 0.0008f, 0.0118f), brass);
            Part(PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.0235f, 0f), new Vector3(0.0092f, 0.0062f, 0.0092f), copper);
            return view;
        }

        /// <summary>판돈 자리에 눕힌 자세 (탄두가 한쪽을 향하게).</summary>
        public static Quaternion LyingRotation(float yaw)
        {
            return Quaternion.Euler(0f, yaw, 90f);
        }

        private static void Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

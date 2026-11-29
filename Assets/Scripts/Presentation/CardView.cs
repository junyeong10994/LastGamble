using System.Collections;
using LastGamble.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 카드 한 장 (얇은 판 + 앞면 쿼드 + 뒷면 쿼드). 앞면 텍스처의 위쪽이 +z(주인공 반대편)를 향한다.
    /// 뒤집힌 상태는 z축으로 180도 돌린 것이다.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        public const float Width = 0.09f;
        public const float Height = 0.126f;
        public const float Thickness = 0.0016f;

        private static readonly Quaternion FaceDown = Quaternion.Euler(0f, 0f, 180f);

        private MeshRenderer _front;
        private MeshRenderer _back;

        public Card Card { get; private set; }

        public static CardView Create(Transform parent, Card card, Material front, Material back, Material edge)
        {
            var root = new GameObject("Card " + card);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<CardView>();
            view.Card = card;
            view._front = CreatePart(PrimitiveType.Quad, "Front", root.transform, new Vector3(0f, Thickness * 0.5f + 0.0002f, 0f), new Vector3(90f, 0f, 0f), new Vector3(Width, Height, 1f), front);
            view._back = CreatePart(PrimitiveType.Quad, "Back", root.transform, new Vector3(0f, -Thickness * 0.5f - 0.0002f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(Width, Height, 1f), back);
            CreatePart(PrimitiveType.Cube, "Edge", root.transform, Vector3.zero, Vector3.zero, new Vector3(Width * 0.99f, Thickness, Height * 0.99f), edge);
            return view;
        }

        /// <summary>슬롯 회전 기준으로 앞면이 위/아래를 보게 하는 회전.</summary>
        public static Quaternion Orientation(Quaternion slotRotation, bool faceUp)
        {
            return faceUp ? slotRotation : slotRotation * FaceDown;
        }

        /// <summary>테이블 위에 놓였을 때 카드 중심 위치.</summary>
        public static Vector3 RestPosition(Transform slot, float stackOffset = 0f)
        {
            return slot.position + Vector3.up * (Thickness * 0.5f + 0.0006f + stackOffset);
        }

        public IEnumerator MoveTo(Vector3 position, Quaternion rotation, float duration, float arc)
        {
            return Tween.Move(transform, position, rotation, duration, arc);
        }

        /// <summary>제자리에서 살짝 들어 올리며 뒤집는다.</summary>
        public IEnumerator Flip(bool faceUp, float duration)
        {
            Quaternion slotRotation = transform.rotation * (IsFaceUp() ? Quaternion.identity : Quaternion.Inverse(FaceDown));
            return Tween.Move(transform, transform.position, Orientation(slotRotation, faceUp), duration, 0.06f);
        }

        public bool IsFaceUp()
        {
            return Vector3.Dot(transform.up, Vector3.up) > 0f;
        }

        private static MeshRenderer CreatePart(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = euler;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = type == PrimitiveType.Cube ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }
    }
}

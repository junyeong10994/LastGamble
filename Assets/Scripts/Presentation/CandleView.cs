using System.Collections;
using LastGamble.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastGamble.Presentation
{
    /// <summary>촛불 하나 (몸체 + 불꽃). 테이블 위 실물이 곧 목숨이자 칩이다 (CLAUDE.md 6-2, 11-2).</summary>
    public sealed class CandleView : MonoBehaviour
    {
        public const float BodyHeight = 0.08f;

        private Transform _flame;
        private Vector3 _flameScale;
        private float _seed;
        private float _pop = 1f;

        public bool Lit { get; private set; } = true;

        /// <summary>판돈에 이 촛불을 건 자리 (판돈에 있을 때만 의미 있음).</summary>
        public Seat? Origin { get; set; }

        /// <summary>불꽃 위치 (연기·불빛 연출용).</summary>
        public Vector3 FlamePosition => transform.position + Vector3.up * (BodyHeight + 0.016f);

        public static CandleView Create(Transform parent, Material wax, Material flame)
        {
            var root = new GameObject("Candle");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<CandleView>();

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, BodyHeight * 0.5f, 0f);
            body.transform.localScale = new Vector3(0.024f, BodyHeight * 0.5f, 0.024f);
            body.GetComponent<MeshRenderer>().sharedMaterial = wax;

            GameObject fire = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fire.name = "Flame";
            Destroy(fire.GetComponent<Collider>());
            fire.transform.SetParent(root.transform, false);
            fire.transform.localPosition = new Vector3(0f, BodyHeight + 0.016f, 0f);
            fire.transform.localScale = new Vector3(0.013f, 0.026f, 0.013f);
            var fireRenderer = fire.GetComponent<MeshRenderer>();
            fireRenderer.sharedMaterial = flame;
            fireRenderer.shadowCastingMode = ShadowCastingMode.Off;

            view._flame = fire.transform;
            view._flameScale = fire.transform.localScale;
            view._seed = Random.value * 50f;
            return view;
        }

        public void SetLit(bool lit)
        {
            Lit = lit;
            if (_flame != null)
            {
                _flame.gameObject.SetActive(lit);
            }
        }

        /// <summary>불꽃이 꺼지고 연기가 피어오른다.</summary>
        public void Extinguish(ParticleSystem smoke)
        {
            if (!Lit)
            {
                return;
            }

            SetLit(false);
            if (smoke != null)
            {
                var emit = new ParticleSystem.EmitParams { position = FlamePosition, applyShapeToPosition = true };
                smoke.Emit(emit, 14);
            }
        }

        /// <summary>다시 불이 붙는다 (작게 번쩍이며).</summary>
        public void Relight()
        {
            if (Lit)
            {
                return;
            }

            SetLit(true);
            _pop = 1.8f;
        }

        private void Update()
        {
            if (!Lit || _flame == null)
            {
                return;
            }

            _pop = Mathf.MoveTowards(_pop, 1f, Time.deltaTime * 3f);
            float t = Time.time * 9f;
            float noise = Mathf.PerlinNoise(_seed, t) - 0.5f;
            _flame.localScale = new Vector3(
                _flameScale.x * (1f - noise * 0.2f) * _pop,
                _flameScale.y * (1f + noise * 0.35f) * _pop,
                _flameScale.z * (1f - noise * 0.2f) * _pop);
        }
    }
}

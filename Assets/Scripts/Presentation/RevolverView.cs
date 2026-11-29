using System;
using System.Collections;
using UnityEngine;

namespace LastGamble.Presentation
{
    /// <summary>
    /// 테이블 위 6연발 리볼버 (CLAUDE.md 4-9, 6-7). 판정은 Core(Revolver, HandState.Fire)가 하고, 여기서는 결과대로 움직인다.
    /// 캐릭터 애니메이션 없이 총만 움직인다: 테이블에서 들려 상대(또는 나)를 겨누고 → 총알이 약실에 들어가고 → 실린더가 돌고 → 방아쇠.
    /// 모델은 기본 도형으로 만든다 (로컬 +Z = 총구 방향, +Y = 위).
    /// </summary>
    public sealed class RevolverView : MonoBehaviour
    {
        public const int Chambers = 6;

        /// <summary>약실 i가 맨 위(총열과 일직선)에 오는 실린더 각도. i번째 약실은 위에서 시계 방향으로 60도씩.</summary>
        private const float ChamberStep = 60f;

        private Transform _model;
        private Transform _drum;
        private Transform _hammer;
        private Transform _muzzle;
        private Light _flashLight;
        private Transform _flash;
        private readonly GameObject[] _rounds = new GameObject[Chambers];
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _drumAngle;

        /// <summary>총구 끝 (총구 불빛·연기 위치).</summary>
        public Vector3 MuzzlePosition => _muzzle.position;

        public Transform Drum => _drum;

        /// <param name="tint">색을 입힌 머티리얼을 돌려주는 함수</param>
        /// <param name="flame">총구 불꽃에 쓸 빛나는 머티리얼</param>
        public static RevolverView Create(Transform parent, Func<Color, float, Material> tint, Material flame)
        {
            var root = new GameObject("Revolver");
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<RevolverView>();
            view.Build(tint, flame);
            return view;
        }

        private void Build(Func<Color, float, Material> tint, Material flame)
        {
            Material steel = tint(new Color(0.17f, 0.17f, 0.18f), 0.62f);
            Material dark = tint(new Color(0.07f, 0.07f, 0.075f), 0.4f);
            Material grip = tint(new Color(0.27f, 0.14f, 0.07f), 0.3f);
            Material brass = tint(new Color(0.72f, 0.56f, 0.26f), 0.75f);
            Material copper = tint(new Color(0.62f, 0.33f, 0.2f), 0.6f);

            // 크기를 한 번에 키우고 줄일 수 있게 모델은 한 단계 아래에 둔다
            _model = new GameObject("Model").transform;
            _model.SetParent(transform, false);
            _model.localScale = Vector3.one * 1.25f;

            // 총열 (+Z 방향), 위쪽 리브, 가늠쇠
            Part(PrimitiveType.Cylinder, _model, new Vector3(0f, 0.013f, 0.078f), new Vector3(0.017f, 0.052f, 0.017f), Quaternion.Euler(90f, 0f, 0f), steel);
            Part(PrimitiveType.Cylinder, _model, new Vector3(0f, 0.013f, 0.131f), new Vector3(0.011f, 0.002f, 0.011f), Quaternion.Euler(90f, 0f, 0f), dark);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, 0.023f, 0.078f), new Vector3(0.007f, 0.006f, 0.104f), Quaternion.identity, steel);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, 0.028f, 0.124f), new Vector3(0.003f, 0.007f, 0.004f), Quaternion.identity, steel);
            // 총열 아래 이젝터 막대
            Part(PrimitiveType.Cylinder, _model, new Vector3(0f, -0.001f, 0.06f), new Vector3(0.008f, 0.03f, 0.008f), Quaternion.Euler(90f, 0f, 0f), steel);

            // 몸통 (실린더를 감싸는 틀)
            Part(PrimitiveType.Cube, _model, new Vector3(0f, 0.025f, 0.0f), new Vector3(0.02f, 0.008f, 0.056f), Quaternion.identity, steel);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, -0.016f, 0.0f), new Vector3(0.02f, 0.008f, 0.056f), Quaternion.identity, steel);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, 0.004f, -0.03f), new Vector3(0.02f, 0.046f, 0.012f), Quaternion.identity, steel);

            // 실린더 (드럼): 6개 약실. 장전한 약실에는 뒤에서 탄피, 앞에서 탄두가 보인다
            _drum = new GameObject("Drum").transform;
            _drum.SetParent(_model, false);
            _drum.localPosition = new Vector3(0f, 0.004f, 0.0f);
            Part(PrimitiveType.Cylinder, _drum, Vector3.zero, new Vector3(0.038f, 0.022f, 0.038f), Quaternion.Euler(90f, 0f, 0f), steel);
            for (int i = 0; i < Chambers; i++)
            {
                Vector2 offset = ChamberOffset(i) * 0.0115f;
                Part(PrimitiveType.Cylinder, _drum, new Vector3(offset.x, offset.y, 0.0222f), new Vector3(0.0085f, 0.0008f, 0.0085f), Quaternion.Euler(90f, 0f, 0f), dark);
                Part(PrimitiveType.Cylinder, _drum, new Vector3(offset.x, offset.y, -0.0222f), new Vector3(0.0085f, 0.0008f, 0.0085f), Quaternion.Euler(90f, 0f, 0f), dark);
                var round = new GameObject("Round" + i);
                round.transform.SetParent(_drum, false);
                Part(PrimitiveType.Cylinder, round.transform, new Vector3(offset.x, offset.y, -0.0228f), new Vector3(0.0092f, 0.0012f, 0.0092f), Quaternion.Euler(90f, 0f, 0f), brass);
                Part(PrimitiveType.Sphere, round.transform, new Vector3(offset.x, offset.y, 0.0225f), new Vector3(0.0072f, 0.0072f, 0.004f), Quaternion.identity, copper);
                round.SetActive(false);
                _rounds[i] = round;
            }

            // 공이치기 (뒤쪽 위, 당기면 뒤로 젖혀진다)
            _hammer = new GameObject("Hammer").transform;
            _hammer.SetParent(_model, false);
            _hammer.localPosition = new Vector3(0f, 0.022f, -0.035f);
            Part(PrimitiveType.Cube, _hammer, new Vector3(0f, 0.006f, -0.002f), new Vector3(0.006f, 0.014f, 0.008f), Quaternion.identity, dark);

            // 손잡이 (뒤로 기울어짐), 방아쇠, 방아쇠울
            Part(PrimitiveType.Cube, _model, new Vector3(0f, -0.04f, -0.046f), new Vector3(0.021f, 0.062f, 0.027f), Quaternion.Euler(-18f, 0f, 0f), grip);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, -0.026f, -0.008f), new Vector3(0.004f, 0.016f, 0.004f), Quaternion.Euler(12f, 0f, 0f), dark);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, -0.037f, -0.004f), new Vector3(0.004f, 0.003f, 0.032f), Quaternion.identity, steel);
            Part(PrimitiveType.Cube, _model, new Vector3(0f, -0.029f, 0.011f), new Vector3(0.004f, 0.017f, 0.003f), Quaternion.identity, steel);

            // 총구 끝, 불꽃, 불빛
            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(_model, false);
            _muzzle.localPosition = new Vector3(0f, 0.013f, 0.136f);
            _flash = Part(PrimitiveType.Sphere, _muzzle, new Vector3(0f, 0f, 0.012f), new Vector3(0.03f, 0.03f, 0.05f), Quaternion.identity, flame).transform;
            _flash.gameObject.SetActive(false);
            _flashLight = _muzzle.gameObject.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1f, 0.78f, 0.45f);
            _flashLight.range = 2.2f;
            _flashLight.intensity = 0f;
            _flashLight.shadows = LightShadows.None;
        }

        private static Vector2 ChamberOffset(int index)
        {
            float angle = (90f - index * ChamberStep) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        // ------------------------------------------------------------------ 자리

        /// <summary>테이블 위 쉬는 자리 (눕혀 둔 자세).</summary>
        public void SetRest(Vector3 position, Quaternion rotation)
        {
            _restPosition = position;
            _restRotation = rotation;
        }

        /// <summary>바로 쉬는 자리로 (승부 시작·안전장치). 약실을 비운다.</summary>
        public void SnapToRest()
        {
            transform.SetPositionAndRotation(_restPosition, _restRotation);
            transform.localScale = Vector3.one;
            ClearRounds();
            SetDrumAngle(0f);
            _hammer.localRotation = Quaternion.identity;
        }

        /// <summary>테이블에서 들어 position에서 target을 겨눈다. scale로 멀리 있을 때(상대가 들 때) 잘 보이게 키운다.</summary>
        public IEnumerator RaiseAndAim(Vector3 position, Vector3 target, float duration, float scale = 1f)
        {
            Quaternion aim = Quaternion.LookRotation(target - position, Vector3.up);
            Vector3 lift = Vector3.Lerp(transform.position, position, 0.5f) + Vector3.up * 0.12f;
            Vector3 start = transform.position;
            Quaternion startRotation = transform.rotation;
            Vector3 startScale = transform.localScale;
            yield return Animate(duration, k =>
            {
                float e = Smooth(k);
                // 위로 들어 올린 뒤 겨누는 곳으로 (짧은 곡선)
                Vector3 a = Vector3.Lerp(start, lift, e);
                Vector3 b = Vector3.Lerp(lift, position, e);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, e), Quaternion.Slerp(startRotation, aim, e));
                transform.localScale = Vector3.Lerp(startScale, Vector3.one * scale, e);
            });
        }

        /// <summary>테이블 위 쉬는 자리로 내려놓는다. 약실을 비운다 (넣은 총알은 사라진다).</summary>
        public IEnumerator Lower(float duration)
        {
            Vector3 start = transform.position;
            Quaternion startRotation = transform.rotation;
            Vector3 startScale = transform.localScale;
            yield return Animate(duration, k =>
            {
                float e = Smooth(k);
                transform.SetPositionAndRotation(Vector3.Lerp(start, _restPosition, e), Quaternion.Slerp(startRotation, _restRotation, e));
                transform.localScale = Vector3.Lerp(startScale, Vector3.one, e);
            });

            ClearRounds();
            _hammer.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ 장전·회전·방아쇠

        /// <summary>약실의 월드 위치 (테이블의 총알이 날아 들어가는 곳).</summary>
        public Vector3 GetChamberPosition(int index)
        {
            Vector2 offset = ChamberOffset(index) * 0.0115f;
            return _drum.TransformPoint(new Vector3(offset.x, offset.y, -0.03f));
        }

        /// <summary>약실 하나에 총알이 들어간다 (탄피·탄두가 보이게).</summary>
        public void ShowRound(int index)
        {
            if (index >= 0 && index < Chambers)
            {
                _rounds[index].SetActive(true);
            }
        }

        public void ClearRounds()
        {
            foreach (GameObject round in _rounds)
            {
                if (round != null)
                {
                    round.SetActive(false);
                }
            }
        }

        /// <summary>실린더를 빠르게 돌렸다가 startChamber가 총열 앞(맨 위)에 오도록 멈춘다.</summary>
        public IEnumerator Spin(float duration, int startChamber)
        {
            float from = _drumAngle;
            float target = startChamber * ChamberStep;
            // 적어도 세 바퀴 돌고 멈춘다
            float to = target + 360f * (3 + Mathf.CeilToInt((from - target) / 360f));
            yield return Animate(duration, k =>
            {
                float e = 1f - Mathf.Pow(1f - k, 3f);
                SetDrumAngle(Mathf.Lerp(from, to, e));
            });

            SetDrumAngle(target);
        }

        /// <summary>공이치기를 젖힌다 (방아쇠 직전의 긴장).</summary>
        public IEnumerator Cock(float duration)
        {
            Quaternion from = _hammer.localRotation;
            Quaternion to = Quaternion.Euler(-38f, 0f, 0f);
            yield return Animate(duration, k => _hammer.localRotation = Quaternion.Slerp(from, to, Smooth(k)));
        }

        /// <summary>
        /// 방아쇠: 공이치기가 내려치고, 총알이 있으면 총구 불꽃과 반동, 없으면 딸깍. 그 약실의 총알은 사라진다.
        /// 다음 약실로 실린더가 한 칸 돈다 (각성제의 두 번째 방아쇠는 다시 돌리지 않는다).
        /// </summary>
        public IEnumerator Fire(bool live, int chamber)
        {
            _hammer.localRotation = Quaternion.identity;
            if (!live)
            {
                yield return Animate(0.12f, k => _model.localRotation = Quaternion.Euler(-2f * Mathf.Sin(k * Mathf.PI), 0f, 0f));
                yield return AdvanceChamber(0.18f);
                yield break;
            }

            if (chamber >= 0 && chamber < Chambers)
            {
                _rounds[chamber].SetActive(false);
            }

            _flash.gameObject.SetActive(true);
            _flashLight.intensity = 9f;
            Vector3 basePosition = _model.localPosition;
            yield return Animate(0.07f, k =>
            {
                _model.localRotation = Quaternion.Euler(-28f * k, 0f, 0f);
                _model.localPosition = basePosition + new Vector3(0f, 0.01f * k, -0.035f * k);
            });

            _flash.gameObject.SetActive(false);
            yield return Animate(0.32f, k =>
            {
                float e = Smooth(k);
                _flashLight.intensity = 9f * (1f - k) * (1f - k);
                _model.localRotation = Quaternion.Euler(-28f * (1f - e), 0f, 0f);
                _model.localPosition = basePosition + new Vector3(0f, 0.01f * (1f - e), -0.035f * (1f - e));
            });

            _flashLight.intensity = 0f;
            _model.localRotation = Quaternion.identity;
            _model.localPosition = basePosition;
            yield return AdvanceChamber(0.18f);
        }

        private IEnumerator AdvanceChamber(float duration)
        {
            float from = _drumAngle;
            float to = from + ChamberStep;
            yield return Animate(duration, k => SetDrumAngle(Mathf.Lerp(from, to, Smooth(k))));
            SetDrumAngle(to);
        }

        private void SetDrumAngle(float angle)
        {
            _drumAngle = angle;
            _drum.localRotation = Quaternion.Euler(0f, 0f, angle); // +60도마다 다음 약실이 맨 위로 온다
        }

        // ------------------------------------------------------------------ 도우미

        private static IEnumerator Animate(float duration, Action<float> apply)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                apply(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            apply(1f);
        }

        private static float Smooth(float k)
        {
            return k * k * (3f - 2f * k);
        }

        private static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }
    }
}

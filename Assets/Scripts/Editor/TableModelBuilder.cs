using System.Collections.Generic;
using UnityEngine;
using static LastGamble.EditorTools.BuildUtil;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 타원형(스타디움) 포커 테이블과 매달린 조명 (플레이테스트 피드백: 참고 사진 느낌으로, 더 어둡고 칙칙하게).
    /// 녹색 펠트(얼룩·담뱃불 자국·흐릿한 경기선), 낡은 가죽 레일, 어두운 나무 옆판, 트레슬(받침대) 다리.
    /// </summary>
    internal static class TableModelBuilder
    {
        /// <summary>펠트 가운데 직선 구간의 절반 길이 (x).</summary>
        public const float HalfStraight = 0.32f;

        /// <summary>펠트 양 끝 반원의 반지름 (= 펠트의 z 반폭).</summary>
        public const float Radius = 0.55f;

        public const float RailRadius = 0.042f;

        /// <summary>펠트 영역 (x, z). 펠트 텍스처 좌표의 기준.</summary>
        public static Rect FeltBounds => new Rect(-(HalfStraight + Radius), -Radius, 2f * (HalfStraight + Radius), 2f * Radius);

        public static Transform Build(Transform parent, GameArt art, float surfaceY)
        {
            Transform table = Empty("Table", parent, Vector3.zero).transform;

            // 펠트 (카드·촛불이 놓이는 면)
            List<Vector3> felt = MeshKit.StadiumOutline(HalfStraight, Radius, surfaceY - 0.0012f, 18);
            MeshKit.Place("Felt", table, MeshKit.Save(MeshKit.FlatPolygon("Table_Felt", felt, FeltBounds), "Table_Felt"), art.Felt, Vector3.zero, castShadows: false);

            // 가죽 레일 (가장자리를 두른 둥근 쿠션)
            float railY = surfaceY + 0.016f;
            List<Vector3> railPath = MeshKit.StadiumOutline(HalfStraight, Radius + 0.034f, railY, 18);
            var railRadii = new List<float>();
            foreach (Vector3 _ in railPath)
            {
                railRadii.Add(RailRadius);
            }

            MeshKit.Place("Rail", table, MeshKit.Save(MeshKit.Tube("Table_Rail", railPath, railRadii, 10, false, false, true, 18f), "Table_Rail"), art.RailLeather, Vector3.zero);

            // 레일 위 놋쇠 컵받침 (빛바랜 동그라미)
            float railTop = railY + RailRadius - 0.004f;
            Mesh disc = MeshKit.Save(MeshKit.Lathe("Table_Holder", new[]
            {
                new MeshKit.Ring(0f, 0.026f, 0.026f),
                new MeshKit.Ring(0.004f, 0.026f, 0.026f),
                new MeshKit.Ring(0.004f, 0.018f, 0.018f),
                new MeshKit.Ring(0.001f, 0.016f, 0.016f),
            }, 12, false, true), "Table_Holder");
            float[] angles = { -50f, 0f, 50f, 130f, 180f, 230f };
            for (int i = 0; i < angles.Length; i++)
            {
                float rad = angles[i] * Mathf.Deg2Rad;
                float cx = Mathf.Cos(rad) >= 0f ? HalfStraight : -HalfStraight;
                var p = new Vector3(cx + Mathf.Cos(rad) * (Radius + 0.034f), railTop, Mathf.Sin(rad) * (Radius + 0.034f));
                MeshKit.Place("CupHolder" + i, table, disc, art.Brass, p, castShadows: false);
            }

            // 옆판과 밑판
            float apronBottom = surfaceY - 0.085f;
            List<Vector3> apron = MeshKit.StadiumOutline(HalfStraight, Radius + 0.03f, 0f, 18);
            MeshKit.Place("Apron", table, MeshKit.Save(MeshKit.Wall("Table_Apron", apron, railY, apronBottom, 3f), "Table_Apron"), art.TableWood, Vector3.zero);
            List<Vector3> under = MeshKit.StadiumOutline(HalfStraight, Radius + 0.03f, apronBottom, 18);
            MeshKit.Place("Underside", table, MeshKit.Save(MeshKit.FlatPolygon("Table_Underside", under, FeltBounds, true), "Table_Underside"), art.TableWood, Vector3.zero);

            // 트레슬 다리 두 개 + 가로대
            float legTop = apronBottom;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.52f;
                Prim(PrimitiveType.Cube, "Post", table, new Vector3(x, (legTop + 0.07f) * 0.5f, 0f), new Vector3(0.09f, legTop - 0.07f, 0.16f), art.TableWood);
                Prim(PrimitiveType.Cube, "Foot", table, new Vector3(x, 0.035f, 0f), new Vector3(0.12f, 0.07f, 0.72f), art.TableWood);
                Prim(PrimitiveType.Cube, "Cleat", table, new Vector3(x, legTop - 0.025f, 0f), new Vector3(0.1f, 0.05f, 0.66f), art.TableWood);
            }

            Prim(PrimitiveType.Cube, "Stretcher", table, new Vector3(0f, 0.26f, 0f), new Vector3(1.0f, 0.07f, 0.06f), art.TableWood);
            return table;
        }

        /// <summary>
        /// 테이블 위에 낮게 매달린 조명 (플레이테스트 피드백: 조명을 내려 화면 위쪽에 살짝 보이게).
        /// 갓 아랫단이 shadeBottomY에 오고, 그 아래로 스포트라이트가 테이블을 비춘다.
        /// </summary>
        public static Light BuildLamp(Transform parent, GameArt art, Vector3 position, float shadeBottomY, out GameObject lampRoot)
        {
            Transform lamp = Empty("Lamp", parent, new Vector3(position.x, shadeBottomY, position.z)).transform;
            lampRoot = lamp.gameObject;
            Prim(PrimitiveType.Cylinder, "Cord", lamp, new Vector3(0f, 0.75f, 0f), new Vector3(0.008f, 0.62f, 0.008f), art.Metal);

            var shadeRings = new[]
            {
                new MeshKit.Ring(0f, 0.2f, 0.2f),
                new MeshKit.Ring(0.012f, 0.195f, 0.195f),
                new MeshKit.Ring(0.06f, 0.14f, 0.14f),
                new MeshKit.Ring(0.1f, 0.08f, 0.08f),
                new MeshKit.Ring(0.13f, 0.045f, 0.045f),
                new MeshKit.Ring(0.15f, 0.03f, 0.03f),
            };
            MeshKit.Place("Shade", lamp, MeshKit.Save(MeshKit.Lathe("Lamp_Shade", shadeRings, 20, false, true), "Lamp_Shade"), art.LampShade, Vector3.zero);

            // 갓 안쪽: 전구 빛을 받아 따뜻하게 빛나는 면 (바깥보다 약간 작게, 안쪽을 본다)
            var innerRings = new MeshKit.Ring[shadeRings.Length];
            for (int i = 0; i < shadeRings.Length; i++)
            {
                innerRings[i] = new MeshKit.Ring(shadeRings[i].Y + 0.002f, shadeRings[i].Rx - 0.004f, shadeRings[i].Rz - 0.004f);
            }

            Mesh inner = MeshKit.Lathe("Lamp_ShadeInner", innerRings, 20, false, false);
            MeshKit.FlipFaces(inner);
            MeshKit.Place("ShadeInner", lamp, MeshKit.Save(inner, "Lamp_ShadeInner"), art.LampInner, Vector3.zero, castShadows: false);

            GameObject bulb = Prim(PrimitiveType.Sphere, "Bulb", lamp, new Vector3(0f, 0.035f, 0f), new Vector3(0.07f, 0.075f, 0.07f), art.Bulb);
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject spot = Empty("SpotLight", lamp, new Vector3(0f, 0.01f, 0f), new Vector3(90f, 0f, 0f));
            Light spotLight = AddLight(spot, LightType.Spot, new Color(1f, 0.82f, 0.62f), 1.75f, 3f, LightShadows.Soft);
            spotLight.spotAngle = 104f;
            spotLight.innerSpotAngle = 56f;
            spotLight.shadowStrength = 0.85f;
            spotLight.shadowNearPlane = 0.05f;
            return spotLight;
        }

        // ------------------------------------------------------------------ 텍스처

        /// <summary>어둡고 칙칙한 녹색 펠트: 얼룩, 담뱃불 자국, 촛농, 흐릿한 경기선과 카드 자리.</summary>
        public static Texture2D PaintFelt()
        {
            const int w = 256;
            const int h = 162;
            Rect bounds = FeltBounds;
            var paint = new PaintKit(w, h, 3101);
            paint.Fill(PaintKit.C(26, 44, 32));
            paint.Noise(0.13f);
            paint.Mottle(28, 4, 16, 0.72f, 1.08f);

            Vector2Int ToPixel(float x, float z) => new Vector2Int(
                Mathf.RoundToInt((x - bounds.xMin) / bounds.width * (w - 1)),
                Mathf.RoundToInt((z - bounds.yMin) / bounds.height * (h - 1)));

            // 흐릿한 경기선 (안쪽 타원)
            Color32 line = PaintKit.C(78, 92, 58);
            List<Vector3> track = MeshKit.StadiumOutline(HalfStraight, Radius - 0.17f, 0f, 60);
            for (int i = 0; i < track.Count; i++)
            {
                Vector3 a = track[i];
                Vector3 b = track[(i + 1) % track.Count];
                Vector2Int pa = ToPixel(a.x, a.z);
                Vector2Int pb = ToPixel(b.x, b.z);
                paint.Line(pa.x, pa.y, pb.x, pb.y, line, paint.Range(0.35f, 0.6f));
            }

            // 카드 자리 (주인공·상대·공용 카드) — 거의 지워진 사각형
            void Box(float cx, float cz, float halfW, float halfH)
            {
                Vector2Int p0 = ToPixel(cx - halfW, cz - halfH);
                Vector2Int p1 = ToPixel(cx + halfW, cz + halfH);
                paint.Line(p0.x, p0.y, p1.x, p0.y, line, 0.3f);
                paint.Line(p0.x, p1.y, p1.x, p1.y, line, 0.3f);
                paint.Line(p0.x, p0.y, p0.x, p1.y, line, 0.3f);
                paint.Line(p1.x, p0.y, p1.x, p1.y, line, 0.3f);
            }

            Box(0f, -0.3f, 0.15f, 0.095f);
            Box(0f, 0.3f, 0.15f, 0.095f);
            Box(0f, 0f, 0.065f, 0.085f);

            // 술·피 얼룩, 담뱃불 자국, 촛농
            for (int i = 0; i < 7; i++)
            {
                Vector2Int p = ToPixel(paint.Range(bounds.xMin + 0.15f, bounds.xMax - 0.15f), paint.Range(bounds.yMin + 0.1f, bounds.yMax - 0.1f));
                paint.Splatter(p.x, p.y, paint.RangeInt(2, 5), PaintKit.C(52, 22, 20), paint.Range(0.35f, 0.6f), 0);
            }

            for (int i = 0; i < 9; i++)
            {
                Vector2Int p = ToPixel(paint.Range(bounds.xMin + 0.1f, bounds.xMax - 0.1f), paint.Range(bounds.yMin + 0.08f, bounds.yMax - 0.08f));
                paint.Ellipse(p.x, p.y, 1, 1, PaintKit.C(8, 8, 6), 0.85f);
                paint.SoftEllipse(p.x, p.y, 3, 2, PaintKit.C(20, 18, 12), 0.5f);
            }

            foreach (Vector2 wax in new[] { new Vector2(-0.44f, -0.36f), new Vector2(0.44f, 0.36f), new Vector2(-0.24f, 0f) })
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2Int p = ToPixel(wax.x + paint.Range(-0.12f, 0.12f), wax.y + paint.Range(-0.06f, 0.06f));
                    paint.SoftEllipse(p.x, p.y, 2, 2, PaintKit.C(150, 138, 104), paint.Range(0.4f, 0.7f));
                }
            }

            // 가장자리일수록 더 낡고 어둡게
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = bounds.xMin + x / (float)(w - 1) * bounds.width;
                    float pz = bounds.yMin + y / (float)(h - 1) * bounds.height;
                    float dx = Mathf.Max(0f, Mathf.Abs(px) - HalfStraight);
                    float edge = Mathf.Sqrt(dx * dx + pz * pz) / Radius;
                    paint.Scale(x, y, Mathf.Lerp(1f, 0.62f, Mathf.SmoothStep(0.7f, 1f, edge)));
                }
            }

            paint.Grime(PaintKit.C(10, 14, 10), 0.05f, 0.5f);
            return paint.ToTexture("Felt");
        }

        /// <summary>갈라지고 닳은 검붉은 가죽 (레일).</summary>
        public static Texture2D PaintRailLeather()
        {
            var paint = new PaintKit(64, 32, 707);
            paint.Fill(PaintKit.C(36, 25, 22));
            paint.Noise(0.12f);
            paint.Mottle(10, 2, 6, 0.75f, 1.25f);
            for (int i = 0; i < 14; i++)
            {
                float x = paint.Range(0, 64);
                float y = paint.Range(0, 32);
                paint.Line(x, y, x + paint.Range(-6f, 6f), y + paint.Range(-3f, 3f), PaintKit.C(14, 10, 9), 0.8f);
            }

            paint.Grime(PaintKit.C(70, 60, 50), 0.03f, 0.5f);
            return paint.ToTexture("RailLeather");
        }
    }
}

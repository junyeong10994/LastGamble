using System.Collections.Generic;
using UnityEngine;
using static LastGamble.EditorTools.BuildUtil;
using Ring = LastGamble.EditorTools.MeshKit.Ring;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 인물 모델을 코드로 만든다 (플레이테스트 피드백: 참고 사진 느낌의 공포 캐릭터, 의자에 앉은 자세).
    /// 회전체(몸통·머리·후드) + 관(팔·다리·손가락) + 코드로 그린 픽셀 텍스처(얼굴·옷 무늬·핏자국).
    /// 앉은 자세의 기준: 의자 가운데 바닥이 원점, +z가 테이블 쪽. 의자 앉는 면 높이 0.47m.
    /// </summary>
    internal static class CharacterModelBuilder
    {
        public const float SeatHeight = 0.47f;

        /// <summary>몸통 세로 비율 (설계값 0.47~1.37m를 실제 앉은키에 맞게 줄인다. 텍스처는 설계값 기준).</summary>
        public const float TorsoScale = 0.8f;

        /// <summary>앉은 인물의 머리 중심 (눈높이가 주인공 시점보다 조금 높아 내려다보는 느낌).</summary>
        public static readonly Vector3 SeatedHead = new Vector3(0f, 1.345f, 0.085f);

        /// <summary>설계 높이(텍스처 기준)를 실제 몸통 높이로.</summary>
        private static float S(float designY) => SeatHeight + (designY - SeatHeight) * TorsoScale;

        private sealed class Kit
        {
            public CharacterKind Kind;
            public Material Face;
            public Material Body;
            public Material Sleeve;
            public Material Hair;
            public Material Skin;
            public Material Pants;
            public Material Apron;
            public Material Gold;
            public Material Pearl;
            public Material Void;
            public Material EyeGlow;
            public float Width = 1f;
        }

        private static readonly Dictionary<CharacterKind, Kit> s_kits = new Dictionary<CharacterKind, Kit>();

        /// <summary>새로 빌드할 때마다 텍스처·머티리얼을 다시 만든다 (같은 경로면 GUID 유지).</summary>
        public static void ResetCache()
        {
            s_kits.Clear();
        }

        private static Kit GetKit(CharacterKind kind, GameArt art)
        {
            if (s_kits.TryGetValue(kind, out Kit kit))
            {
                return kit;
            }

            string id = kind.ToString();
            string dir = GameArtBuilder.TexturesDir + "/Characters";
            EnsureFolder(dir);
            kit = new Kit
            {
                Kind = kind,
                Face = GameArtBuilder.TexturedLit("LG_" + id + "_Face", SaveTexture(CharacterArt.PaintFace(kind), dir + "/" + id + "_Face.png", TextureWrapMode.Repeat), 0.2f),
                Body = GameArtBuilder.TexturedLit("LG_" + id + "_Body", SaveTexture(CharacterArt.PaintTorso(kind), dir + "/" + id + "_Body.png", TextureWrapMode.Repeat), 0.12f),
                Sleeve = GameArtBuilder.TexturedLit("LG_" + id + "_Sleeve", SaveTexture(CharacterArt.PaintSleeve(kind), dir + "/" + id + "_Sleeve.png", TextureWrapMode.Repeat), 0.12f),
                Hair = GameArtBuilder.TexturedLit("LG_" + id + "_Hair", SaveTexture(CharacterArt.PaintHair(kind), dir + "/" + id + "_Hair.png", TextureWrapMode.Repeat), 0.25f),
                Pants = GameArtBuilder.TexturedLit("LG_" + id + "_Pants", SaveTexture(CharacterArt.PaintPants(kind), dir + "/" + id + "_Pants.png", TextureWrapMode.Repeat), 0.1f),
                Skin = GameArtBuilder.Solid("LG_" + id + "_Skin", CharacterArt.SkinColor(kind) * 0.82f, 0.2f),
                Gold = GameArtBuilder.Solid("LG_Gold", new Color(0.62f, 0.48f, 0.16f), 0.6f, 0.8f),
                Pearl = GameArtBuilder.Solid("LG_Pearl", new Color(0.86f, 0.84f, 0.78f), 0.7f),
                Void = art.Void,
                EyeGlow = art.EyeGlow,
                Width = kind == CharacterKind.Player3 ? 1.12f : kind == CharacterKind.Player4 ? 0.95f : kind == CharacterKind.Reaper ? 1.18f : 1f,
            };

            if (kind == CharacterKind.Reaper)
            {
                GameArtBuilder.DoubleSided(kit.Body);
                GameArtBuilder.DoubleSided(kit.Sleeve);
            }

            if (kind == CharacterKind.Player2)
            {
                kit.Apron = GameArtBuilder.DoubleSided(GameArtBuilder.TexturedLit("LG_Player2_Apron", SaveTexture(CharacterArt.PaintApron(), dir + "/Player2_Apron.png", TextureWrapMode.Repeat), 0.08f));
            }

            s_kits[kind] = kit;
            return kit;
        }

        private static Mesh Save(Mesh mesh, CharacterKind kind, string part)
        {
            return MeshKit.Save(mesh, kind + "_" + part);
        }

        // ------------------------------------------------------------------ 의자

        /// <summary>등받이가 어깨 위로 솟은 낡은 나무 의자 (정면에서도 앉아 있는 모습이 보이도록 등받이 기둥이 어깨 양옆·위로 보인다).</summary>
        public static Transform BuildChair(Transform parent, GameArt art)
        {
            Transform chair = Empty("Chair", parent, Vector3.zero).transform;
            Material wood = art.DarkWood;
            const float postX = 0.265f;
            const float postTop = 1.36f;
            Prim(PrimitiveType.Cube, "Seat", chair, new Vector3(0f, SeatHeight - 0.02f, -0.02f), new Vector3(0.56f, 0.045f, 0.46f), wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Prim(PrimitiveType.Cube, "FrontLeg", chair, new Vector3(side * 0.25f, (SeatHeight - 0.04f) * 0.5f, 0.18f), new Vector3(0.045f, SeatHeight - 0.04f, 0.045f), wood);
                Prim(PrimitiveType.Cube, "BackPost", chair, new Vector3(side * postX, postTop * 0.5f, -0.235f), new Vector3(0.05f, postTop, 0.05f), wood, new Vector3(-5f, 0f, 0f));
                Prim(PrimitiveType.Sphere, "PostCap", chair, new Vector3(side * postX, postTop + 0.02f, -0.295f), new Vector3(0.065f, 0.06f, 0.065f), wood);
            }

            Prim(PrimitiveType.Cube, "TopRail", chair, new Vector3(0f, postTop - 0.06f, -0.29f), new Vector3(postX * 2f, 0.09f, 0.04f), wood, new Vector3(-5f, 0f, 0f));
            Prim(PrimitiveType.Cube, "MidRail", chair, new Vector3(0f, 0.92f, -0.26f), new Vector3(postX * 2f, 0.045f, 0.035f), wood, new Vector3(-5f, 0f, 0f));
            Prim(PrimitiveType.Cube, "SlatL", chair, new Vector3(-0.08f, 1.1f, -0.272f), new Vector3(0.045f, 0.34f, 0.025f), wood, new Vector3(-5f, 0f, 0f));
            Prim(PrimitiveType.Cube, "SlatR", chair, new Vector3(0.08f, 1.1f, -0.272f), new Vector3(0.045f, 0.34f, 0.025f), wood, new Vector3(-5f, 0f, 0f));
            Prim(PrimitiveType.Cube, "Stretcher", chair, new Vector3(0f, 0.16f, -0.02f), new Vector3(0.5f, 0.03f, 0.03f), wood);
            return chair;
        }

        // ------------------------------------------------------------------ 앉은 인물

        /// <summary>의자에 앉아 테이블에 팔을 올린 인물. withChair면 의자도 함께 만든다 (타이틀 캐릭터 소개용).</summary>
        public static GameObject BuildSeated(CharacterKind kind, string name, Transform parent, GameArt art, bool withChair)
        {
            Kit kit = GetKit(kind, art);
            Transform root = Empty(name, parent, Vector3.zero).transform;
            if (withChair)
            {
                BuildChair(root, art);
            }

            if (kind == CharacterKind.Reaper)
            {
                BuildSeatedReaper(kit, root);
                return root.gameObject;
            }

            float w = kit.Width;
            MeshKit.Place("Torso", root, Save(MeshKit.Lathe("Torso", TorsoRings(kind, w), 24, true, true), kind, "Torso"), kit.Body, Vector3.zero);
            if (kind == CharacterKind.Player2)
            {
                // 앞치마: 몸통 앞쪽만 감싼 얇은 천
                var apronRings = new List<Ring>();
                foreach (Ring ring in TorsoRings(kind, w))
                {
                    if (ring.Y <= S(1.16f))
                    {
                        apronRings.Add(new Ring(ring.Y, ring.Rx * 1.04f, ring.Rz * 1.06f, ring.Cx, ring.Cz));
                    }
                }

                MeshKit.Place("Apron", root, Save(MeshKit.Lathe("Apron", apronRings, 12, false, false, null, 0.37f, 0.63f), kind, "Apron"), kit.Apron, Vector3.zero);
            }

            if (kind == CharacterKind.Player3)
            {
                // 수카잔 깃 (고무단) + 금목걸이
                MeshKit.Place("Collar", root, Save(MeshKit.Lathe("Collar", new[]
                {
                    new Ring(S(1.31f), 0.092f, 0.074f, 0f, 0.068f),
                    new Ring(S(1.36f), 0.075f, 0.064f, 0f, 0.07f),
                    new Ring(S(1.4f), 0.066f, 0.058f, 0f, 0.072f),
                }, 16, false, false, null, 0.58f, 1.42f), kind, "Collar"), kit.Sleeve, Vector3.zero);
                var chain = new List<Vector3>();
                var chainRadii = new List<float>();
                IReadOnlyList<Ring> torsoRings = TorsoRings(kind, w);
                for (int i = 0; i <= 12; i++)
                {
                    float t = Mathf.Lerp(-1f, 1f, i / 12f);
                    float x = t * 0.06f;
                    float y = S(1.335f - 0.075f * (1f - t * t));
                    chain.Add(new Vector3(x, y, SurfaceZ(torsoRings, x, y) + 0.006f));
                    chainRadii.Add(0.0045f);
                }

                MeshKit.Place("Chain", root, Save(MeshKit.Tube("Chain", chain, chainRadii, 6, true, true), kind, "Chain"), kit.Gold, Vector3.zero, castShadows: false);
            }

            BuildNeckAndHead(kit, root, SeatedHead, kind == CharacterKind.Player2 ? new Vector3(4f, 0f, -7f) : kind == CharacterKind.Player3 ? new Vector3(-3f, 6f, 3f) : new Vector3(6f, -4f, 0f));

            // 팔: 어깨 → 팔꿈치 → 테이블 레일 위 → 펠트 위의 손
            // 플레이테스트 2차 의견 (손이 책상을 뚫음): 손을 펠트(0.768)보다 1.5cm 위, 팔뚝을 레일 꼭대기(0.826)보다 위로 올렸다
            float sleeveRadius = kind == CharacterKind.Player3 ? 0.056f : 0.047f;
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                var path = new List<Vector3>
                {
                    new Vector3(side * 0.19f * w, S(1.25f), 0.06f),
                    new Vector3(side * 0.228f * w, S(1.08f), 0.1f),
                    new Vector3(side * 0.24f * w, 0.905f, 0.2f),
                    new Vector3(side * 0.205f, 0.886f, 0.33f),
                    new Vector3(side * 0.17f, 0.878f, 0.45f),
                };
                var radii = new List<float> { sleeveRadius * 1.05f, sleeveRadius, sleeveRadius * 0.92f, sleeveRadius * 0.82f, sleeveRadius * 0.74f };
                MeshKit.Place("Arm" + label, root, Save(MeshKit.Tube("Arm" + label, path, radii, 10, true, true), kind, "Arm" + label), kit.Sleeve, Vector3.zero);
                BuildHand(kit, root, "Hand" + label, new Vector3(side * 0.16f, 0.8f, 0.53f), side * 8f, kind == CharacterKind.Player4 ? 1.12f : 1f, kind == CharacterKind.Player4 && side > 0);
            }

            BuildSeatedLegs(kit, root);
            return root.gameObject;
        }

        private static IReadOnlyList<Ring> TorsoRings(CharacterKind kind, float w)
        {
            float bust = kind == CharacterKind.Player2 ? 1.12f : 1f;
            return new[]
            {
                new Ring(S(0.47f), 0.165f * w, 0.13f, 0f, -0.03f),
                new Ring(S(0.58f), 0.16f * w, 0.12f, 0f, -0.02f),
                new Ring(S(0.72f), 0.15f * w, 0.105f, 0f, 0f),
                new Ring(S(0.88f), 0.158f * w, 0.11f * bust, 0f, 0.02f),
                new Ring(S(1.02f), 0.172f * w, 0.118f * bust, 0f, 0.04f),
                new Ring(S(1.14f), 0.185f * w, 0.116f, 0f, 0.05f),
                new Ring(S(1.24f), 0.198f * w, 0.108f, 0f, 0.055f),
                new Ring(S(1.3f), 0.184f * w, 0.096f, 0f, 0.06f),
                new Ring(S(1.34f), 0.14f * w, 0.082f, 0f, 0.065f),
                new Ring(S(1.37f), 0.068f, 0.058f, 0f, 0.07f),
            };
        }

        /// <summary>몸통 앞면의 z (x, y 위치에서). 목걸이처럼 몸에 붙는 장식용.</summary>
        private static float SurfaceZ(IReadOnlyList<Ring> rings, float x, float y)
        {
            for (int i = 0; i < rings.Count - 1; i++)
            {
                Ring a = rings[i];
                Ring b = rings[i + 1];
                if (y >= a.Y && y <= b.Y)
                {
                    float t = Mathf.InverseLerp(a.Y, b.Y, y);
                    float rx = Mathf.Lerp(a.Rx, b.Rx, t);
                    float rz = Mathf.Lerp(a.Rz, b.Rz, t);
                    float cz = Mathf.Lerp(a.Cz, b.Cz, t);
                    return cz + rz * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / rx) * (x / rx)));
                }
            }

            Ring last = rings[rings.Count - 1];
            return last.Cz + last.Rz;
        }

        /// <summary>머리 단면 (머리 중심 기준). width: 얼굴 폭 배율, gaunt: 광대·볼이 꺼진 정도.</summary>
        private static IReadOnlyList<Ring> HeadRings(float width, float jaw)
        {
            return new[]
            {
                new Ring(CharacterArt.HeadYMin, 0.02f * jaw, 0.022f, 0f, 0.036f),
                new Ring(-0.108f, 0.04f * jaw, 0.048f, 0f, 0.03f),
                new Ring(-0.085f, 0.06f * jaw, 0.072f, 0f, 0.017f),
                new Ring(-0.055f, 0.071f * Mathf.Lerp(jaw, width, 0.5f), 0.085f, 0f, 0.007f),
                new Ring(-0.02f, 0.078f * width, 0.092f, 0f, 0f),
                new Ring(0.02f, 0.081f * width, 0.097f, 0f, -0.004f),
                new Ring(0.06f, 0.082f * width, 0.099f, 0f, -0.008f),
                new Ring(0.095f, 0.077f * width, 0.094f, 0f, -0.012f),
                new Ring(0.125f, 0.064f * width, 0.08f, 0f, -0.016f),
                new Ring(0.148f, 0.042f * width, 0.055f, 0f, -0.018f),
                new Ring(0.162f, 0.016f * width, 0.022f, 0f, -0.018f),
                new Ring(CharacterArt.HeadYMax, 0.001f, 0.001f, 0f, -0.018f),
            };
        }

        private static void BuildNeckAndHead(Kit kit, Transform root, Vector3 headCenter, Vector3 headEuler)
        {
            CharacterKind kind = kit.Kind;
            float neckBase = headCenter.y - 0.2f;
            MeshKit.Place("Neck", root, Save(MeshKit.Lathe("Neck", new[]
            {
                new Ring(neckBase, 0.056f, 0.05f, 0f, headCenter.z - 0.018f),
                new Ring(neckBase + 0.07f, 0.048f, 0.045f, 0f, headCenter.z - 0.012f),
                new Ring(neckBase + 0.14f, 0.045f, 0.043f, 0f, headCenter.z - 0.006f),
            }, 12, false, false), kind, "Neck"), kit.Skin, Vector3.zero);

            Transform head = Empty("Head", root, headCenter, headEuler).transform;
            float width = kind == CharacterKind.Player4 ? 0.93f : kind == CharacterKind.Player3 ? 1.04f : 1f;
            float jaw = kind == CharacterKind.Player3 ? 1.12f : kind == CharacterKind.Player4 ? 0.9f : 1f;
            float gaunt = kind == CharacterKind.Player4 ? 1.6f : kind == CharacterKind.Player2 ? 0.8f : 1f;
            Mesh face = MeshKit.Lathe("Head", HeadRings(width, jaw), 32, false, false, (p, u, v) => FaceDeform(p, u, gaunt));
            MeshKit.Place("Face", head, Save(face, kind, "Head"), kit.Face, Vector3.zero);

            // 코와 귀
            MeshKit.Place("Nose", head, Save(MeshKit.Capsule("Nose", new Vector3(0f, 0.034f, 0.087f), new Vector3(0f, -0.006f, 0.097f), 0.0058f, kind == CharacterKind.Player4 ? 0.0082f : 0.0092f, 6), kind, "Nose"), kit.Skin, Vector3.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                MeshKit.Place(side < 0 ? "EarL" : "EarR", head, Save(MeshKit.Blob("Ear", new Vector3(0.009f, 0.028f, 0.018f), 8, 6), kind, side < 0 ? "EarL" : "EarR"), kit.Skin,
                    new Vector3(side * 0.082f * width, 0.015f, -0.006f), new Vector3(0f, side * 18f, 0f));
                if (kind == CharacterKind.Player2)
                {
                    MeshKit.Place("Pearl", head, Save(MeshKit.Blob("Pearl", new Vector3(0.007f, 0.007f, 0.007f), 8, 6), kind, "Pearl"), kit.Pearl, new Vector3(side * 0.086f, -0.016f, 0f), castShadows: false);
                }
            }

            BuildHair(kit, head, width);
        }

        /// <summary>움푹 꺼진 눈두덩, 튀어나온 눈썹뼈, (마른 사람은) 꺼진 볼.</summary>
        private static Vector3 FaceDeform(Vector3 p, float u, float gaunt)
        {
            float du = u - 0.5f;
            var radial = new Vector3(p.x, 0f, p.z);
            if (radial.sqrMagnitude < 1e-8f)
            {
                return p;
            }

            radial.Normalize();
            float push = 0f;
            foreach (float eye in new[] { -0.055f, 0.055f })
            {
                float d = Mathf.Pow((du - eye) / 0.034f, 2f) + Mathf.Pow((p.y - 0.03f) / 0.02f, 2f);
                if (d < 1f)
                {
                    push -= 0.0075f * (1f - d);
                }
            }

            if (Mathf.Abs(du) < 0.1f && p.y > 0.045f && p.y < 0.07f)
            {
                push += 0.004f;
            }

            if (Mathf.Abs(du) > 0.06f && Mathf.Abs(du) < 0.14f && p.y > -0.06f && p.y < 0.0f)
            {
                push -= 0.0035f * gaunt;
            }

            return p + radial * push;
        }

        /// <summary>머리카락: 얼굴을 가리지 않도록 앞쪽 아래는 머리 속으로 숨긴 모자 모양 + 인물별 뭉치.</summary>
        private static void BuildHair(Kit kit, Transform head, float width)
        {
            CharacterKind kind = kit.Kind;
            float hairline = kind == CharacterKind.Player4 ? 0.118f : kind == CharacterKind.Player3 ? 0.098f : 0.088f;
            float nape = kind == CharacterKind.Player3 ? -0.03f : -0.075f;
            float scale = kind == CharacterKind.Player4 ? 1.045f : kind == CharacterKind.Player2 ? 1.1f : 1.07f;
            var rings = new List<Ring>();
            foreach (Ring ring in HeadRings(width, 1f))
            {
                if (ring.Y >= -0.09f)
                {
                    rings.Add(new Ring(ring.Y + 0.004f, ring.Rx * scale, ring.Rz * scale, ring.Cx, ring.Cz - 0.004f));
                }
            }

            var random = new System.Random(77 + (int)kind);
            Mesh cap = MeshKit.Lathe("Hair", rings, 24, false, false, (p, u, v) =>
            {
                float du = Mathf.Abs(u - 0.5f);
                bool face = du < 0.2f && p.y < hairline;
                bool sides = du >= 0.2f && du < 0.3f && p.y < 0.01f;
                bool belowNape = p.y < nape;
                var radial = new Vector3(p.x, 0f, p.z);
                if (face || sides || belowNape)
                {
                    return new Vector3(p.x * 0.86f, p.y, p.z * 0.86f); // 머리 속으로 숨김
                }

                if (kind == CharacterKind.Player3 || kind == CharacterKind.Protagonist)
                {
                    float spike = (float)random.NextDouble() * (kind == CharacterKind.Player3 ? 0.012f : 0.009f);
                    return p + radial.normalized * spike + Vector3.up * spike * 0.5f;
                }

                return p;
            });

            var parts = new List<(Mesh, Matrix4x4)> { (cap, Matrix4x4.identity) };
            if (kind == CharacterKind.Player2)
            {
                // 부스스한 곱슬머리 뭉치 (옆·뒤로 어깨 위까지)
                for (int i = 0; i < 70; i++)
                {
                    // 0 = 뒤통수, ±115° = 귀 옆 (얼굴 앞은 비운다). 작은 뭉치를 촘촘히 겹쳐 부스스한 덩어리로
                    float angle = Mathf.Lerp(-118f, 118f, (float)random.NextDouble()) * Mathf.Deg2Rad;
                    float y = Mathf.Lerp(-0.12f, 0.15f, (float)random.NextDouble());
                    float radius = 0.088f + 0.022f * Mathf.InverseLerp(0.15f, -0.12f, y);
                    var position = new Vector3(Mathf.Sin(angle) * radius * width, y, -Mathf.Cos(angle) * radius * 1.04f - 0.012f);
                    float size = 0.02f + (float)random.NextDouble() * 0.014f;
                    parts.Add((MeshKit.Blob("Curl", new Vector3(size, size * 0.85f, size), 7, 5), Matrix4x4.Translate(position)));
                }

                // 이마 위 앞머리 곱슬
                for (int i = 0; i < 9; i++)
                {
                    float x = Mathf.Lerp(-0.07f, 0.07f, i / 8f);
                    parts.Add((MeshKit.Blob("Fringe", new Vector3(0.02f, 0.017f, 0.02f), 7, 5), Matrix4x4.Translate(new Vector3(x, 0.112f + 0.008f * Mathf.Cos(x * 30f), 0.072f - Mathf.Abs(x) * 0.28f))));
                }
            }
            else if (kind == CharacterKind.Protagonist)
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = Mathf.Lerp(-0.06f, 0.06f, i / 5f);
                    parts.Add((MeshKit.Blob("Fringe", new Vector3(0.02f, 0.03f, 0.014f), 8, 6), Matrix4x4.TRS(new Vector3(x, 0.095f, 0.088f - Mathf.Abs(x) * 0.3f), Quaternion.Euler(20f, 0f, x * 200f), Vector3.one)));
                }
            }
            else if (kind == CharacterKind.Player4)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    parts.Add((MeshKit.Blob("Sideburn", new Vector3(0.012f, 0.03f, 0.03f), 8, 6), Matrix4x4.Translate(new Vector3(side * 0.08f * width, 0.04f, -0.02f))));
                }
            }

            MeshKit.Place("Hair", head, Save(MeshKit.Combine("Hair", parts), kind, "Hair"), kit.Hair, Vector3.zero);
        }

        /// <summary>손바닥 + 손가락 4개 + 엄지. bony면 길고 가는 손가락 (사업가·사신).</summary>
        private static void BuildHand(Kit kit, Transform root, string name, Vector3 position, float yaw, float fingerLength, bool ring)
        {
            bool bony = kit.Kind == CharacterKind.Reaper || kit.Kind == CharacterKind.Player4;
            float fingerRadius = bony ? 0.0068f : 0.0085f;
            var parts = new List<(Mesh, Matrix4x4)>
            {
                (MeshKit.Blob("Palm", new Vector3(0.04f, 0.015f, 0.048f), 10, 6), Matrix4x4.identity),
            };
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Lerp(-0.027f, 0.027f, i / 3f);
                float length = (0.045f + (i == 1 || i == 2 ? 0.008f : 0f)) * fingerLength * (bony ? 1.15f : 1f);
                var from = new Vector3(x, 0.002f, 0.038f);
                var to = new Vector3(x * 1.15f, -0.008f, 0.038f + length);
                parts.Add((MeshKit.Capsule("Finger", from, to, fingerRadius, fingerRadius * 0.8f, 6), Matrix4x4.identity));
                if (bony)
                {
                    parts.Add((MeshKit.Blob("Knuckle", new Vector3(fingerRadius * 1.25f, fingerRadius * 1.1f, fingerRadius * 1.25f), 6, 4), Matrix4x4.Translate(from + new Vector3(0f, 0.004f, 0.005f))));
                }
            }

            parts.Add((MeshKit.Capsule("Thumb", new Vector3(0.03f, -0.002f, 0.0f), new Vector3(0.052f, -0.008f, 0.035f), fingerRadius * 1.15f, fingerRadius, 6), Matrix4x4.identity));
            Mesh hand = MeshKit.Combine(name, parts);
            Transform handTransform = MeshKit.Place(name, root, Save(hand, kit.Kind, name), kit.Kind == CharacterKind.Reaper ? kit.Skin : kit.Skin, position, new Vector3(0f, yaw, 0f)).transform;
            if (ring)
            {
                MeshKit.Place("Ring", handTransform, Save(MeshKit.Lathe("Ring", new[]
                {
                    new Ring(-0.003f, 0.0105f, 0.0105f),
                    new Ring(0.003f, 0.0105f, 0.0105f),
                }, 10, false, false), kit.Kind, "Ring"), kit.Gold, new Vector3(-0.009f, -0.003f, 0.052f), new Vector3(90f, 0f, 0f), castShadows: false);
            }
        }

        private static void BuildSeatedLegs(Kit kit, Transform root)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                var path = new List<Vector3>
                {
                    new Vector3(side * 0.09f, SeatHeight + 0.06f, -0.02f),
                    new Vector3(side * 0.11f, SeatHeight + 0.05f, 0.38f),
                    new Vector3(side * 0.12f, 0.27f, 0.42f),
                    new Vector3(side * 0.12f, 0.06f, 0.42f),
                };
                var radii = new List<float> { 0.07f, 0.06f, 0.047f, 0.04f };
                MeshKit.Place("Leg" + label, root, Save(MeshKit.Tube("Leg" + label, path, radii, 10, true, true), kit.Kind, "Leg" + label), kit.Pants, Vector3.zero);
                MeshKit.Place("Shoe" + label, root, Save(MeshKit.Blob("Shoe", new Vector3(0.045f, 0.03f, 0.11f), 10, 6), kit.Kind, "Shoe" + label), kit.Void, new Vector3(side * 0.12f, 0.03f, 0.47f));
            }
        }

        // ------------------------------------------------------------------ 사신

        /// <summary>후드 단면 (머리 중심 기준, 꼭대기가 뾰족한 두건).</summary>
        private static IReadOnlyList<Ring> HoodRings()
        {
            return new[]
            {
                new Ring(-0.24f, 0.21f, 0.17f, 0f, -0.03f),
                new Ring(-0.16f, 0.165f, 0.155f, 0f, -0.01f),
                new Ring(-0.08f, 0.135f, 0.15f, 0f, 0.01f),
                new Ring(0.0f, 0.128f, 0.15f, 0f, 0.012f),
                new Ring(0.08f, 0.122f, 0.145f, 0f, 0.0f),
                new Ring(0.15f, 0.1f, 0.12f, 0f, -0.015f),
                new Ring(0.21f, 0.062f, 0.075f, 0f, -0.03f),
                new Ring(0.25f, 0.025f, 0.03f, 0f, -0.04f),
                new Ring(0.27f, 0.002f, 0.002f, 0f, -0.045f),
            };
        }

        /// <summary>후드를 쓴 머리: 어두운 얼굴 속 붉게 빛나는 두 눈 (참고 사진 느낌).</summary>
        private static void BuildHoodedHead(Kit kit, Transform parent, Vector3 headCenter, string prefix)
        {
            Transform head = Empty("Head", parent, headCenter, new Vector3(8f, 0f, 0f)).transform;

            // 위쪽은 막힌 두건, 아래쪽은 얼굴이 뚫린 천 (안쪽도 보이도록 양면)
            var rings = HoodRings();
            var top = new List<Ring>();
            var bottom = new List<Ring>();
            foreach (Ring ring in rings)
            {
                if (ring.Y >= 0.08f)
                {
                    top.Add(ring);
                }

                if (ring.Y <= 0.08f)
                {
                    bottom.Add(ring);
                }
            }

            var random = new System.Random(4242);
            MeshKit.Place("HoodTop", head, Save(MeshKit.Lathe("HoodTop", top, 24, false, false), CharacterKind.Reaper, prefix + "HoodTop"), kit.Body, Vector3.zero);
            MeshKit.Place("HoodFront", head, Save(MeshKit.Lathe("HoodFront", bottom, 24, false, false, (p, u, v) =>
            {
                // 얼굴 둘레 천이 조금 앞으로 처지고 울퉁불퉁하게
                float du = Mathf.Abs(Mathf.Repeat(u, 1f) - 0.5f);
                float sag = Mathf.SmoothStep(0.2f, 0.12f, du) * 0.015f;
                return p + new Vector3(0f, -sag, sag) + Vector3.up * ((float)random.NextDouble() - 0.5f) * 0.006f;
            }, 0.62f, 1.38f), CharacterKind.Reaper, prefix + "HoodFront"), kit.Body, Vector3.zero);

            // 어두운 얼굴 (빛을 받지 않는 검은 면) + 붉은 눈
            MeshKit.Place("FaceVoid", head, Save(MeshKit.Blob("FaceVoid", new Vector3(0.085f, 0.11f, 0.075f), 12, 8), CharacterKind.Reaper, prefix + "FaceVoid"), kit.Void, new Vector3(0f, -0.01f, 0.025f), castShadows: false);
            for (int side = -1; side <= 1; side += 2)
            {
                MeshKit.Place(side < 0 ? "EyeL" : "EyeR", head, Save(MeshKit.Blob("Eye", new Vector3(0.012f, 0.0075f, 0.006f), 8, 6), CharacterKind.Reaper, prefix + "Eye"), kit.EyeGlow,
                    new Vector3(side * 0.03f, 0.012f, 0.097f), new Vector3(0f, 0f, side * -12f), castShadows: false);
            }

            // 눈빛이 후드 안쪽을 붉게 물들인다 (가슴까지 비추지 않게 짧게)
            GameObject glow = Empty("EyeLight", head, new Vector3(0f, 0.03f, 0.11f));
            AddLight(glow, LightType.Point, new Color(1f, 0.12f, 0.08f), 0.4f, 0.2f, LightShadows.None);
        }

        /// <summary>앉은 사신 (최종 상대): 넝마 같은 로브, 넓은 소매, 뼈만 남은 손.</summary>
        private static void BuildSeatedReaper(Kit kit, Transform root)
        {
            float w = kit.Width;
            var torso = new List<Ring>();
            foreach (Ring ring in TorsoRings(CharacterKind.Reaper, w))
            {
                torso.Add(new Ring(ring.Y, ring.Rx, ring.Rz * 1.12f, ring.Cx, ring.Cz));
            }

            MeshKit.Place("Robe", root, Save(MeshKit.Lathe("Robe", torso, 24, false, true), CharacterKind.Reaper, "SeatedRobe"), kit.Body, Vector3.zero);
            var random = new System.Random(99);
            MeshKit.Place("RobeSkirt", root, Save(MeshKit.Lathe("RobeSkirt", new[]
            {
                new Ring(0.02f, 0.29f, 0.32f, 0f, 0.14f),
                new Ring(0.25f, 0.25f, 0.28f, 0f, 0.12f),
                new Ring(0.42f, 0.22f, 0.22f, 0f, 0.06f),
                new Ring(0.5f, 0.19f, 0.15f, 0f, -0.02f),
            }, 20, false, false, (p, u, v) => v < 0.01f ? p + Vector3.up * (float)random.NextDouble() * 0.07f : p), CharacterKind.Reaper, "SeatedSkirt"), kit.Body, Vector3.zero);

            BuildHoodedHead(kit, root, SeatedHead + new Vector3(0f, 0.01f, 0.01f), "Seated");

            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                // 넓은 소매가 레일을 뚫지 않도록 끝을 레일 꼭대기(0.826)보다 위로 (플레이테스트 2차 의견)
                var path = new List<Vector3>
                {
                    new Vector3(side * 0.2f * w, S(1.25f), 0.06f),
                    new Vector3(side * 0.25f * w, S(1.06f), 0.11f),
                    new Vector3(side * 0.26f * w, 0.93f, 0.22f),
                    new Vector3(side * 0.22f, 0.915f, 0.34f),
                    new Vector3(side * 0.19f, 0.908f, 0.44f),
                };
                var radii = new List<float> { 0.06f, 0.058f, 0.062f, 0.07f, 0.078f };
                MeshKit.Place("Sleeve" + label, root, Save(MeshKit.Tube("Sleeve" + label, path, radii, 10, true, false), CharacterKind.Reaper, "SeatedSleeve" + label), kit.Sleeve, Vector3.zero);
                BuildHand(kit, root, "Hand" + label, new Vector3(side * 0.17f, 0.8f, 0.53f), side * 10f, 1.25f, false);
            }
        }

        /// <summary>
        /// 테이블 옆에 서서 진행하는 사신 (딜러): 바닥까지 끌리는 너덜너덜한 로브, 덱을 쥔 두 손.
        /// 원점은 바닥, +z가 테이블 쪽. 두 손은 (0, 1.0, 0.36) 근처에서 덱을 쥔다.
        /// </summary>
        public static GameObject BuildReaperDealer(string name, Transform parent, GameArt art)
        {
            Kit kit = GetKit(CharacterKind.Reaper, art);
            Transform root = Empty(name, parent, Vector3.zero).transform;
            var random = new System.Random(1313);
            Mesh robe = MeshKit.Lathe("DealerRobe", new[]
            {
                new Ring(0.0f, 0.33f, 0.29f, 0f, 0.02f),
                new Ring(0.18f, 0.3f, 0.265f, 0f, 0.02f),
                new Ring(0.55f, 0.255f, 0.215f, 0f, 0.02f),
                new Ring(0.9f, 0.225f, 0.175f, 0f, 0.03f),
                new Ring(1.15f, 0.225f, 0.16f, 0f, 0.05f),
                new Ring(1.33f, 0.235f, 0.15f, 0f, 0.07f),
                new Ring(1.42f, 0.19f, 0.125f, 0f, 0.08f),
                new Ring(1.48f, 0.1f, 0.085f, 0f, 0.09f),
            }, 26, false, true, (p, u, v) =>
            {
                // 너덜너덜한 밑단: 들쭉날쭉 올라가고 바깥으로 벌어진다
                if (v < 0.02f)
                {
                    float tear = (float)random.NextDouble();
                    var radial = new Vector3(p.x, 0f, p.z - 0.02f).normalized;
                    return p + Vector3.up * tear * 0.12f + radial * tear * 0.02f;
                }

                return p + new Vector3(p.x, 0f, p.z).normalized * ((float)random.NextDouble() - 0.5f) * 0.008f;
            });
            MeshKit.Place("Robe", root, Save(robe, CharacterKind.Reaper, "DealerRobe"), kit.Body, Vector3.zero);
            BuildHoodedHead(kit, root, new Vector3(0f, 1.64f, 0.11f), "Dealer");

            // 넓은 소매가 앞으로 모여 두 손이 덱을 쥔다
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                var path = new List<Vector3>
                {
                    new Vector3(side * 0.215f, 1.37f, 0.06f),
                    new Vector3(side * 0.24f, 1.18f, 0.1f),
                    new Vector3(side * 0.2f, 1.06f, 0.2f),
                    new Vector3(side * 0.11f, 1.02f, 0.28f),
                };
                var radii = new List<float> { 0.062f, 0.06f, 0.068f, 0.08f };
                MeshKit.Place("Sleeve" + label, root, Save(MeshKit.Tube("Sleeve" + label, path, radii, 10, true, false), CharacterKind.Reaper, "DealerSleeve" + label), kit.Sleeve, Vector3.zero);
                BuildHand(kit, root, "DealerHand" + label, new Vector3(side * 0.06f, 1.0f, 0.33f), side * -40f, 1.25f, false);
            }

            return root.gameObject;
        }

        // ------------------------------------------------------------------ 엔딩: 걸어가는 주인공 (뒷모습)

        /// <summary>엔딩 정지 장면: 다시 도박하러 걸어가는 주인공 (카메라 반대쪽 +z를 향해 걷는다).</summary>
        public static GameObject BuildWalkingProtagonist(string name, Transform parent, GameArt art)
        {
            Kit kit = GetKit(CharacterKind.Protagonist, art);
            Transform root = Empty(name, parent, Vector3.zero).transform;

            // 서 있는 자세: 앉은 몸통을 올리고 다리를 아래로
            Transform body = Empty("Body", root, new Vector3(0f, 0.36f, -0.05f)).transform;
            MeshKit.Place("Torso", body, Save(MeshKit.Lathe("Torso", TorsoRings(CharacterKind.Protagonist, 1f), 24, true, true), CharacterKind.Protagonist, "Torso"), kit.Body, Vector3.zero);
            BuildNeckAndHead(kit, body, SeatedHead, new Vector3(10f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                float swing = side * 0.09f;
                var arm = new List<Vector3>
                {
                    new Vector3(side * 0.19f, S(1.25f), 0.05f),
                    new Vector3(side * 0.23f, 0.86f, 0.05f + swing * 0.5f),
                    new Vector3(side * 0.24f, 0.62f, 0.05f + swing),
                };
                MeshKit.Place("Arm" + label, body, Save(MeshKit.Tube("WalkArm" + label, arm, new List<float> { 0.048f, 0.044f, 0.036f }, 10, true, true), CharacterKind.Protagonist, "WalkArm" + label), kit.Sleeve, Vector3.zero);
                MeshKit.Place("Hand" + label, body, Save(MeshKit.Blob("WalkHand", new Vector3(0.03f, 0.045f, 0.02f), 8, 6), CharacterKind.Protagonist, "WalkHand" + label), kit.Skin, new Vector3(side * 0.24f, 0.57f, 0.05f + swing));

                float stride = side * 0.16f;
                var leg = new List<Vector3>
                {
                    new Vector3(side * 0.09f, 0.86f, 0.0f),
                    new Vector3(side * 0.1f, 0.47f, stride * 0.6f),
                    new Vector3(side * 0.1f, 0.08f, stride),
                };
                MeshKit.Place("Leg" + label, root, Save(MeshKit.Tube("WalkLeg" + label, leg, new List<float> { 0.075f, 0.055f, 0.045f }, 10, true, true), CharacterKind.Protagonist, "WalkLeg" + label), kit.Pants, Vector3.zero);
                MeshKit.Place("Shoe" + label, root, Save(MeshKit.Blob("WalkShoe", new Vector3(0.045f, 0.035f, 0.11f), 10, 6), CharacterKind.Protagonist, "WalkShoe" + label), kit.Void, new Vector3(side * 0.1f, 0.035f, stride + 0.04f));
            }

            return root.gameObject;
        }
    }
}

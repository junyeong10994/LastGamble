using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>인물 종류 (모델·텍스처 빌더 공용).</summary>
    internal enum CharacterKind
    {
        Protagonist,
        Player2,
        Player3,
        Player4,
        Reaper,
    }

    /// <summary>
    /// 인물 텍스처를 코드로 그린다 (플레이테스트 피드백: 참고 사진 느낌의 공포 픽셀아트).
    /// 창백하고 퀭한 얼굴, 움푹 꺼진 눈, 섬뜩한 웃음, 핏자국과 때가 묻은 옷.
    /// 둘레 텍스처는 u = 0.5가 앞(얼굴·가슴 가운데)이고, 앞에서 볼 때 왼쪽 → 오른쪽으로 u가 커진다.
    /// </summary>
    internal static class CharacterArt
    {
        // 머리 메시와 같은 세로 범위 (CharacterModelBuilder.HeadRings)
        public const float HeadYMin = -0.118f;
        public const float HeadYMax = 0.166f;

        // 몸통 메시와 같은 세로 범위
        public const float TorsoYMin = 0.47f;
        public const float TorsoYMax = 1.37f;

        private static readonly Color32 Blood = PaintKit.C(96, 14, 16);
        private static readonly Color32 DarkBlood = PaintKit.C(58, 8, 10);
        private static readonly Color32 Dirt = PaintKit.C(40, 34, 28);

        public static Color SkinColor(CharacterKind kind)
        {
            switch (kind)
            {
                case CharacterKind.Player2:
                    return new Color32(196, 178, 160, 255);
                case CharacterKind.Player3:
                    return new Color32(178, 150, 128, 255);
                case CharacterKind.Player4:
                    return new Color32(180, 168, 152, 255);
                case CharacterKind.Reaper:
                    return new Color32(70, 64, 60, 255);
                default:
                    return new Color32(184, 160, 140, 255);
            }
        }

        // ------------------------------------------------------------------ 얼굴

        private static int FX(float du) => Mathf.RoundToInt(64f + du * 128f);

        private static int FY(float y) => Mathf.RoundToInt((y - HeadYMin) / (HeadYMax - HeadYMin) * 63f);

        public static Texture2D PaintFace(CharacterKind kind)
        {
            var paint = new PaintKit(128, 64, 500 + (int)kind * 31);
            Color skin = SkinColor(kind);
            paint.Fill(skin);
            paint.Noise(0.06f);

            // 창백하고 병든 기운: 군데군데 푸르스름한 얼룩
            paint.Mottle(10, 3, 8, 0.86f, 1.04f);
            for (int i = 0; i < 6; i++)
            {
                paint.SoftEllipse(paint.RangeInt(30, 98), paint.RangeInt(6, 56), paint.RangeInt(4, 9), paint.RangeInt(3, 7), PaintKit.C(120, 132, 122), 0.25f);
            }

            paint.ShadeAround(0.5f);
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    paint.Scale(x, y, Mathf.Lerp(0.62f, 1f, y / 8f)); // 턱 아래 그림자
                }
            }

            Color32 socket = PaintKit.C(46, 28, 28);
            Color32 black = PaintKit.C(10, 6, 6);
            int eyeY = FY(0.03f);
            int browY = FY(0.056f);
            int noseY = FY(-0.012f);
            int mouthY = FY(-0.052f);
            int leftEye = FX(-0.055f);
            int rightEye = FX(0.055f);

            // 움푹 꺼진 눈두덩과 꺼진 볼, 얼굴 둘레의 그늘 (참고 사진의 퀭한 얼굴)
            foreach (int ex in new[] { leftEye, rightEye })
            {
                paint.SoftEllipse(ex, eyeY, 8, 6, socket, 1f);
                paint.SoftEllipse(ex, eyeY, 5, 3, PaintKit.C(30, 18, 18), 0.8f);
                paint.SoftEllipse(ex, eyeY - 4, 7, 3, PaintKit.C(60, 36, 40), 0.6f); // 다크서클
            }

            paint.SoftEllipse(FX(-0.085f), mouthY + 6, 6, 8, PaintKit.Scale(skin, 0.6f), 0.5f);
            paint.SoftEllipse(FX(0.085f), mouthY + 6, 6, 8, PaintKit.Scale(skin, 0.6f), 0.5f);
            paint.SoftEllipse(FX(0f), FY(-0.1f), 9, 4, PaintKit.Scale(skin, 0.75f), 0.4f);

            // 코 그림자와 콧구멍, 팔자 주름
            paint.Line(FX(0.012f), eyeY - 2, FX(0.016f), noseY + 2, PaintKit.Scale(skin, 0.62f), 0.8f);
            paint.Set(FX(-0.012f), noseY, PaintKit.Scale(skin, 0.35f));
            paint.Set(FX(0.012f), noseY, PaintKit.Scale(skin, 0.35f));
            paint.Line(FX(-0.03f), noseY + 1, FX(-0.045f), mouthY - 1, PaintKit.Scale(skin, 0.7f), 0.7f);
            paint.Line(FX(0.03f), noseY + 1, FX(0.045f), mouthY - 1, PaintKit.Scale(skin, 0.7f), 0.7f);

            switch (kind)
            {
                case CharacterKind.Player2:
                    PaintHousewifeFace(paint, leftEye, rightEye, eyeY, browY, mouthY, black);
                    break;
                case CharacterKind.Player3:
                    PaintThugFace(paint, skin, leftEye, rightEye, eyeY, browY, mouthY, black);
                    break;
                case CharacterKind.Player4:
                    PaintBusinessmanFace(paint, skin, leftEye, rightEye, eyeY, browY, mouthY, black);
                    break;
                default:
                    PaintProtagonistFace(paint, skin, leftEye, rightEye, eyeY, browY, mouthY, black);
                    break;
            }

            // 이마 위(머리카락 밑)는 머리색으로 덮어 둔다
            Color32 hair = HairColor(kind);
            for (int y = FY(0.135f); y < 64; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    paint.Blend(x, y, hair, 0.85f);
                }
            }

            return paint.ToTexture("Face_" + kind);
        }

        /// <summary>주부: 텅 빈 검은 눈, 입꼬리가 귀까지 찢어질 듯한 웃음, 붉은 입술, 입가의 피.</summary>
        private static void PaintHousewifeFace(PaintKit paint, int leftEye, int rightEye, int eyeY, int browY, int mouthY, Color32 black)
        {
            foreach (int ex in new[] { leftEye, rightEye })
            {
                paint.Ellipse(ex, eyeY, 3, 2, black);
                paint.Line(ex - 5, browY + 1, ex + 4, browY + 2, PaintKit.C(70, 52, 44), 0.7f); // 가는 눈썹
            }

            Grin(paint, mouthY, 15, 5, PaintKit.C(150, 54, 58), PaintKit.C(214, 204, 176));
            paint.Splatter(FX(0.05f), mouthY - 3, 2, Blood, 0.75f, 2);
            paint.SoftEllipse(FX(-0.07f), mouthY + 6, 4, 3, PaintKit.C(170, 96, 96), 0.35f); // 볼 화장
            paint.SoftEllipse(FX(0.07f), mouthY + 6, 4, 3, PaintKit.C(170, 96, 96), 0.35f);
        }

        /// <summary>건달: 작고 사나운 눈, 찡그린 눈썹, 흉터, 수염 자국, 비뚤어진 웃음.</summary>
        private static void PaintThugFace(PaintKit paint, Color skin, int leftEye, int rightEye, int eyeY, int browY, int mouthY, Color32 black)
        {
            foreach (int ex in new[] { leftEye, rightEye })
            {
                paint.Ellipse(ex, eyeY, 2, 1, black);
                paint.Set(ex, eyeY, PaintKit.C(150, 140, 120));
            }

            paint.Line(leftEye - 5, browY + 2, leftEye + 4, browY - 1, PaintKit.C(40, 28, 22), 1f);
            paint.Line(rightEye - 4, browY - 1, rightEye + 5, browY + 2, PaintKit.C(40, 28, 22), 1f);
            paint.Line(leftEye - 5, browY + 1, leftEye + 4, browY - 2, PaintKit.C(40, 28, 22), 0.8f);
            paint.Line(rightEye - 4, browY - 2, rightEye + 5, browY + 1, PaintKit.C(40, 28, 22), 0.8f);

            // 흉터 (눈썹을 가로질러 뺨까지)
            paint.Line(rightEye + 3, browY + 5, rightEye - 3, eyeY - 9, PaintKit.C(150, 92, 92), 0.9f);
            paint.Line(FX(-0.09f), mouthY + 4, FX(-0.06f), mouthY + 1, PaintKit.C(140, 86, 84), 0.8f);

            // 수염 자국
            for (int i = 0; i < 160; i++)
            {
                int x = FX(paint.Range(-0.13f, 0.13f));
                int y = paint.RangeInt(2, mouthY + 2);
                paint.Blend(x, y, PaintKit.Scale(skin, 0.45f), 0.5f);
            }

            Grin(paint, mouthY, 11, 3, PaintKit.C(110, 60, 56), PaintKit.C(200, 186, 150), 1);
            paint.Splatter(FX(-0.04f), FY(0.0f), 3, Blood, 0.7f, 3);
            paint.Splatter(FX(0.08f), browY + 4, 2, DarkBlood, 0.6f, 1);
        }

        /// <summary>사업가: 깊은 주름, 좁고 꺼진 눈, 얇은 입술의 음흉한 웃음, 누런 이.</summary>
        private static void PaintBusinessmanFace(PaintKit paint, Color skin, int leftEye, int rightEye, int eyeY, int browY, int mouthY, Color32 black)
        {
            foreach (int ex in new[] { leftEye, rightEye })
            {
                paint.Line(ex - 3, eyeY, ex + 3, eyeY, black, 1f);
                paint.Line(ex - 2, eyeY - 1, ex + 2, eyeY - 1, black, 0.8f);
                paint.Line(ex - 5, browY, ex + 5, browY + 1, PaintKit.C(150, 146, 140), 0.9f); // 흰 눈썹
                paint.Line(ex + 4, eyeY - 1, ex + 8, eyeY - 3, PaintKit.Scale(skin, 0.6f), 0.7f); // 눈가 주름
                paint.Line(ex + 4, eyeY + 1, ex + 8, eyeY + 2, PaintKit.Scale(skin, 0.6f), 0.6f);
            }

            for (int i = 0; i < 4; i++)
            {
                int y = browY + 4 + i * 3;
                paint.Line(FX(-0.09f), y, FX(0.09f), y + (i % 2), PaintKit.Scale(skin, 0.7f), 0.6f); // 이마 주름
            }

            // 홀쭉한 볼
            paint.SoftEllipse(FX(-0.085f), mouthY + 5, 5, 7, PaintKit.Scale(skin, 0.6f), 0.55f);
            paint.SoftEllipse(FX(0.085f), mouthY + 5, 5, 7, PaintKit.Scale(skin, 0.6f), 0.55f);
            Grin(paint, mouthY, 13, 4, PaintKit.C(120, 80, 76), PaintKit.C(184, 168, 112));
            paint.Splatter(FX(0.03f), mouthY - 4, 2, DarkBlood, 0.65f, 2);
        }

        /// <summary>주인공(회사원): 지쳐 반쯤 감긴 눈, 다크서클, 굳은 입.</summary>
        private static void PaintProtagonistFace(PaintKit paint, Color skin, int leftEye, int rightEye, int eyeY, int browY, int mouthY, Color32 black)
        {
            foreach (int ex in new[] { leftEye, rightEye })
            {
                paint.Line(ex - 3, eyeY, ex + 3, eyeY, black, 1f);
                paint.Set(ex, eyeY - 1, black);
                paint.Line(ex - 4, eyeY + 2, ex + 4, eyeY + 2, PaintKit.Scale(skin, 0.55f), 0.8f); // 무거운 눈꺼풀
                paint.Line(ex - 5, browY + 1, ex + 4, browY, PaintKit.C(34, 26, 22), 1f);
            }

            paint.Line(FX(-0.035f), mouthY, FX(0.035f), mouthY, PaintKit.C(90, 58, 54), 1f);
            paint.Line(FX(-0.035f), mouthY, FX(-0.042f), mouthY - 1, PaintKit.C(90, 58, 54), 0.8f);
            paint.Line(FX(0.035f), mouthY, FX(0.042f), mouthY - 1, PaintKit.C(90, 58, 54), 0.8f);
            for (int i = 0; i < 90; i++)
            {
                paint.Blend(FX(paint.Range(-0.11f, 0.11f)), paint.RangeInt(2, mouthY), PaintKit.Scale(skin, 0.55f), 0.4f);
            }

            paint.Splatter(FX(-0.07f), browY + 3, 2, DarkBlood, 0.5f, 2);
        }

        /// <summary>입꼬리가 올라간 웃음 + 이빨. halfWidth는 입 너비의 절반(픽셀), lift는 입꼬리가 올라가는 높이.</summary>
        private static void Grin(PaintKit paint, int mouthY, int halfWidth, int lift, Color32 lips, Color32 teeth, int skew = 0)
        {
            int center = FX(0f) + skew;
            for (int dx = -halfWidth; dx <= halfWidth; dx++)
            {
                float t = dx / (float)halfWidth;
                int y = mouthY + Mathf.RoundToInt(lift * t * t);
                bool inner = Mathf.Abs(t) < 0.88f;
                paint.Blend(center + dx, y + 1, lips, 0.75f);
                paint.Set(center + dx, y, PaintKit.C(22, 8, 8));
                if (inner)
                {
                    // 누렇고 고르지 않은 이 (가끔 빠진 이)
                    bool gap = Mathf.Abs(dx) % 5 == 3;
                    paint.Set(center + dx, y - 1, gap ? PaintKit.C(34, 14, 12) : PaintKit.Scale(teeth, 0.9f + 0.1f * Mathf.Cos(dx)));
                    paint.Set(center + dx, y - 2, gap ? PaintKit.C(22, 8, 8) : PaintKit.Scale(teeth, 0.8f));
                    paint.Set(center + dx, y - 3, PaintKit.C(22, 8, 8));
                    paint.Blend(center + dx, y - 4, lips, 0.6f);
                }
                else
                {
                    paint.Set(center + dx, y - 1, PaintKit.C(40, 14, 14));
                }
            }
        }

        // ------------------------------------------------------------------ 머리카락

        public static Color32 HairColor(CharacterKind kind)
        {
            switch (kind)
            {
                case CharacterKind.Player2:
                    return PaintKit.C(92, 72, 58);
                case CharacterKind.Player3:
                    return PaintKit.C(52, 40, 30);
                case CharacterKind.Player4:
                    return PaintKit.C(168, 164, 158);
                default:
                    return PaintKit.C(26, 22, 22);
            }
        }

        public static Texture2D PaintHair(CharacterKind kind)
        {
            var paint = new PaintKit(32, 32, 900 + (int)kind);
            Color32 color = HairColor(kind);
            paint.Fill(color);
            paint.Noise(0.18f);
            for (int i = 0; i < 40; i++)
            {
                float x = paint.Range(0, 32);
                float y = paint.Range(0, 32);
                bool light = paint.Next() < 0.4f;
                paint.Line(x, y, x + paint.Range(-1.5f, 1.5f), y + paint.Range(3f, 7f), light ? PaintKit.Scale(color, 1.35f) : PaintKit.Scale(color, 0.55f), 0.7f);
            }

            return paint.ToTexture("Hair_" + kind);
        }

        // ------------------------------------------------------------------ 몸통 (128×128, 둘레 × 높이)

        private static int TX(float u) => Mathf.RoundToInt(u * 127f);

        private static int TY(float y) => Mathf.RoundToInt((y - TorsoYMin) / (TorsoYMax - TorsoYMin) * 127f);

        public static Texture2D PaintTorso(CharacterKind kind)
        {
            var paint = new PaintKit(128, 128, 1200 + (int)kind * 17);
            switch (kind)
            {
                case CharacterKind.Player2:
                    PaintFloral(paint, PaintKit.C(176, 156, 128));
                    // 둥근 칼라
                    for (int i = 0; i < 2; i++)
                    {
                        int side = i == 0 ? -1 : 1;
                        for (int k = 0; k < 9; k++)
                        {
                            paint.Line(TX(0.5f + side * 0.02f), TY(1.36f) - k, TX(0.5f + side * (0.13f - k * 0.008f)), TY(1.36f) - k, PaintKit.C(206, 196, 176), 0.9f);
                        }
                    }

                    break;

                case CharacterKind.Player3:
                    PaintSukajanBody(paint);
                    break;

                case CharacterKind.Player4:
                    PaintPinstripeSuit(paint);
                    break;

                case CharacterKind.Reaper:
                    PaintRobe(paint);
                    break;

                default:
                    PaintVest(paint);
                    break;
            }

            if (kind != CharacterKind.Reaper)
            {
                AddStains(paint, kind == CharacterKind.Protagonist ? 3 : 7);
            }

            paint.ShadeAround(0.55f);
            paint.ShadeVertical(0.7f, 1.05f);
            return paint.ToTexture("Torso_" + kind);
        }

        /// <summary>소매 (관 텍스처: 가로 = 둘레, 세로 = 어깨 → 손목).</summary>
        public static Texture2D PaintSleeve(CharacterKind kind)
        {
            var paint = new PaintKit(64, 64, 1500 + (int)kind * 13);
            switch (kind)
            {
                case CharacterKind.Player2:
                    PaintFloral(paint, PaintKit.C(176, 156, 128));
                    break;
                case CharacterKind.Player3:
                    paint.Fill(PaintKit.C(178, 166, 132)); // 크림색 소매
                    paint.Noise(0.08f);
                    for (int y = 0; y < 8; y++)
                    {
                        Color32 rib = y % 3 == 0 ? PaintKit.C(56, 74, 56) : PaintKit.C(178, 166, 132);
                        paint.Rect(0, 63 - y, 63, 63 - y, rib); // 손목 고무단
                    }

                    break;
                case CharacterKind.Player4:
                    paint.Fill(PaintKit.C(56, 46, 42));
                    paint.Noise(0.08f);
                    paint.VerticalStripes(5, 1, PaintKit.C(112, 100, 90), 0.55f);
                    break;
                case CharacterKind.Reaper:
                    PaintRobe(paint);
                    break;
                default:
                    paint.Fill(PaintKit.C(188, 184, 172)); // 흰 셔츠 소매
                    paint.Noise(0.06f);
                    for (int i = 0; i < 10; i++)
                    {
                        float x = paint.Range(0, 64);
                        paint.Line(x, paint.Range(0, 64), x + paint.Range(-4f, 4f), paint.Range(0, 64), PaintKit.C(150, 146, 136), 0.5f); // 구김
                    }

                    break;
            }

            if (kind != CharacterKind.Reaper)
            {
                AddStains(paint, 2);
            }

            paint.ShadeAround(0.6f);
            return paint.ToTexture("Sleeve_" + kind);
        }

        /// <summary>주부의 앞치마 (때와 피가 묻은 낡은 흰 천).</summary>
        public static Texture2D PaintApron()
        {
            var paint = new PaintKit(48, 64, 1777);
            paint.Fill(PaintKit.C(196, 186, 162));
            paint.Noise(0.07f);
            paint.Mottle(8, 3, 8, 0.78f, 0.98f);
            paint.Grime(Dirt, 0.05f, 0.4f);
            for (int i = 0; i < 6; i++)
            {
                paint.Splatter(paint.RangeInt(4, 44), paint.RangeInt(10, 60), paint.RangeInt(2, 5), Blood, paint.Range(0.6f, 0.9f), paint.RangeInt(1, 4));
            }

            for (int x = 0; x < 48; x++)
            {
                paint.Set(x, 63, PaintKit.C(150, 140, 120)); // 윗단 박음질
            }

            return paint.ToTexture("Apron");
        }

        /// <summary>바지 (어두운 단색).</summary>
        public static Texture2D PaintPants(CharacterKind kind)
        {
            var paint = new PaintKit(32, 32, 1900 + (int)kind);
            Color32 color = kind == CharacterKind.Player2 ? PaintKit.C(58, 50, 52) : kind == CharacterKind.Player3 ? PaintKit.C(34, 36, 44) : PaintKit.C(42, 38, 38);
            paint.Fill(color);
            paint.Noise(0.1f);
            return paint.ToTexture("Pants_" + kind);
        }

        // ------------------------------------------------------------------ 옷 무늬

        private static void PaintFloral(PaintKit paint, Color32 baseColor)
        {
            paint.Fill(baseColor);
            paint.Noise(0.07f);
            int count = paint.Width * paint.Height / 40;
            for (int i = 0; i < count; i++)
            {
                int x = paint.RangeInt(0, paint.Width);
                int y = paint.RangeInt(0, paint.Height);
                float roll = paint.Next();
                if (roll < 0.55f)
                {
                    Color32 petal = paint.Next() < 0.5f ? PaintKit.C(150, 70, 78) : PaintKit.C(168, 112, 92);
                    paint.Set(x, y, petal);
                    paint.Set(x + 1, y, petal);
                    paint.Set(x - 1, y, petal);
                    paint.Set(x, y + 1, petal);
                    paint.Set(x, y - 1, petal);
                    paint.Set(x, y, PaintKit.C(98, 44, 48));
                }
                else if (roll < 0.85f)
                {
                    paint.Set(x, y, PaintKit.C(86, 102, 68));
                    paint.Set(x + 1, y + 1, PaintKit.C(86, 102, 68));
                }
            }
        }

        private static void PaintSukajanBody(PaintKit paint)
        {
            // 짙은 올리브색 수카잔 + 가슴의 크림색 용 자수, 열린 앞섶 사이로 붉은 꽃무늬 셔츠와 금목걸이
            paint.Fill(PaintKit.C(58, 74, 58));
            paint.Noise(0.08f);
            paint.Mottle(8, 4, 10, 0.8f, 1.1f);
            Color32 thread = PaintKit.C(196, 176, 122);
            foreach (float side in new[] { -1f, 1f })
            {
                float cx = 0.5f + side * 0.13f;
                for (int i = 0; i < 26; i++)
                {
                    float t = i / 25f;
                    float x = TX(cx) + Mathf.Sin(t * 9f) * 6f * side;
                    float y = TY(1.22f) - t * 46f;
                    paint.Line(x, y, x + side * 2f, y - 2f, thread, 0.9f);
                    if (i % 4 == 0)
                    {
                        paint.Line(x, y, x + side * 6f, y + 2f, thread, 0.8f); // 비늘·발톱
                    }
                }

                paint.Ellipse(TX(cx) + (int)(side * 3), TY(1.24f), 3, 2, thread); // 용 머리
            }

            // 열린 앞섶 (셔츠)
            int x0 = TX(0.465f);
            int x1 = TX(0.535f);
            for (int y = 0; y < 128; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    bool flower = paint.Next() < 0.12f;
                    paint.Set(x, y, flower ? PaintKit.C(210, 176, 70) : PaintKit.C(132, 28, 32));
                }
            }

            paint.Line(x0 - 1, 0, x0 - 1, 127, PaintKit.C(30, 40, 30), 1f);
            paint.Line(x1 + 1, 0, x1 + 1, 127, PaintKit.C(30, 40, 30), 1f);

            // 금목걸이 (U자)
            for (int dx = -9; dx <= 9; dx++)
            {
                float t = dx / 9f;
                int y = TY(1.33f) - Mathf.RoundToInt(10f * (1f - t * t));
                paint.Set(TX(0.5f) + dx, y, (dx % 2 == 0) ? PaintKit.C(214, 178, 70) : PaintKit.C(150, 118, 40));
            }

            // 목 고무단 (줄무늬)
            for (int y = TY(1.37f); y > TY(1.345f); y--)
            {
                Color32 rib = (y % 3 == 0) ? PaintKit.C(178, 166, 132) : PaintKit.C(48, 64, 48);
                paint.Rect(0, y, x0 - 2, y, rib);
                paint.Rect(x1 + 2, y, 127, y, rib);
            }
        }

        private static void PaintPinstripeSuit(PaintKit paint)
        {
            paint.Fill(PaintKit.C(56, 46, 42));
            paint.Noise(0.08f);
            paint.VerticalStripes(6, 1, PaintKit.C(112, 100, 90), 0.55f);

            // V자 깃(라펠)과 그 안의 지저분한 셔츠 (넥타이 없이 풀어 헤침)
            int top = TY(1.37f);
            int bottom = TY(0.9f);
            for (int y = bottom; y <= top; y++)
            {
                float t = (y - bottom) / (float)(top - bottom);
                int half = Mathf.RoundToInt(Mathf.Lerp(1f, 14f, t));
                for (int dx = -half; dx <= half; dx++)
                {
                    paint.Set(TX(0.5f) + dx, y, PaintKit.C(188, 176, 152));
                }

                paint.Set(TX(0.5f) - half - 1, y, PaintKit.C(24, 18, 16));
                paint.Set(TX(0.5f) + half + 1, y, PaintKit.C(24, 18, 16));
                for (int k = 2; k < 7; k++)
                {
                    paint.Blend(TX(0.5f) - half - k, y, PaintKit.C(72, 60, 54), 0.6f); // 라펠
                    paint.Blend(TX(0.5f) + half + k, y, PaintKit.C(72, 60, 54), 0.6f);
                }
            }

            paint.Splatter(TX(0.5f), TY(1.22f), 2, DarkBlood, 0.6f, 2); // 셔츠의 핏자국

            // 더블 버튼 2×3
            for (int row = 0; row < 3; row++)
            {
                int y = TY(0.86f) - row * 9;
                paint.Ellipse(TX(0.47f), y, 1, 1, PaintKit.C(20, 16, 14));
                paint.Ellipse(TX(0.53f), y, 1, 1, PaintKit.C(20, 16, 14));
            }

            // 가슴 주머니 손수건 (왼쪽 가슴 = 앞에서 볼 때 오른쪽)
            paint.Rect(TX(0.585f), TY(1.13f), TX(0.615f), TY(1.16f), PaintKit.C(200, 194, 180));
            paint.Line(TX(0.575f), TY(1.125f), TX(0.625f), TY(1.125f), PaintKit.C(24, 18, 16), 0.9f);
        }

        private static void PaintVest(PaintKit paint)
        {
            // 흰 셔츠 위에 짙은 회색 조끼, 느슨한 검붉은 넥타이
            paint.Fill(PaintKit.C(188, 184, 172));
            paint.Noise(0.06f);
            int vestTop = TY(1.3f);
            for (int y = 0; y <= vestTop; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float u = x / 127f;
                    float side = Mathf.Abs(u - 0.5f);
                    bool armhole = (Mathf.Abs(u - 0.25f) < 0.06f || Mathf.Abs(u - 0.75f) < 0.06f) && y > TY(1.12f);
                    float vHalf = Mathf.Lerp(0f, 0.09f, Mathf.InverseLerp(TY(0.95f), vestTop, y));
                    bool openV = side < vHalf;
                    if (!armhole && !openV)
                    {
                        paint.Set(x, y, PaintKit.C(54, 54, 60));
                    }
                }
            }

            paint.Noise(0.05f);
            for (int y = TY(1.36f); y > TY(0.86f); y--)
            {
                float t = Mathf.InverseLerp(TY(0.86f), TY(1.36f), y);
                int half = t > 0.8f ? 3 : 2;
                for (int dx = -half; dx <= half; dx++)
                {
                    paint.Set(TX(0.5f) + dx + Mathf.RoundToInt((1f - t) * 2f), y, PaintKit.C(104, 26, 32));
                }
            }

            for (int row = 0; row < 4; row++)
            {
                paint.Set(TX(0.5f), TY(0.9f) - row * 8, PaintKit.C(20, 20, 22));
            }
        }

        private static void PaintRobe(PaintKit paint)
        {
            paint.Fill(PaintKit.C(24, 22, 24));
            paint.Noise(0.2f);
            paint.Mottle(12, 3, 10, 0.6f, 1.3f);
            // 기운 천 조각과 군데군데 붉은 실 바느질, 찢어진 구멍 (가까이서만 보일 정도로)
            for (int i = 0; i < paint.Width * paint.Height / 2000 + 2; i++)
            {
                int x = paint.RangeInt(0, paint.Width);
                int y = paint.RangeInt(0, paint.Height);
                int w = paint.RangeInt(6, 14);
                int h = paint.RangeInt(5, 12);
                paint.RectBlend(x, y, x + w, y + h, PaintKit.C(32, 28, 28), 0.7f);
                Color32 thread = PaintKit.C(78, 16, 16);
                for (int k = 0; k <= w; k += 3)
                {
                    if (paint.Next() < 0.7f)
                    {
                        paint.Set(x + k, y, thread);
                    }
                }

                for (int k = 0; k <= h; k += 3)
                {
                    if (paint.Next() < 0.7f)
                    {
                        paint.Set(x + w, y + k, thread);
                    }
                }
            }

            for (int i = 0; i < paint.Height / 12; i++)
            {
                float x = paint.Range(0, paint.Width);
                float y = paint.Range(0, paint.Height);
                paint.Line(x, y, x + paint.Range(-3f, 3f), y + paint.Range(4f, 10f), PaintKit.C(12, 11, 12), 0.8f); // 해진 주름
            }

            for (int i = 0; i < 6; i++)
            {
                paint.Ellipse(paint.RangeInt(0, paint.Width), paint.RangeInt(0, paint.Height), paint.RangeInt(1, 3), paint.RangeInt(1, 4), PaintKit.C(4, 4, 4));
            }
        }

        private static void AddStains(PaintKit paint, int count)
        {
            paint.Grime(Dirt, 0.04f, 0.35f);
            for (int i = 0; i < count; i++)
            {
                // 앞쪽(가운데)에 더 많이
                float u = 0.5f + paint.Range(-0.3f, 0.3f) * paint.Range(0.3f, 1f);
                paint.Splatter(Mathf.RoundToInt(u * (paint.Width - 1)), paint.RangeInt(4, paint.Height - 4), paint.RangeInt(2, 5), paint.Next() < 0.6f ? Blood : DarkBlood, paint.Range(0.55f, 0.9f), paint.RangeInt(1, 4));
            }
        }
    }
}

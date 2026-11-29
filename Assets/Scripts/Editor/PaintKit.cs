using System;
using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 로파이 픽셀 텍스처를 코드로 그리는 작은 캔버스 (얼굴, 옷 무늬, 핏자국, 테이블보 등).
    /// 좌표는 왼쪽 아래가 (0, 0)인 텍스처 좌표다. 같은 시드면 항상 같은 그림이 나온다.
    /// </summary>
    internal sealed class PaintKit
    {
        private readonly Color32[] _px;
        private readonly System.Random _random;

        public PaintKit(int width, int height, int seed)
        {
            Width = width;
            Height = height;
            _px = new Color32[width * height];
            _random = new System.Random(seed);
        }

        public int Width { get; }

        public int Height { get; }

        public System.Random Random => _random;

        public float Next() => (float)_random.NextDouble();

        public float Range(float min, float max) => min + (max - min) * Next();

        public int RangeInt(int min, int maxExclusive) => _random.Next(min, maxExclusive);

        public Color32 Get(int x, int y)
        {
            x = Wrap(x, Width);
            y = Mathf.Clamp(y, 0, Height - 1);
            return _px[y * Width + x];
        }

        /// <summary>점 하나 (x는 가로로 감긴다: 둘레 텍스처의 이음매를 넘어 그려도 된다).</summary>
        public void Set(int x, int y, Color32 color)
        {
            if (y < 0 || y >= Height)
            {
                return;
            }

            _px[y * Width + Wrap(x, Width)] = color;
        }

        /// <summary>알파만큼 섞어 칠한다.</summary>
        public void Blend(int x, int y, Color32 color, float alpha)
        {
            if (y < 0 || y >= Height || alpha <= 0f)
            {
                return;
            }

            int index = y * Width + Wrap(x, Width);
            _px[index] = Color32.Lerp(_px[index], color, Mathf.Clamp01(alpha));
        }

        public void Fill(Color32 color)
        {
            for (int i = 0; i < _px.Length; i++)
            {
                _px[i] = color;
            }
        }

        /// <summary>밝기를 무작위로 흔든다 (거친 질감).</summary>
        public void Noise(float strength, float coverage = 1f)
        {
            for (int i = 0; i < _px.Length; i++)
            {
                if (Next() > coverage)
                {
                    continue;
                }

                float factor = 1f + Range(-strength, strength);
                _px[i] = Scale(_px[i], factor);
            }
        }

        /// <summary>큰 얼룩 덩어리로 밝기를 바꾼다 (낡은 천의 얼룩).</summary>
        public void Mottle(int count, int minRadius, int maxRadius, float darkest, float lightest)
        {
            for (int i = 0; i < count; i++)
            {
                int cx = RangeInt(0, Width);
                int cy = RangeInt(0, Height);
                int radius = RangeInt(minRadius, maxRadius + 1);
                float factor = Range(darkest, lightest);
                ForDisc(cx, cy, radius, radius, (x, y, edge) => Scale(x, y, Mathf.Lerp(factor, 1f, edge * edge)));
            }
        }

        public void Rect(int x0, int y0, int x1, int y1, Color32 color)
        {
            for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
            {
                for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
                {
                    Set(x, y, color);
                }
            }
        }

        public void RectBlend(int x0, int y0, int x1, int y1, Color32 color, float alpha)
        {
            for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
            {
                for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
                {
                    Blend(x, y, color, alpha);
                }
            }
        }

        public void Ellipse(int cx, int cy, int rx, int ry, Color32 color, float alpha = 1f)
        {
            ForDisc(cx, cy, rx, ry, (x, y, edge) => Blend(x, y, color, alpha));
        }

        /// <summary>가장자리로 갈수록 옅어지는 타원 (움푹한 눈, 볼 그림자).</summary>
        public void SoftEllipse(int cx, int cy, int rx, int ry, Color32 color, float alpha)
        {
            ForDisc(cx, cy, rx, ry, (x, y, edge) => Blend(x, y, color, alpha * (1f - edge * edge)));
        }

        public void Line(float x0, float y0, float x1, float y1, Color32 color, float alpha = 1f)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Blend(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), color, alpha);
            }
        }

        /// <summary>
        /// 핏자국·얼룩: 불규칙한 덩어리 몇 개 + 아래로 흘러내린 자국.
        /// </summary>
        public void Splatter(int cx, int cy, int size, Color32 color, float alpha, int drips)
        {
            int blobs = 3 + RangeInt(0, 4);
            for (int i = 0; i < blobs; i++)
            {
                int bx = cx + RangeInt(-size, size + 1);
                int by = cy + RangeInt(-size / 2, size / 2 + 1);
                int r = Mathf.Max(1, RangeInt(size / 3, size + 1));
                ForDisc(bx, by, r, Mathf.Max(1, r * 3 / 4), (x, y, edge) =>
                {
                    if (edge < 0.85f || Next() < 0.5f)
                    {
                        Blend(x, y, color, alpha * Range(0.7f, 1f));
                    }
                });
            }

            for (int i = 0; i < drips; i++)
            {
                int dx = cx + RangeInt(-size, size + 1);
                int length = RangeInt(size, size * 3 + 2);
                for (int k = 0; k < length; k++)
                {
                    Blend(dx, cy - k, color, alpha * (1f - k / (float)length) * 0.9f);
                }
            }

            // 작은 튄 방울
            for (int i = 0; i < size * 2; i++)
            {
                Blend(cx + RangeInt(-size * 2, size * 2 + 1), cy + RangeInt(-size, size + 1), color, alpha * 0.8f);
            }
        }

        /// <summary>전체에 흩어진 때·먼지 (어두운 점).</summary>
        public void Grime(Color32 color, float density, float alpha)
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (Next() < density)
                    {
                        Blend(x, y, color, alpha * Range(0.4f, 1f));
                    }
                }
            }
        }

        /// <summary>세로 줄 무늬 (핀스트라이프 등).</summary>
        public void VerticalStripes(int period, int width, Color32 color, float alpha)
        {
            for (int x = 0; x < Width; x++)
            {
                if (x % period >= width)
                {
                    continue;
                }

                for (int y = 0; y < Height; y++)
                {
                    Blend(x, y, color, alpha * Range(0.7f, 1f));
                }
            }
        }

        /// <summary>세로 그러데이션으로 밝기를 바꾼다 (아래쪽 어둡게 등).</summary>
        public void ShadeVertical(float bottomFactor, float topFactor)
        {
            for (int y = 0; y < Height; y++)
            {
                float factor = Mathf.Lerp(bottomFactor, topFactor, y / (float)(Height - 1));
                for (int x = 0; x < Width; x++)
                {
                    Scale(x, y, factor);
                }
            }
        }

        /// <summary>둘레 텍스처에서 앞(가운데)에서 멀어질수록 어둡게 (옆·뒤는 빛을 덜 받는다).</summary>
        public void ShadeAround(float sideFactor)
        {
            for (int x = 0; x < Width; x++)
            {
                float u = (x + 0.5f) / Width;
                float distance = Mathf.Abs(u - 0.5f) * 2f; // 앞 0 → 뒤 1
                float factor = Mathf.Lerp(1f, sideFactor, Mathf.SmoothStep(0.2f, 1f, distance));
                for (int y = 0; y < Height; y++)
                {
                    Scale(x, y, factor);
                }
            }
        }

        public void Scale(int x, int y, float factor)
        {
            if (y < 0 || y >= Height)
            {
                return;
            }

            int index = y * Width + Wrap(x, Width);
            _px[index] = Scale(_px[index], factor);
        }

        public Texture2D ToTexture(string name)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            texture.SetPixels32(_px);
            texture.Apply(false);
            return texture;
        }

        public static Color32 C(int r, int g, int b, int a = 255)
        {
            return new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(g, 0, 255), (byte)Mathf.Clamp(b, 0, 255), (byte)Mathf.Clamp(a, 0, 255));
        }

        public static Color32 Scale(Color32 c, float factor)
        {
            return new Color32(ToByte(c.r * factor), ToByte(c.g * factor), ToByte(c.b * factor), c.a);
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
        }

        private static int Wrap(int value, int size)
        {
            int m = value % size;
            return m < 0 ? m + size : m;
        }

        /// <summary>타원 안의 점마다 (x, y, 가장자리 정도 0~1).</summary>
        private void ForDisc(int cx, int cy, int rx, int ry, Action<int, int, float> action)
        {
            rx = Mathf.Max(1, rx);
            ry = Mathf.Max(1, ry);
            for (int y = -ry; y <= ry; y++)
            {
                for (int x = -rx; x <= rx; x++)
                {
                    float d = (x * x) / (float)(rx * rx) + (y * y) / (float)(ry * ry);
                    if (d <= 1f)
                    {
                        action(cx + x, cy + y, Mathf.Sqrt(d));
                    }
                }
            }
        }
    }
}

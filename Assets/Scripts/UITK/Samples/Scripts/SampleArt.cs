using System.Collections.Generic;
using UnityEngine;

namespace UITK.Samples
{
    /// <summary>
    /// 샘플용 도트 아이콘/캐릭터를 코드로 생성(16x16, Point 필터). 좌우 대칭 무작위 패턴 + 외곽선.
    /// </summary>
    public static class SampleArt
    {
        static readonly Dictionary<long, Texture2D> s_Cache = new Dictionary<long, Texture2D>();

        public static Texture2D Icon(int seed, float hue) => Make(seed, hue, 16, 0.55f, false);
        public static Texture2D Character(int seed, float hue) => Make(seed + 7919, hue, 16, 0.6f, true);

        /// <summary>단색 아이콘(UI 장식용: 동전, 책 등)</summary>
        public static Texture2D Glyph(string kind)
        {
            long key = kind.GetHashCode() * 31L + 1;
            if (s_Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = NewTexture(12);
            var px = new Color32[12 * 12];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            switch (kind)
            {
                case "coin": Circle(px, 12, new Color32(240, 196, 60, 255), new Color32(150, 100, 20, 255)); break;
                case "point": Circle(px, 12, new Color32(200, 210, 230, 255), new Color32(90, 100, 130, 255)); break;
                case "book": Box(px, 12, 2, 1, 9, 10, new Color32(70, 60, 40, 255), new Color32(236, 196, 80, 255)); break;
                case "star": Star(px, 12, new Color32(170, 176, 186, 255)); break;
                case "arrow": Arrow(px, 12, new Color32(255, 255, 255, 255)); break;
                default: Box(px, 12, 2, 2, 8, 8, new Color32(60, 70, 90, 255), new Color32(200, 210, 230, 255)); break;
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            s_Cache[key] = tex;
            return tex;
        }

        static Texture2D NewTexture(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
        }

        static Texture2D Make(int seed, float hue, int size, float density, bool character)
        {
            long key = ((long)seed << 16) ^ (long)(hue * 1000f) ^ (character ? 1L << 40 : 0);
            if (s_Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var rnd = new System.Random(seed);
            var tex = NewTexture(size);
            var mask = new bool[size, size];
            int half = size / 2;
            for (int y = 2; y < size - 2; y++)
            {
                for (int x = 2; x < half; x++)
                {
                    // 가운데로 갈수록 채워질 확률을 높여 덩어리 모양으로
                    float cx = (half - x) / (float)half;
                    float cy = Mathf.Abs(y - size * 0.5f) / (size * 0.5f);
                    float p = density * (1.2f - cx * 0.6f - cy * 0.5f);
                    if (character && y >= size - 6 && x < half - 2) p *= 0.3f; // 다리 사이 비우기
                    bool on = rnd.NextDouble() < p;
                    mask[x, y] = on;
                    mask[size - 1 - x, y] = on;
                }
                mask[half - 1, y] |= rnd.NextDouble() < 0.7;
                mask[half, y] = mask[half - 1, y];
            }

            Color baseC = Color.HSVToRGB(hue, 0.65f, 0.85f);
            Color lightC = Color.HSVToRGB(hue, 0.35f, 1f);
            Color darkC = Color.HSVToRGB(hue, 0.8f, 0.45f);
            Color outline = new Color(0.08f, 0.08f, 0.12f, 1f);
            Color eye = Color.white;

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = Color.clear;
                    if (mask[x, y])
                    {
                        // 위쪽은 밝게, 아래쪽은 어둡게(텍스처 y=0이 아래)
                        float t = y / (float)size;
                        c = t > 0.66f ? lightC : t < 0.3f ? darkC : baseC;
                    }
                    else if (Neighbor(mask, x, y, size))
                    {
                        c = outline;
                    }
                    px[y * size + x] = c;
                }
            }
            if (character)
            {
                int ey = size - 6;
                if (mask[half - 3, ey] || true) { px[ey * size + half - 3] = eye; px[ey * size + half + 2] = eye; }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            s_Cache[key] = tex;
            return tex;
        }

        static bool Neighbor(bool[,] m, int x, int y, int size)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) != 1) continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < size && ny < size && m[nx, ny]) return true;
                }
            return false;
        }

        static void Circle(Color32[] px, int s, Color32 fill, Color32 edge)
        {
            float r = s * 0.5f - 1f;
            var c = new Vector2(s * 0.5f - 0.5f, s * 0.5f - 0.5f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d <= r - 1) px[y * s + x] = fill;
                    else if (d <= r) px[y * s + x] = edge;
                }
        }

        static void Box(Color32[] px, int s, int x0, int y0, int w, int h, Color32 edge, Color32 fill)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                {
                    bool border = x == x0 || y == y0 || x == x0 + w - 1 || y == y0 + h - 1;
                    px[y * s + x] = border ? edge : fill;
                }
        }

        static void Star(Color32[] px, int s, Color32 c)
        {
            int[] rows = { 0, 0, 1, 2, 4, 5, 5, 4, 2, 2, 1, 0 };
            for (int y = 0; y < s; y++)
            {
                int w = rows[s - 1 - y];
                for (int x = 6 - w; x < 6 + w; x++) if (x >= 0 && x < s) px[y * s + x] = c;
            }
        }

        static void Arrow(Color32[] px, int s, Color32 c)
        {
            for (int i = 0; i < 5; i++)
            {
                px[(6 + i) * s + (3 + i)] = c;
                px[(6 - i) * s + (3 + i)] = c;
                px[(6 + i) * s + (4 + i)] = c;
                px[(6 - i) * s + (4 + i)] = c;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder art in Ege's ink style, generated at runtime: flat fills from his palette,
    /// wobbly dark ink outlines and hatched shading. Swap in drawn sprites later; nothing else
    /// depends on how these look.
    /// </summary>
    public static class InkArt
    {
        // Ege's palette (key caps, Edmund).
        public static readonly Color Ink = new(0.16f, 0.11f, 0.09f);
        public static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        public static readonly Color Paper = new(0.9f, 0.8f, 0.64f);
        public static readonly Color Rust = new(0.86f, 0.4f, 0.18f);
        public static readonly Color Wood = new(0.55f, 0.36f, 0.22f);
        public static readonly Color DarkWood = new(0.33f, 0.21f, 0.14f);
        public static readonly Color Wall = new(0.42f, 0.33f, 0.28f);
        public static readonly Color Floor = new(0.27f, 0.19f, 0.15f);
        public static readonly Color Water = new(0.62f, 0.78f, 0.86f);
        public static readonly Color Brass = new(0.85f, 0.66f, 0.3f);

        const float Ppu = 100f;
        static readonly Dictionary<string, Sprite> cache = new();

        /// <summary>Box with ink outline. Size in world units. hatch = shaded band at the bottom (0..1 of height).</summary>
        public static Sprite Box(float w, float h, Color fill, float hatch = 0.18f, float radius = 0.08f, float ink = 0.045f)
        {
            string key = $"box{w:0.00}x{h:0.00}{fill}{hatch:0.00}{radius:0.00}{ink:0.000}";
            if (cache.TryGetValue(key, out var s) && s != null) return s; // (stale after Play mode without domain reload)

            int pw = Mathf.Max(4, Mathf.RoundToInt(w * Ppu));
            int ph = Mathf.Max(4, Mathf.RoundToInt(h * Ppu));
            float r = radius * Ppu, t = ink * Ppu;
            var px = new Color32[pw * ph];
            var rng = new System.Random(pw * 31 + ph);
            float wobbleSeed = (float)rng.NextDouble() * 10f;

            for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
            {
                // Distance to the rounded-rect border (positive inside), with a little hand-drawn wobble.
                float qx = Mathf.Abs(x + 0.5f - pw * 0.5f) - (pw * 0.5f - r);
                float qy = Mathf.Abs(y + 0.5f - ph * 0.5f) - (ph * 0.5f - r);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                float edge = -(outside + inside - r);
                float wobble = Mathf.PerlinNoise(wobbleSeed + x * 0.05f, y * 0.05f) * t * 0.7f;
                if (edge < 0f) { px[y * pw + x] = new Color32(0, 0, 0, 0); continue; }

                Color c = fill;
                // Paper grain.
                float grain = (Mathf.PerlinNoise(x * 0.3f, y * 0.3f) - 0.5f) * 0.06f;
                c = new Color(c.r + grain, c.g + grain, c.b + grain, c.a);

                // Hatched shading at the bottom (like the key caps).
                if (hatch > 0f && y < ph * hatch && ((x + y) % 9) < 2) c = Color.Lerp(c, Ink, 0.55f);

                // Ink outline.
                if (edge < t + wobble) c = Ink;

                c.a = Mathf.Clamp01(edge) * fill.a;
                px[y * pw + x] = c;
            }

            s = Make(pw, ph, px);
            cache[key] = s;
            return s;
        }

        /// <summary>Ellipse with ink outline.</summary>
        public static Sprite Blob(float w, float h, Color fill, float ink = 0.04f)
        {
            string key = $"blob{w:0.00}x{h:0.00}{fill}{ink:0.000}";
            if (cache.TryGetValue(key, out var s) && s != null) return s; // (stale after Play mode without domain reload)

            int pw = Mathf.Max(4, Mathf.RoundToInt(w * Ppu));
            int ph = Mathf.Max(4, Mathf.RoundToInt(h * Ppu));
            float t = ink * Ppu;
            var px = new Color32[pw * ph];
            for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
            {
                float nx = (x + 0.5f) / pw * 2f - 1f, ny = (y + 0.5f) / ph * 2f - 1f;
                float d = 1f - Mathf.Sqrt(nx * nx + ny * ny);          // 0 at the edge, 1 at centre
                float edgePx = d * Mathf.Min(pw, ph) * 0.5f;
                if (edgePx < 0f) { px[y * pw + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = edgePx < t ? Ink : fill;
                c.a = Mathf.Clamp01(edgePx) * fill.a;
                px[y * pw + x] = c;
            }
            s = Make(pw, ph, px);
            cache[key] = s;
            return s;
        }

        /// <summary>Soft round glow (white, tint with the renderer colour).</summary>
        public static Sprite Glow()
        {
            if (cache.TryGetValue("glow", out var s) && s != null) return s; // (stale after Play mode without domain reload)
            const int n = 128;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            s = Make(n, n, px);
            cache["glow"] = s;
            return s;
        }

        /// <summary>Right-pointing cream arrow with an ink outline ("go this way"). A shape, not text.</summary>
        public static Sprite Arrow()
        {
            if (cache.TryGetValue("arrow", out var s) && s != null) return s; // (stale after Play mode without domain reload)
            const int w = 90, h = 80, t = 6;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Triangle: left edge at x=0, tip at x=w, symmetric around h/2.
                float half = (1f - x / (float)w) * h * 0.5f;
                float dy = Mathf.Abs(y + 0.5f - h * 0.5f);
                float inside = Mathf.Min(half - dy, x + 0.5f);
                if (inside < 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = inside < t ? Ink : Cream;
                c.a = Mathf.Clamp01(inside);
                px[y * w + x] = c;
            }
            s = Make(w, h, px);
            cache["arrow"] = s;
            return s;
        }

        /// <summary>Plain white square (tint it); for flat fills and thin ink lines.</summary>
        public static Sprite Pixel()
        {
            if (cache.TryGetValue("pixel", out var s) && s != null) return s; // (stale after Play mode without domain reload)
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            s = Make(4, 4, px, 4f);
            cache["pixel"] = s;
            return s;
        }

        static Sprite Make(int w, int h, Color32[] px, float ppu = Ppu)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }

        // ---------- Scene helpers ----------

        public static SpriteRenderer Add(string name, Transform parent, Sprite sprite, Vector3 localPos, int order = 0, Color? tint = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (tint.HasValue) sr.color = tint.Value;
            return sr;
        }

        /// <summary>Flat rectangle (world size w x h) using the 1-px sprite.</summary>
        public static SpriteRenderer Rect(string name, Transform parent, float w, float h, Color color, Vector3 localPos, int order = 0)
        {
            var sr = Add(name, parent, Pixel(), localPos, order, color);
            sr.transform.localScale = new Vector3(w, h, 1f);
            return sr;
        }
    }
}

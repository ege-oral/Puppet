using System.Collections.Generic;
using UnityEngine;

namespace Kukla
{
    /// <summary>Placeholder geometri: renkli kutular, etiketler, makas.</summary>
    public static class Prims
    {
        static Material baseMat, lineMat;
        static Shader unlit;
        static readonly Dictionary<Color, Material> lit = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> glow = new Dictionary<Color, Material>();

        static Material BaseMat
        {
            get
            {
                if (baseMat == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                    Object.Destroy(tmp);
                }
                return baseMat;
            }
        }

        public static Material Mat(Color c)
        {
            if (!lit.TryGetValue(c, out var m) || m == null)
            {
                m = new Material(BaseMat) { color = c };
                lit[c] = m;
            }
            return m;
        }

        /// <summary>Işıktan etkilenmeyen parlak malzeme (ekran, lamba, gökyüzü).</summary>
        public static Material Glow(Color c)
        {
            if (glow.TryGetValue(c, out var m) && m != null) return m;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return Mat(c);
            m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            glow[c] = m;
            return m;
        }

        public static Material LineMat
        {
            get
            {
                if (lineMat == null)
                {
                    var sh = Shader.Find("Sprites/Default");
                    if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                    lineMat = new Material(sh);
                }
                return lineMat;
            }
        }

        public static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        // ---------------------------------------------------------------- Sprite yardımcıları

        static Sprite white;

        /// <summary>1x1 birimlik beyaz sprite (renklendirilip ölçeklenir).</summary>
        public static Sprite White
        {
            get
            {
                if (white == null) white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                return white;
            }
        }

        public static Transform SpriteBox(Transform parent, string name, Vector3 pos, Vector2 size, Color c, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = pos;
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            sr.sprite = White;
            sr.color = c;
            sr.sortingOrder = order;
            return sr.transform;
        }

        /// <summary>
        /// Sprite'ı, görseldeki anchor noktası (0-1, sol alttan) pos'a gelecek ve yüksekliği height birim olacak şekilde koyar.
        /// Dönen kök nesne anchor noktasındadır (döndürme/ölçekleme o noktadan olur).
        /// </summary>
        public static Transform SpriteAt(Transform parent, string name, Sprite s, Vector3 pos, float height, int order,
            Vector2 anchor, out SpriteRenderer sr)
        {
            var root = Empty(parent, name, pos);
            sr = new GameObject(s != null ? s.name : name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.sprite = s;
            sr.sortingOrder = order;
            if (s == null) return root;
            float native = s.rect.height / s.pixelsPerUnit;
            float scale = height / native;
            sr.transform.localScale = Vector3.one * scale;
            var anchorPx = new Vector2(anchor.x * s.rect.width, anchor.y * s.rect.height);
            sr.transform.localPosition = (Vector3)((s.pivot - anchorPx) / s.pixelsPerUnit * scale);
            return root;
        }

        /// <summary>a'dan b'ye ip (ip görseli döşenerek). Görsel yoksa düz renk şerit.</summary>
        public static Transform RopeSprite(Transform parent, Vector3 a, Vector3 b, float width, Sprite rope, Color c, int order)
        {
            var sr = new GameObject("Ip").AddComponent<SpriteRenderer>();
            var t = sr.transform;
            t.SetParent(parent, false);
            Vector3 d = b - a;
            t.position = (a + b) * 0.5f;
            t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            sr.sortingOrder = order;
            sr.color = c;
            if (rope != null)
            {
                sr.sprite = rope;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                float natural = rope.rect.width / rope.pixelsPerUnit;
                float scale = width / natural;
                t.localScale = Vector3.one * scale;
                sr.size = new Vector2(natural, d.magnitude / scale);
            }
            else
            {
                sr.sprite = White;
                t.localScale = new Vector3(width, d.magnitude, 1f);
            }
            return t;
        }

        public static Transform Empty(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        public static Transform Box(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go.transform;
        }

        public static Transform GlowBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, PrimitiveType type = PrimitiveType.Cube)
        {
            var t = Box(parent, name, pos, scale, c, type);
            var r = t.GetComponent<Renderer>();
            r.sharedMaterial = Glow(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        public static TextMesh Label(Transform parent, string text, Vector3 pos, float size, Color c)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = UiKit.Font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = UiKit.Font.material;
            return tm;
        }

        public static Light PointLight(Transform parent, Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>İki bıçak ve iki halkadan makas. "BladeA"/"BladeB" çocukları kesme animasyonu için döner.</summary>
        public static Transform Scissors(Transform parent, Vector3 pos)
        {
            var root = Empty(parent, "Makas", pos);
            var metal = new Color(0.8f, 0.82f, 0.86f);
            var handle = new Color(0.85f, 0.15f, 0.15f);
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? 1f : -1f;
                var pivot = Empty(root, i == 0 ? "BladeA" : "BladeB", Vector3.zero);
                pivot.localRotation = Quaternion.Euler(0, 0, 14f * sign);
                Box(pivot, "Blade", new Vector3(0, 0.26f, 0), new Vector3(0.05f, 0.5f, 0.02f), metal);
                Box(pivot, "Ring", new Vector3(0, -0.16f, 0), new Vector3(0.15f, 0.15f, 0.05f), handle);
            }
            Box(root, "Screw", Vector3.zero, Vector3.one * 0.05f, Color.black, PrimitiveType.Sphere);
            return root;
        }
    }
}

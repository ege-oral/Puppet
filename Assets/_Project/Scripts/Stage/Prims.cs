using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder geometry for the stage sets: coloured boxes, glowing boxes, labels, lights.
    /// Same API as Deniz's Kukla.Prims (it shadows it inside this namespace), but it also works in
    /// edit mode, so the scene builder can bake the sets into the scene (visible and editable in the
    /// Scene view) instead of building them only when Play starts. No dependency on _Kukla.
    /// </summary>
    public static class Prims
    {
        static Material baseMat;
        static Shader unlit;
        static Font font;
        static readonly Dictionary<Color, Material> lit = new();
        static readonly Dictionary<Color, Material> glow = new();

        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        static Material BaseMat
        {
            get
            {
                if (baseMat == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                    Kill(tmp);
                }
                return baseMat;
            }
        }

        public static Material Mat(Color c)
        {
            if (!lit.TryGetValue(c, out var m) || m == null)
            {
                m = new Material(BaseMat) { color = c, name = "Box " + ColorUtility.ToHtmlStringRGB(c) };
                lit[c] = m;
            }
            return m;
        }

        /// <summary>Unlit, bright material (screens, lamps, windows).</summary>
        public static Material Glow(Color c)
        {
            if (glow.TryGetValue(c, out var m) && m != null) return m;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return Mat(c);
            m = new Material(unlit) { name = "Glow " + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", c);
            glow[c] = m;
            return m;
        }

        public static Color Shade(Color c, float k) => new(c.r * k, c.g * k, c.b * k, 1f);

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
            Kill(go.GetComponent<Collider>());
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
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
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
    }
}

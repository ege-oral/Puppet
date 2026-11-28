using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// Edmund's small shadow on the back wall, cast by the same light as the hand's
    /// (<see cref="PuppeteerHand"/>): a dark copy of his body parts that moves, dangles and
    /// changes face with him. Strings and the control bar cast none.
    /// Added at runtime by <see cref="PuppeteerHand"/>.
    /// </summary>
    public class PuppetShadow : MonoBehaviour
    {
        [Tooltip("World z of the back wall.")]
        public float wallZ = 1.15f;
        [Tooltip("Offset from Edmund (light from the upper left front).")]
        public Vector2 offset = new(0.4f, -0.25f);
        [Tooltip("Size relative to Edmund (a little bigger: the wall is behind him).")]
        public float scale = 1.08f;
        [Range(0f, 1f)] public float alpha = 0.42f;
        [Tooltip("Same layer as the hand's shadow: over the set, under the puppets.")]
        public int sortingOrder = -10;
        [Tooltip("Seconds the shadow trails him (like the hand's).")]
        public float follow = 0.06f;

        [Tooltip("Thickness of the strings' shadows (world units).")]
        public float stringWidth = 0.035f;

        Transform rig, body, root, stringRoot;
        PuppetRig puppet;
        PuppeteerHand hand;
        readonly Transform[] stringShadows = new Transform[5];
        readonly SpriteRenderer[] stringSr = new SpriteRenderer[5];
        readonly List<(SpriteRenderer src, SpriteRenderer dst)> parts = new();
        Vector3 vel;
        static Material mat;

        public void Init(Transform rigRoot, float wall, Vector2 off, PuppeteerHand h = null)
        {
            rig = rigRoot;
            hand = h;
            wallZ = wall;
            offset = off;
        }

        void Start()
        {
            if (rig == null) rig = transform;
            body = rig.Find("Body");
            if (body == null) { enabled = false; return; }
            if (mat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/PuppetShadow");
                mat = sh != null && sh.isSupported ? new Material(sh) { name = "Puppet Shadow (runtime)" } : null;
            }

            root = new GameObject("Edmund Shadow").transform;
            foreach (var src in body.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var dst = new GameObject(src.name + " (shadow)").AddComponent<SpriteRenderer>();
                dst.transform.SetParent(root, false);
                dst.sortingOrder = sortingOrder;
                if (mat != null) dst.sharedMaterial = mat;
                parts.Add((src, dst));
            }
            // The strings: thin dark lines from his shadow up to the rings on the hand's shadow.
            puppet = rig.GetComponent<PuppetRig>();
            if (puppet != null)
            {
                stringRoot = new GameObject("Edmund String Shadows").transform; // unscaled: lines are sized in world units
                var px = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                for (int i = 0; i < 5; i++)
                {
                    var sr = new GameObject("String (shadow)").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(stringRoot, false);
                    sr.sprite = px;
                    sr.sortingOrder = sortingOrder;
                    if (mat != null) sr.sharedMaterial = mat;
                    stringSr[i] = sr;
                    stringShadows[i] = sr.transform;
                }
            }
            root.position = Target();
            Sync();
        }

        Vector3 Target() => new(rig.position.x + offset.x, rig.position.y + offset.y, wallZ);

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (stringRoot != null) Destroy(stringRoot.gameObject);
        }

        void LateUpdate() => Sync();

        void Sync()
        {
            if (root == null) return;
            root.position = Vector3.SmoothDamp(root.position, Target(), ref vel, follow);
            root.rotation = rig.rotation;
            var rs = rig.lossyScale;
            root.localScale = new Vector3(rs.x, rs.y, 1f) * scale; // signed: he turns, it turns
            // Lifted high (set changes) there is no wall behind him: the shadow fades, like the hand's.
            float a = alpha * Mathf.Clamp01(1f - rig.position.y / 1.5f);
            var c = new Color(0f, 0f, 0f, a);
            foreach (var (src, dst) in parts)
            {
                bool on = src != null && src.enabled && src.gameObject.activeInHierarchy && src.sprite != null;
                dst.enabled = on && a > 0.001f;
                if (!dst.enabled) continue;
                dst.sprite = src.sprite; // the face changes
                dst.flipX = src.flipX;
                dst.flipY = src.flipY;
                dst.color = c;
                // Same pose relative to Edmund, re-drawn around the shadow's root.
                var t = dst.transform;
                var lp = rig.InverseTransformPoint(src.transform.position);
                t.localPosition = new Vector3(lp.x, lp.y, 0f);
                t.localRotation = Quaternion.Inverse(rig.rotation) * src.transform.rotation;
                var ss = src.transform.lossyScale;
                t.localScale = new Vector3(ss.x / rs.x, ss.y / rs.y, 1f);
            }
            SyncStrings(c);
        }

        // Where a point on Edmund falls on the wall (through his shadow).
        Vector3 OnWall(Vector3 p)
        {
            var w = root.TransformPoint(rig.InverseTransformPoint(p));
            w.z = wallZ;
            return w;
        }

        void SyncStrings(Color c)
        {
            if (puppet == null) return;
            for (int i = 0; i < 5; i++)
            {
                var sr = stringSr[i];
                var s = puppet.StringTransform(i);
                bool on = s != null && s.gameObject.activeInHierarchy && c.a > 0.001f;
                sr.enabled = on;
                if (!on) continue;
                Vector3 bottom = OnWall(puppet.StringBottom(i));
                // The top ties onto the hand's shadow (so the two shadows hang together), else onto his own.
                Vector3 ring = puppet.Anchor(i).position;
                // Leg strings (2, 3) hang from the bar itself, not from a ring: tie them onto its shadow.
                if (hand != null && (i == 2 || i == 3)) ring = hand.OnBarUnderside(ring);
                if (hand == null || !hand.TryShadowOf(ring, out var top)) top = OnWall(ring);
                top.z = wallZ;
                Vector3 d = top - bottom;
                var t = stringShadows[i];
                t.position = (top + bottom) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, d);
                t.localScale = new Vector3(stringWidth, d.magnitude, 1f);
                sr.color = c;
            }
        }
    }
}

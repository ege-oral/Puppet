using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The drawn accordion (Prop_Accordion) while Edmund carries it: drawn in front of his body
    /// (under his strings), and cut in three so only the bellows squeeze while the two ends keep
    /// their drawn shape. Put back on its chair, it draws as before.
    /// </summary>
    public class HeldAccordion : MonoBehaviour
    {
        [Tooltip("Sorting order of the accordion while carried: above Edmund's torso (12), below his strings (14).")]
        public int carriedOrder = 13;
        [Tooltip("Where the bellows start / end in the drawing (0..1 of its width).")]
        [Range(0f, 1f)] public float bellowsFrom = 0.38f, bellowsTo = 0.815f;

        readonly List<(SpriteRenderer sr, int order)> saved = new();
        SpriteRenderer body;
        Transform left, mid, right;
        float leftW, midW, rightW, fullW;
        bool carried;

        /// <summary>Edmund picks it up.</summary>
        public void Carry()
        {
            if (carried) return;
            carried = true;
            saved.Clear();
            int baseOrder = int.MaxValue;
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true)) baseOrder = Mathf.Min(baseOrder, sr.sortingOrder);
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            {
                saved.Add((sr, sr.sortingOrder));
                sr.sortingOrder = carriedOrder + (sr.sortingOrder - baseOrder); // keep their stacking (dust on top)
            }
            EnsureSlices();
            SetSqueeze(1f);
        }

        /// <summary>Back on its chair.</summary>
        public void PutDown()
        {
            if (!carried) return;
            carried = false;
            SetSqueeze(1f);
            foreach (var (sr, order) in saved) if (sr != null) sr.sortingOrder = order;
            saved.Clear();
        }

        /// <summary>1 = as drawn; below 1 squeezed, above 1 pulled open (only the bellows change).</summary>
        public void SetSqueeze(float f)
        {
            if (mid == null) return;
            mid.localScale = new Vector3(f, 1f, 1f);
            float half = midW * f * 0.5f;
            left.localPosition = new Vector3(-half - leftW * 0.5f, 0f, 0f);
            right.localPosition = new Vector3(half + rightW * 0.5f, 0f, 0f);
        }

        // Replace the single drawing with three slices that line up exactly when f = 1.
        void EnsureSlices()
        {
            if (mid != null) return;
            body = transform.Find("Body")?.GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null) return;
            var sp = body.sprite;
            var tex = sp.texture;
            var r = sp.textureRect;
            float ppu = sp.pixelsPerUnit;
            float x0 = r.x + r.width * bellowsFrom, x1 = r.x + r.width * bellowsTo;
            fullW = r.width / ppu;
            leftW = (x0 - r.x) / ppu;
            midW = (x1 - x0) / ppu;
            rightW = (r.xMax - x1) / ppu;
            // The slices sit around the bellows' centre; shift the group so it lines up with the drawing.
            var pivot = new GameObject("Slices").transform;
            pivot.SetParent(body.transform, false);
            pivot.localPosition = new Vector3(-fullW * 0.5f + leftW + midW * 0.5f, 0f, 0f);
            Transform Slice(string n, float a, float b)
            {
                var sr = new GameObject(n).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(pivot, false);
                sr.sprite = Sprite.Create(tex, new Rect(a, r.y, b - a, r.height), new Vector2(0.5f, 0.5f), ppu);
                sr.sortingOrder = body.sortingOrder;
                sr.color = body.color;
                return sr.transform;
            }
            left = Slice("EndL", r.x, x0);
            mid = Slice("Bellows", x0, x1);
            right = Slice("EndR", x1, r.xMax);
            body.enabled = false;
        }

        void LateUpdate()
        {
            // Keep the slices' colour and order in step with the body (night tint, carried order).
            if (body == null || mid == null) return;
            foreach (Transform t in mid.parent)
            {
                var sr = t.GetComponent<SpriteRenderer>();
                sr.color = body.color;
                sr.sortingOrder = body.sortingOrder;
            }
        }
    }
}

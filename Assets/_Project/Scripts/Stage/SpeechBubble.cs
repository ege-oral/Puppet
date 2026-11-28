using Puppet.Prototype;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// A comic speech bubble that floats above someone's head (screen-space UI, follows the
    /// target through the camera). Pops in with a little overshoot, shrinks away when hidden.
    /// Optionally shows a key cap hint (an up arrow = "press Up").
    /// </summary>
    public class SpeechBubble : MonoBehaviour
    {
        public RectTransform canvasRoot;
        public Camera cam;
        [Tooltip("World-space offset above the target's pivot (feet) where the bubble's tail points.")]
        public Vector3 headOffset = new(0f, 1.9f, 0f);
        [Tooltip("The bubble sits beside the head (canvas px) so it never covers the strings above him.")]
        public float sideOffset = 185f;
        [Tooltip("Keep the bubble this far inside the screen edges (canvas px).")]
        public float screenMargin = 30f;

        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);

        RectTransform root, body, tailRoot, tailFillRoot;
        Text label;
        GameObject keyHint;
        Transform target;
        bool visible;
        float t; // 0 hidden .. 1 shown

        public bool Visible => visible;

        void Awake() => Build();

        /// <summary>Show <paramref name="text"/> over <paramref name="who"/>. Same text again = no re-pop.</summary>
        public void Show(Transform who, string text, bool upKeyHint)
        {
            bool changed = !visible || who != target || label.text != text;
            target = who;
            label.text = text;
            keyHint.SetActive(upKeyHint);
            visible = true;
            if (changed) t = Mathf.Min(t, 0.2f); // re-pop
        }

        public void Hide() => visible = false;

        void LateUpdate()
        {
            t = Mathf.MoveTowards(t, visible ? 1f : 0f, Time.deltaTime / (visible ? 0.28f : 0.14f));
            root.gameObject.SetActive(t > 0f && target != null);
            if (t <= 0f || target == null) return;

            // Follow the head on screen.
            var screen = cam.WorldToScreenPoint(target.position + headOffset * target.lossyScale.y / 0.55f);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, cam, out var local))
                root.anchoredPosition = local;

            // Pop: ease-out-back overshoot in, quick shrink out.
            float s = visible ? EaseOutBack(t) : t;
            root.localScale = Vector3.one * s;
            // Width follows the text. The body sits to the left of the head (the strings are
            // above him), the tail stays on the head; pushed right if it would leave the screen.
            float w = Mathf.Max(170f, label.preferredWidth + (keyHint.activeSelf ? 120f : 56f));
            body.sizeDelta = new Vector2(w, 92f);
            float bodyX = -sideOffset - w * 0.5f + 40f;
            float half = canvasRoot.rect.width * 0.5f;
            float leftEdge = root.anchoredPosition.x + bodyX - w * 0.5f;
            if (leftEdge < -half + screenMargin) bodyX += (-half + screenMargin) - leftEdge;
            body.anchoredPosition = new Vector2(bodyX, 34f);
            var tailPos = new Vector2(Mathf.Clamp(-sideOffset * 0.35f, bodyX - w * 0.5f + 30f, bodyX + w * 0.5f - 30f), 0f);
            tailRoot.anchoredPosition = tailFillRoot.anchoredPosition = tailPos;
            label.rectTransform.offsetMin = new Vector2(22f, 0f);
            label.rectTransform.offsetMax = new Vector2(keyHint.activeSelf ? -92f : -22f, 0f);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        void Build()
        {
            root = new GameObject("Speech Bubble", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvasRoot, false);
            root.pivot = new Vector2(0.5f, 0f); // grows up from the tail tip

            // Tail (a small rotated square) pointing down at the head.
            // Ink part goes under the body, the cream part over it (opens the outline where they join).
            tailRoot = new GameObject("TailInk", typeof(RectTransform)).GetComponent<RectTransform>();
            tailRoot.SetParent(root, false);
            var tail = Img("Tail", tailRoot, Ink, new Vector2(30f, 30f), new Vector2(0f, 26f));
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tailFillRoot = new GameObject("TailFill", typeof(RectTransform)).GetComponent<RectTransform>();
            tailFillRoot.SetParent(root, false);
            var tailFill = Img("Fill", tailFillRoot, Cream, new Vector2(22f, 22f), new Vector2(0f, 29f));
            tailFill.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(root, false);
            body.pivot = new Vector2(0.5f, 0f);
            body.anchoredPosition = new Vector2(0f, 34f);
            var outline = body.gameObject.AddComponent<Image>();
            outline.sprite = Rounded();
            outline.type = Image.Type.Sliced;
            outline.color = Ink;
            var fill = Img("Fill", body, Cream, Vector2.zero, Vector2.zero);
            fill.sprite = Rounded();
            fill.type = Image.Type.Sliced;
            Stretch(fill.rectTransform, 5f);
            tailFillRoot.SetAsLastSibling();

            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.rectTransform.SetParent(body, false);
            Stretch(label.rectTransform, 0f);
            label.font = Resources.Load<Font>("Fonts/PirataOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 46;
            label.color = Ink;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Key hint: a small cream key cap with an up arrow, on the bubble's right.
            keyHint = new GameObject("Key ↑", typeof(RectTransform));
            var kr = (RectTransform)keyHint.transform;
            kr.SetParent(body, false);
            kr.anchorMin = kr.anchorMax = new Vector2(1f, 0.5f);
            kr.anchoredPosition = new Vector2(-44f, 0f);
            var cap = Img("Cap", kr, Ink, new Vector2(58f, 62f), Vector2.zero);
            cap.sprite = Rounded();
            cap.type = Image.Type.Sliced;
            var capFill = Img("CapFill", kr, Cream, new Vector2(50f, 54f), new Vector2(0f, 2f));
            capFill.sprite = Rounded();
            capFill.type = Image.Type.Sliced;
            var arrow = Img("Arrow", kr, Ink, new Vector2(30f, 34f), new Vector2(0f, 2f));
            arrow.sprite = InkArt.Arrow();
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            root.gameObject.SetActive(false);
        }

        static Image Img(string name, Transform parent, Color c, Vector2 size, Vector2 pos)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = size;
            img.rectTransform.anchoredPosition = pos;
            img.color = c;
            return img;
        }

        static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
        }

        static Sprite rounded;

        // White rounded rect with 9-slice borders (tint with Image.color).
        static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            const int n = 64, r = 22;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float qx = Mathf.Max(Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - r), 0f);
                float qy = Mathf.Max(Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - r), 0f);
                float a = Mathf.Clamp01(r - Mathf.Sqrt(qx * qx + qy * qy) + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return rounded;
        }
    }
}

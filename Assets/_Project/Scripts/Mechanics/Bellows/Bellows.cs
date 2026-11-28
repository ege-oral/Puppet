using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// The accordion's bellows, played with the Space bar (thumb) while the fingers play the melody.
    /// Hold Space = squeeze the bellows shut, release = it opens again. A ghost outline shows where
    /// the bellows should be on the beat (closing over <see cref="beatsPerStroke"/> beats, then
    /// opening); staying on it keeps the music full. No text: a picture of the bellows + a space key.
    /// </summary>
    public class Bellows : MonoBehaviour
    {
        public BeatClock clock;
        public RectTransform canvasRoot;

        [Header("Feel")]
        [Tooltip("Beats to squeeze shut, and the same to open again.")]
        public float beatsPerStroke = 2f;
        [Tooltip("How far off (0..1 of the stroke) still counts as partly right.")]
        public float tolerance = 0.3f;

        [Header("Widget (canvas px)")]
        public Vector2 widgetPos = new(-700f, 120f);

        public bool Running { get; private set; }
        /// <summary>0 = wide open, 1 = squeezed shut.</summary>
        public float Position { get; private set; }
        public float Target { get; private set; }
        /// <summary>Smoothed 0..1, for the music and the colour.</summary>
        public float Accuracy { get; private set; } = 1f;
        /// <summary>Average accuracy since the last <see cref="ResetPhrase"/>.</summary>
        public float PhraseAccuracy => phraseFrames > 0 ? phraseSum / phraseFrames : 1f;

        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);
        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Rust = new(0.86f, 0.4f, 0.18f);
        static readonly Color Good = new(0.98f, 0.82f, 0.35f);
        static readonly Color Bad = new(0.86f, 0.24f, 0.2f);
        static readonly Color KeyRed = new(0.85f, 0.3f, 0.2f);

        RectTransform root, bellowsBody, ghost, leftEnd, rightEnd;
        Image bodyImg, keyImg;
        readonly RectTransform[] pleats = new RectTransform[6];
        float phraseSum;
        int phraseFrames;
        float show;

        const float OpenWidth = 300f, ClosedWidth = 90f, Height = 150f, EndWidth = 56f;

        void Awake() => Build();

        public void Begin()
        {
            Running = true;
            Position = 0f;
            Accuracy = 1f;
            ResetPhrase();
        }

        public void End() => Running = false;

        public void ResetPhrase() { phraseSum = 0f; phraseFrames = 0; }

        void Update()
        {
            float dt = Time.deltaTime;
            show = Mathf.MoveTowards(show, Running ? 1f : 0f, dt / 0.3f);
            root.gameObject.SetActive(show > 0f);
            if (show <= 0f) return;

            bool held = false;
            var kb = Keyboard.current;
            if (kb != null && Running) held = kb.spaceKey.isPressed;

            if (Running)
            {
                float spb = clock != null ? clock.SecondsPerBeat : 0.8f;
                float stroke = Mathf.Max(0.05f, beatsPerStroke * spb);
                Position = Mathf.Clamp01(Position + (held ? 1f : -1f) * dt / stroke);

                // Target: a triangle on the beat (shut over one stroke, open over the next).
                double beat = clock != null && clock.IsRunning ? clock.Beat : Time.time / spb;
                float phase = (float)(beat % (2.0 * beatsPerStroke)) / beatsPerStroke; // 0..2
                if (phase < 0f) phase += 2f;
                Target = phase < 1f ? phase : 2f - phase;

                float acc = 1f - Mathf.Clamp01(Mathf.Abs(Position - Target) / tolerance);
                phraseSum += acc;
                phraseFrames++;
                Accuracy = Mathf.Lerp(Accuracy, acc, 1f - Mathf.Exp(-6f * dt));
            }

            // Draw: the real bellows (filled) over the ghost outline (where it should be).
            float w = Mathf.Lerp(OpenWidth, ClosedWidth, Position);
            float gw = Mathf.Lerp(OpenWidth, ClosedWidth, Target);
            bellowsBody.sizeDelta = new Vector2(w, Height);
            ghost.sizeDelta = new Vector2(gw + 16f, Height + 16f);
            leftEnd.anchoredPosition = new Vector2(-w * 0.5f - EndWidth * 0.5f, 0f);
            rightEnd.anchoredPosition = new Vector2(w * 0.5f + EndWidth * 0.5f, 0f);
            for (int i = 0; i < pleats.Length; i++)
                pleats[i].anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.5f, w * 0.5f, (i + 1f) / (pleats.Length + 1f)), 0f);
            bodyImg.color = Color.Lerp(Bad, Good, Accuracy);
            keyImg.color = held ? KeyRed : Cream;
            root.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, show);
        }

        void Build()
        {
            root = new GameObject("Bellows", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvasRoot, false);
            root.anchoredPosition = widgetPos;

            // Ghost: where the bellows should be (a cream outline).
            ghost = Rect("Ghost", root, Cream, Vector2.zero);
            var ghostImg = ghost.GetComponent<Image>();
            ghostImg.sprite = RoundedFrame();
            ghostImg.type = Image.Type.Sliced;

            var bodyOutline = Rect("BodyOutline", root, Ink, Vector2.zero);
            bellowsBody = Rect("Body", bodyOutline, Good, Vector2.zero);
            bodyImg = bellowsBody.GetComponent<Image>();
            // The outline follows the body's size.
            bodyOutline.gameObject.AddComponent<FollowSize>().target = bellowsBody;
            for (int i = 0; i < pleats.Length; i++)
            {
                pleats[i] = Rect("Pleat", bellowsBody, Ink, Vector2.zero);
                pleats[i].sizeDelta = new Vector2(6f, Height - 10f);
            }
            // End plates: an ink outline with the rust plate on top (children draw over parents).
            leftEnd = Rect("EndL", root, Ink, new Vector2(EndWidth + 8f, Height + 38f));
            rightEnd = Rect("EndR", root, Ink, new Vector2(EndWidth + 8f, Height + 38f));
            foreach (var e in new[] { leftEnd, rightEnd })
            {
                Rect("Plate", e, Rust, new Vector2(EndWidth, Height + 30f));
                for (int i = 0; i < 3; i++) // brass buttons
                {
                    var b = Rect("Button", e, new Color(0.95f, 0.75f, 0.35f), new Vector2(14f, 14f));
                    b.anchoredPosition = new Vector2(0f, 40f - i * 40f);
                }
            }

            // The space bar (a wide key cap) under it: red while held.
            var keyOutline = Rect("SpaceKey", root, Ink, new Vector2(330f, 70f));
            keyOutline.anchoredPosition = new Vector2(0f, -Height * 0.5f - 80f);
            keyImg = Rect("Cap", keyOutline, Cream, new Vector2(318f, 58f)).GetComponent<Image>();
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
            label.rectTransform.SetParent(keyOutline, false);
            label.rectTransform.sizeDelta = new Vector2(318f, 58f);
            label.font = Resources.Load<Font>("Fonts/PirataOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 38;
            label.color = Ink;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = "space";
            root.gameObject.SetActive(false);
        }

        static RectTransform Rect(string name, Transform parent, Color c, Vector2 size)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = size;
            img.color = c;
            img.raycastTarget = false;
            return img.rectTransform;
        }

        static Sprite frame;

        // A rounded rectangle outline (9-sliced), for the ghost.
        static Sprite RoundedFrame()
        {
            if (frame != null) return frame;
            const int n = 64, r = 16, t = 5;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float ax = Mathf.Abs(x + 0.5f - n * 0.5f), ay = Mathf.Abs(y + 0.5f - n * 0.5f);
                float qx = ax - (n * 0.5f - r), qy = ay - (n * 0.5f - r);
                // Distance inside the rounded border: round in the corners, straight along the sides.
                float d = qx > 0f && qy > 0f ? r - Mathf.Sqrt(qx * qx + qy * qy) : Mathf.Min(n * 0.5f - ax, n * 0.5f - ay);
                float a = Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(t - d + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            frame = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return frame;
        }

        class FollowSize : MonoBehaviour
        {
            public RectTransform target;
            void LateUpdate()
            {
                if (target == null) return;
                ((RectTransform)transform).sizeDelta = target.sizeDelta + new Vector2(8f, 8f);
                target.sizeDelta = target.sizeDelta; // (target is our child: stays centred)
            }
        }
    }
}

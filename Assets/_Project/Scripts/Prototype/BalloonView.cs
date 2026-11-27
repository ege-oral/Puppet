using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// UI for Version 1. The live balloon sits in the middle of the screen; grabbed
    /// (held) letters slide left like a typewriter carriage.
    /// </summary>
    public class BalloonView : MonoBehaviour
    {
        public BalloonGame game;

        [Header("Layout (reference 1920x1080)")]
        public Vector2 rowCenter = new(-120f, 120f);
        public float spacing = 210f;
        public float balloonSize = 190f;

        static readonly Color FreshColor = new(0.95f, 0.85f, 0.55f);
        static readonly Color DangerColor = new(1f, 0.25f, 0.2f);

        class Slot
        {
            public RectTransform root;
            public Image body, rope;
            public Text label;
            public CanvasGroup group;
            public BalloonState shown = BalloonState.Hidden;
            public float animTime;
            public Vector2 pos;
            public bool placed;
            public bool done;
        }

        readonly List<Slot> slots = new();
        Font font;
        Sprite circle;
        RectTransform rowRoot;
        Text headerText, messageText, statsText, popText;
        Image beatDot;
        readonly List<Image> dots = new();
        float popTextAlpha;

        void Awake() => Build();

        void OnEnable() { if (game != null) game.BalloonPopped += OnPopped; }
        void OnDisable() { if (game != null) game.BalloonPopped -= OnPopped; }

        void OnPopped(Balloon b) => popTextAlpha = 1f;

        void Update()
        {
            var balloons = game.Balloons;
            double beat = game.Beat;
            float beatPulse = game.CurrentPhase == BalloonGame.Phase.Idle
                ? 0f
                : Mathf.Pow(1f - Mathf.Repeat((float)beat, 1f), 4f);

            while (slots.Count < balloons.Count) slots.Add(NewSlot());

            int layoutIndex = Mathf.Min(game.CurrentIndex, Mathf.Max(0, balloons.Count - 1));

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                var state = i < balloons.Count ? balloons[i].state : BalloonState.Hidden;
                // Keep the animation of a balloon that just disappeared playing out.
                if (state == BalloonState.Hidden && !s.done &&
                    (s.shown == BalloonState.Popped || s.shown == BalloonState.Released))
                    state = s.shown;

                if (state != s.shown)
                {
                    s.shown = state;
                    s.animTime = 0f;
                    s.done = false;
                    if (state == BalloonState.Inflating) s.placed = false;
                }
                s.animTime += Time.deltaTime;

                bool visible = state != BalloonState.Hidden && !s.done;
                s.root.gameObject.SetActive(visible);
                if (!visible) continue;

                var b = i < balloons.Count ? balloons[i] : null;
                if (b != null) s.label.text = KeyLayout.Label(b.key);

                Vector2 target = new((i - layoutIndex) * spacing, 0f);
                if (!s.placed) { s.pos = target; s.placed = true; }
                s.pos = Vector2.Lerp(s.pos, target, 1f - Mathf.Exp(-14f * Time.deltaTime));

                float scale = 1f, alpha = 1f, rot = 0f;
                Color color = FreshColor;
                Vector2 offset = Vector2.zero;

                switch (state)
                {
                    case BalloonState.Inflating:
                    {
                        float p = b != null ? b.Progress(beat) : 0f;
                        scale = Mathf.Lerp(0.35f, 1.2f, p) * (1f + beatPulse * 0.06f);
                        color = Color.Lerp(FreshColor, DangerColor, p * p);
                        rot = Mathf.Sin(Time.time * (8f + 20f * p)) * 10f * p;
                        s.label.color = new Color(0.15f, 0.1f, 0.1f);
                        break;
                    }
                    case BalloonState.Held:
                    {
                        KeyLayout.TryGetLimb(b.key, out var limb);
                        color = KeyLayout.LimbColor(limb);
                        scale = 0.85f + Mathf.Sin(Time.time * 6f + i) * 0.03f + beatPulse * 0.05f;
                        s.label.color = Color.white;
                        break;
                    }
                    case BalloonState.Popped:
                    {
                        float t = s.animTime / 0.25f;
                        scale = Mathf.Lerp(1.2f, 1.9f, t);
                        alpha = 1f - t;
                        color = DangerColor;
                        if (t >= 1f) s.done = true;
                        break;
                    }
                    case BalloonState.Released:
                    {
                        float t = s.animTime / 0.8f;
                        KeyLayout.TryGetLimb(b != null ? b.key : default, out var limb);
                        color = KeyLayout.LimbColor(limb);
                        scale = 0.85f;
                        offset = new Vector2(Mathf.Sin(t * 6f + i) * 20f, t * t * 700f);
                        alpha = 1f - t;
                        if (t >= 1f) s.done = true;
                        break;
                    }
                }

                s.root.anchoredPosition = s.pos + offset;
                s.root.localScale = Vector3.one * scale;
                s.root.localRotation = Quaternion.Euler(0, 0, rot);
                s.body.color = color;
                s.group.alpha = alpha;
            }

            UpdateHud(balloons, beat, beatPulse);
        }

        void UpdateHud(IReadOnlyList<Balloon> balloons, double beat, float beatPulse)
        {
            var phase = game.CurrentPhase;

            headerText.text = phase == BalloonGame.Phase.Idle
                ? "VERSION 1 · BALLOONS"
                : $"SEQUENCE {game.SequenceNumber}   ·   ATTEMPT {game.Attempt}/{game.MaxAttempts}";

            statsText.text = $"DONE {game.Completed}\nSKIPPED {game.Abandoned}";

            int until = Mathf.CeilToInt((float)(game.NextStartBeat - beat));
            messageText.text = phase switch
            {
                BalloonGame.Phase.Idle =>
                    "Press the letter before its balloon pops — and KEEP HOLDING it.\n" +
                    "Hold the whole sequence to cut free.\n\nPress SPACE to start",
                BalloonGame.Phase.Waiting => until > 0 ? $"{until}" : "",
                BalloonGame.Phase.Success => "RELEASE ALL KEYS",
                BalloonGame.Phase.Failed => game.Attempt == 1
                    ? $"New sequence in {Mathf.Max(until, 0)}"
                    : $"Retry {game.Attempt}/{game.MaxAttempts} in {Mathf.Max(until, 0)}",
                _ => "",
            };

            popTextAlpha = Mathf.MoveTowards(popTextAlpha, 0f, Time.deltaTime * 2f);
            popText.color = new Color(1f, 0.3f, 0.25f, popTextAlpha);
            popText.rectTransform.localScale = Vector3.one * (1f + (1f - popTextAlpha) * 0.4f);

            // Progress dots
            while (dots.Count < balloons.Count) dots.Add(NewDot());
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < balloons.Count;
                dots[i].gameObject.SetActive(on && phase != BalloonGame.Phase.Idle);
                if (!on) continue;
                float x = (i - (balloons.Count - 1) * 0.5f) * 40f;
                dots[i].rectTransform.anchoredPosition = new Vector2(rowCenter.x + x, rowCenter.y - 190f);
                var st = balloons[i].state;
                dots[i].color = st == BalloonState.Held || st == BalloonState.Released
                    ? new Color(1f, 0.85f, 0.3f)
                    : new Color(1f, 1f, 1f, 0.25f);
            }

            beatDot.color = new Color(1f, 1f, 1f, 0.15f + beatPulse * 0.85f);
            beatDot.rectTransform.localScale = Vector3.one * (1f + beatPulse * 0.4f);
        }

        // ---------- Construction ----------

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = MakeCircle(128);

            var canvasGo = new GameObject("BalloonUI", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            var cam = Camera.main;
            if (cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            rowRoot = Rect("Row", root);
            rowRoot.anchorMin = rowRoot.anchorMax = new Vector2(0.5f, 0.5f);
            rowRoot.sizeDelta = Vector2.zero;
            rowRoot.anchoredPosition = rowCenter;

            headerText = Txt("Header", root, 34, TextAnchor.UpperCenter);
            Place(headerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1200, 60));

            statsText = Txt("Stats", root, 28, TextAnchor.UpperLeft);
            Place(statsText.rectTransform, new Vector2(0f, 1f), new Vector2(40, -40), new Vector2(400, 120), new Vector2(0, 1));

            messageText = Txt("Message", root, 42, TextAnchor.MiddleCenter);
            Place(messageText.rectTransform, new Vector2(0.5f, 0f), new Vector2(rowCenter.x - 150f, 170), new Vector2(1400, 260));
            messageText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);

            popText = Txt("Pop", root, 90, TextAnchor.MiddleCenter);
            popText.text = "POP!";
            popText.fontStyle = FontStyle.Bold;
            Place(popText.rectTransform, new Vector2(0.5f, 0.5f), rowCenter + new Vector2(0, 190), new Vector2(500, 140));

            beatDot = Img("BeatDot", root, Color.white);
            beatDot.sprite = circle;
            Place(beatDot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(26, 26));
        }

        Slot NewSlot()
        {
            var s = new Slot();
            s.root = Rect("Balloon", rowRoot);
            s.root.sizeDelta = new Vector2(balloonSize, balloonSize);
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();

            s.rope = Img("Rope", s.root, new Color(1f, 1f, 1f, 0.7f));
            Place(s.rope.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -balloonSize * 0.5f - 45f), new Vector2(3, 90));

            s.body = Img("Body", s.root, FreshColor);
            s.body.sprite = circle;
            var brt = s.body.rectTransform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;

            s.label = Txt("Letter", s.root, 96, TextAnchor.MiddleCenter);
            s.label.fontStyle = FontStyle.Bold;
            var lrt = s.label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;

            s.root.gameObject.SetActive(false);
            return s;
        }

        Image NewDot()
        {
            var d = Img("Dot", rowRoot.parent, Color.white);
            d.sprite = circle;
            var rt = d.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(22, 22);
            return d;
        }

        static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                // Soft highlight towards the top-left so it reads as a balloon.
                float shade = Mathf.Clamp01(1f - Mathf.Sqrt((dx + r * 0.35f) * (dx + r * 0.35f) + (dy - r * 0.35f) * (dy - r * 0.35f)) / (r * 0.5f));
                byte v = (byte)(215 + shade * 40f);
                px[y * size + x] = new Color32(v, v, v, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image Img(string name, Transform parent, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, int size, TextAnchor align)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}

using System.Collections.Generic;
using PuppetGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// Version 1 (balloons) skinned with the team's typewriter UI.
    /// The live balloon is a cream key cap that inflates where the word sits; once grabbed
    /// it turns into the red "pressed" cap and slides left like a typewriter carriage.
    /// The VirtualKeyboard below mirrors the physical keys (red = held).
    /// </summary>
    public class BalloonView : MonoBehaviour
    {
        public BalloonGame game;
        public VirtualKeyboard keyboard;
        [Tooltip("The Canvas (1920x1080 reference) to build the HUD under.")]
        public RectTransform canvasRoot;
        [Tooltip("Same key-cap art as the VirtualKeyboard (normal = cream, pressed = red).")]
        public List<VirtualKeyboard.KeySprites> capSprites = new();

        [Header("Layout (1920x1080 reference)")]
        public Vector2 rowCenter = new(0f, 235f);
        public float spacing = 200f;
        public float capWidth = 190f;

        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Red = new(0.88f, 0.27f, 0.17f);
        static readonly Color DangerTint = new(1f, 0.62f, 0.5f);
        const float ArtAspect = 197f / 224f;

        class Slot
        {
            public RectTransform root;
            public Image cap, rope;
            public CanvasGroup group;
            public BalloonState shown = BalloonState.Hidden;
            public float animTime;
            public Vector2 pos;
            public bool placed, done;
        }

        readonly List<Slot> slots = new();
        readonly Dictionary<Key, VirtualKeyboard.KeySprites> spriteMap = new();
        readonly List<Image> dots = new();
        Font font;
        Sprite circle;
        RectTransform rowRoot;
        Text headerText, feedbackText, statsText;
        Image beatDot;
        float feedbackFlash;

        void Awake()
        {
            foreach (var s in capSprites) spriteMap[s.key] = s;
            Build();
        }

        void OnEnable()
        {
            if (game == null) return;
            game.BalloonPopped += OnPopped;
            game.BalloonSpawned += OnSpawned;
            game.WrongKey += OnWrongKey;
        }

        void OnDisable()
        {
            if (game == null) return;
            game.BalloonPopped -= OnPopped;
            game.BalloonSpawned -= OnSpawned;
            game.WrongKey -= OnWrongKey;
        }

        void OnWrongKey(Key key)
        {
            keyboard?.GetView(key)?.Shake();
            feedbackFlash = Mathf.Max(feedbackFlash, 0.7f);
        }

        void OnPopped(Balloon b)
        {
            feedbackFlash = 1f;
            keyboard?.GetView(b.key)?.Shake();
        }

        // Wiggle the matching key on the keyboard so the player can find it.
        void OnSpawned(Balloon b) => keyboard?.GetView(b.key)?.Shake(0.6f);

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
                var b = i < balloons.Count ? balloons[i] : null;
                var state = b != null ? b.state : BalloonState.Hidden;

                // Let a pop / fly-away finish even after the logic has reset the balloon.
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

                bool pressedArt = state == BalloonState.Held || state == BalloonState.Released;
                if (b != null) SetArt(s, b.key, pressedArt);

                Vector2 target = new((i - layoutIndex) * spacing, 0f);
                if (!s.placed) { s.pos = target; s.placed = true; }
                s.pos = Vector2.Lerp(s.pos, target, 1f - Mathf.Exp(-14f * Time.deltaTime));

                float scale = 1f, alpha = 1f, rot = 0f;
                Color tint = Color.white;
                Vector2 offset = Vector2.zero;

                switch (state)
                {
                    case BalloonState.Inflating:
                    {
                        float p = b.Progress(beat);
                        scale = Mathf.Lerp(0.35f, 1.25f, p) * (1f + beatPulse * 0.06f);
                        tint = Color.Lerp(Color.white, DangerTint, p * p);
                        rot = Mathf.Sin(Time.time * (8f + 22f * p)) * 10f * p;
                        break;
                    }
                    case BalloonState.Held:
                        scale = 0.9f + Mathf.Sin(Time.time * 6f + i) * 0.025f + beatPulse * 0.05f;
                        rot = Mathf.Sin(Time.time * 2f + i) * 2f;
                        break;
                    case BalloonState.Popped:
                    {
                        float t = s.animTime / 0.25f;
                        scale = Mathf.Lerp(1.2f, 1.9f, t);
                        alpha = 1f - t;
                        tint = Red;
                        if (t >= 1f) s.done = true;
                        break;
                    }
                    case BalloonState.Released:
                    {
                        float t = s.animTime / 0.8f;
                        scale = 0.9f;
                        offset = new Vector2(Mathf.Sin(t * 6f + i) * 20f, t * t * 700f);
                        alpha = 1f - t;
                        if (t >= 1f) s.done = true;
                        break;
                    }
                }

                s.root.anchoredPosition = s.pos + offset;
                s.root.localScale = Vector3.one * scale;
                s.root.localRotation = Quaternion.Euler(0, 0, rot);
                s.cap.color = tint;
                s.group.alpha = alpha;
            }

            UpdateHud(balloons, beat, beatPulse);
        }

        void SetArt(Slot s, Key key, bool pressed)
        {
            if (!spriteMap.TryGetValue(key, out var art)) return;
            var sprite = pressed && art.pressed != null ? art.pressed : art.normal;
            if (s.cap.sprite != sprite) s.cap.sprite = sprite;
        }

        void UpdateHud(IReadOnlyList<Balloon> balloons, double beat, float beatPulse)
        {
            var phase = game.CurrentPhase;

            headerText.text = phase == BalloonGame.Phase.Idle
                ? "GRAB THE STRINGS"
                : $"SEQUENCE {game.SequenceNumber}  ·  ATTEMPT {game.Attempt}/{game.MaxAttempts}";

            statsText.text = $"DONE {game.Completed}\nSKIPPED {game.Abandoned}";

            int until = Mathf.Max(0, Mathf.CeilToInt((float)(game.NextStartBeat - beat)));
            feedbackText.text = phase switch
            {
                BalloonGame.Phase.Idle =>
                    "Press each letter before it pops, and keep holding it.\nPress SPACE to start",
                BalloonGame.Phase.Waiting => until > 0 ? until.ToString() : "",
                BalloonGame.Phase.Success => "Bravo! Release all keys",
                BalloonGame.Phase.Failed => game.Attempt == 1
                    ? $"Pop! New sequence in {until}"
                    : $"Pop! Retry {game.Attempt}/{game.MaxAttempts} in {until}",
                _ => "",
            };

            feedbackFlash = Mathf.MoveTowards(feedbackFlash, 0f, Time.deltaTime * 2f);
            feedbackText.color = Color.Lerp(Cream, Red, feedbackFlash);
            float shake = feedbackFlash > 0.5f ? Mathf.Sin(Time.time * 60f) * 10f * feedbackFlash : 0f;
            feedbackText.rectTransform.anchoredPosition = new Vector2(shake, 55f);

            // Progress dots under the row.
            while (dots.Count < balloons.Count) dots.Add(NewDot());
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < balloons.Count && phase != BalloonGame.Phase.Idle;
                dots[i].gameObject.SetActive(on);
                if (!on) continue;
                float x = (i - (balloons.Count - 1) * 0.5f) * 36f;
                dots[i].rectTransform.anchoredPosition = new Vector2(x, 395f);
                var st = balloons[i].state;
                dots[i].color = st == BalloonState.Held || st == BalloonState.Released
                    ? Red
                    : new Color(Cream.r, Cream.g, Cream.b, 0.3f);
            }

            beatDot.color = new Color(Cream.r, Cream.g, Cream.b, 0.15f + beatPulse * 0.85f);
            beatDot.rectTransform.localScale = Vector3.one * (1f + beatPulse * 0.4f);
        }

        // ---------- Construction ----------

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = MakeCircle(64);
            var root = canvasRoot != null ? canvasRoot : (RectTransform)transform;

            headerText = Txt("Instruction", root, 44, new Vector2(0f, 455f));

            rowRoot = NewRect("BalloonRow", root);
            rowRoot.anchoredPosition = rowCenter;
            rowRoot.sizeDelta = Vector2.zero;

            feedbackText = Txt("Feedback", root, 44, new Vector2(0f, 95f));

            statsText = Txt("Stats", root, 28, new Vector2(40f, -40f));
            var srt = statsText.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
            srt.sizeDelta = new Vector2(400f, 100f);
            statsText.alignment = TextAnchor.UpperLeft;

            beatDot = NewImage("BeatDot", root, Cream);
            beatDot.sprite = circle;
            beatDot.rectTransform.anchoredPosition = new Vector2(0f, 360f);
            beatDot.rectTransform.sizeDelta = new Vector2(20f, 20f);
        }

        Slot NewSlot()
        {
            var s = new Slot();
            s.root = NewRect("Balloon", rowRoot);
            s.root.sizeDelta = new Vector2(capWidth, capWidth * ArtAspect);
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();
            s.group.blocksRaycasts = false;

            // The puppet string the balloon hangs from.
            s.rope = NewImage("String", s.root, new Color(Cream.r, Cream.g, Cream.b, 0.6f));
            s.rope.rectTransform.anchoredPosition = new Vector2(0f, -capWidth * ArtAspect * 0.5f - 20f);
            s.rope.rectTransform.sizeDelta = new Vector2(3f, 40f);

            s.cap = NewImage("Cap", s.root, Color.white);
            s.cap.preserveAspect = true;
            var crt = s.cap.rectTransform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = crt.offsetMax = Vector2.zero;

            s.root.gameObject.SetActive(false);
            return s;
        }

        Image NewDot()
        {
            var d = NewImage("Dot", rowRoot.parent, Cream);
            d.sprite = circle;
            d.rectTransform.sizeDelta = new Vector2(18f, 18f);
            return d;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image NewImage(string name, Transform parent, Color color)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, int size, Vector2 pos)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<Text>();
            t.rectTransform.sizeDelta = new Vector2(1600f, size * 1.4f);
            t.rectTransform.anchoredPosition = pos;
            t.font = font;
            t.fontSize = size;
            t.color = Cream;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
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
                byte a = (byte)(Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy)) * 255f);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}

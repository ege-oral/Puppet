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
    /// Air powers the notes: squeezed fully shut while still holding (or wide open while still
    /// released), no air moves, so the melody chokes and the bellows wheeze.
    /// Strain: choked or far off the ghost, the bellows strain; full strain bursts (<see cref="Burst"/>),
    /// which fails the phrase just like a popped letter.
    /// </summary>
    public class Bellows : MonoBehaviour
    {
        public BeatClock clock;
        public RectTransform canvasRoot;

        [Header("Feel")]
        [Tooltip("Beats to squeeze shut, and the same to open again.")]
        public float beatsPerStroke = 3f; // slower pumping: easier to do alongside the letters
        [Tooltip("How far off (0..1 of the stroke) still counts as partly right.")]
        public float tolerance = 0.45f;
        [Tooltip("Seconds stuck at an end (no air moving) before the notes start to choke. Covers a clean turn.")]
        public float chokeGrace = 0.5f;
        [Range(0f, 1f)] public float wheezeVolume = 0.22f;

        [Header("Losing (like a pop)")]
        [Tooltip("Off = the bellows can only thin the music, never fail the phrase.")]
        public bool canFail = true;
        [Tooltip("Beats of choking / being way off before the bellows burst.")]
        public float burstBeats = 5f;
        [Tooltip("Below this accuracy counts as way off (strains like choking).")]
        [Range(0f, 1f)] public float strainBelowAccuracy = 0.12f;
        [Tooltip("How much faster strain eases off than it builds, while playing well.")]
        public float recoverRate = 3f;
        [Tooltip("Beats after Begin before strain can build (time to find the rhythm).")]
        public float graceBeats = 6f;

        [Header("Widget (canvas px)")]
        public Vector2 widgetPos = new(-640f, 190f);

        public bool Running { get; private set; }
        /// <summary>0 = wide open, 1 = squeezed shut.</summary>
        public float Position { get; private set; }
        public float Target { get; private set; }
        /// <summary>Smoothed 0..1, for the music and the colour.</summary>
        public float Accuracy { get; private set; } = 1f;
        /// <summary>Smoothed 0..1: 1 = air is moving through the reeds, 0 = stuck at an end (choked).</summary>
        public float Airflow { get; private set; } = 1f;
        /// <summary>0..1: how close the bellows are to bursting.</summary>
        public float Strain { get; private set; }
        /// <summary>Set from outside each frame: strain may only build while a phrase is live.</summary>
        [System.NonSerialized] public bool strainArmed;
        /// <summary>Full strain: the phrase is lost. Strain resets itself.</summary>
        public event System.Action Burst;
        /// <summary>Average accuracy since the last <see cref="ResetPhrase"/>.</summary>
        public float PhraseAccuracy => phraseFrames > 0 ? phraseSum / phraseFrames : 1f;

        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);
        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Rust = new(0.86f, 0.4f, 0.18f);
        static readonly Color Good = new(0.98f, 0.82f, 0.35f);
        static readonly Color Bad = new(0.86f, 0.24f, 0.2f);
        static readonly Color KeyRed = new(0.85f, 0.3f, 0.2f);

        RectTransform root, bellowsBody, ghost, leftEnd, rightEnd;
        RectTransform ghostL, ghostM, ghostR; // the drawn gauge's outline: the accordion's own shape, cut in three like it
        float ghostPadPx;
        Image bodyImg, keyImg;
        readonly RectTransform[] pleats = new RectTransform[6];
        float phraseSum;
        int phraseFrames;
        float show, stuckFor, graceLeft;
        AudioSource wheeze;

        const float OpenWidth = 300f, ClosedWidth = 90f, Height = 150f, EndWidth = 56f;

        [Tooltip("Gap between the bellows and the cream target outline, on each side (canvas px).")]
        public float ghostPadding = 30f;

        [Header("Drawn accordion (Ege's Prop_Accordion)")]
        [Tooltip("Empty = the box-drawn gauge. The drawing is cut in three: left end, bellows, right end.")]
        public Sprite accordionArt;
        [Tooltip("Where the bellows start / end in the drawing (0..1 of its width).")]
        [Range(0f, 1f)] public float bellowsFrom = 0.38f, bellowsTo = 0.815f;
        [Tooltip("Height of the drawn gauge (canvas px).")]
        public float artHeight = 200f;
        [Tooltip("Bellows width open / squeezed shut, as a share of their drawn width.")]
        public float artOpen = 1.35f, artClosed = 0.45f;
        [Tooltip("Tint of the bellows when the timing is off / when they strain.")]
        public Color artBadTint = new(1f, 0.55f, 0.5f);

        // Sizes in use (box gauge or drawn gauge).
        float openW = OpenWidth, closedW = ClosedWidth, h = Height, endLW = EndWidth, endRW = EndWidth;
        bool drawn;

        void Awake()
        {
            Build();
            wheeze = gameObject.AddComponent<AudioSource>();
            wheeze.clip = WheezeLoop();
            wheeze.loop = true;
            wheeze.playOnAwake = false;
            wheeze.volume = 0f;
        }

        /// <param name="graceOverride">Beats before strain can build; negative = <see cref="graceBeats"/>.</param>
        public void Begin(float graceOverride = -1f)
        {
            Running = true;
            Position = 0f;
            Accuracy = 1f;
            Airflow = 1f;
            stuckFor = 0f;
            Strain = 0f;
            graceLeft = (graceOverride >= 0f ? graceOverride : graceBeats) * (clock != null ? clock.SecondsPerBeat : 0.8f);
            ResetPhrase();
        }

        public void End() => Running = false;

        public void ResetPhrase() { phraseSum = 0f; phraseFrames = 0; }

        /// <summary>Clear the strain (after a burst, or a fresh phrase).</summary>
        public void Relax() => Strain = 0f;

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

                // Air only moves while the bellows move: pinned at an end, nothing sounds.
                bool stuck = (held && Position >= 1f) || (!held && Position <= 0f);
                stuckFor = stuck ? stuckFor + dt : 0f;
                float air = stuckFor > chokeGrace ? 0f : 1f;
                Airflow = Mathf.Lerp(Airflow, air, 1f - Mathf.Exp(-(air > Airflow ? 20f : 10f) * dt));

                // Strain builds while choked or way off; good playing lets it ease off twice as fast.
                graceLeft -= dt;
                bool straining = Airflow < 0.35f || Accuracy < strainBelowAccuracy;
                if (canFail && strainArmed && graceLeft <= 0f)
                {
                    float fill = dt / Mathf.Max(0.1f, burstBeats * spb);
                    Strain = Mathf.Clamp01(Strain + (straining ? fill : -recoverRate * fill));
                    if (Strain >= 1f)
                    {
                        Strain = 0f;
                        Burst?.Invoke();
                    }
                }
                else Strain = Mathf.MoveTowards(Strain, 0f, dt);
            }
            else Airflow = Mathf.MoveTowards(Airflow, 1f, dt * 4f);

            // The wheeze: breathy noise while choked (only during a show).
            float wv = Running ? (1f - Airflow) * wheezeVolume : 0f;
            wheeze.volume = Mathf.MoveTowards(wheeze.volume, wv, dt * 2f);
            if (wheeze.volume > 0f && !wheeze.isPlaying) wheeze.Play();
            else if (wheeze.volume <= 0f && wheeze.isPlaying) wheeze.Stop();

            // Draw: the real bellows (filled) over the ghost outline (where it should be).
            float w = Mathf.Lerp(openW, closedW, Position);
            float gw = Mathf.Lerp(openW, closedW, Target);
            bellowsBody.sizeDelta = new Vector2(w, h);
            if (drawn)
            {
                // The accordion's silhouette, padded out, at its target width (the middle stretches like the bellows).
                ghostM.sizeDelta = new Vector2(gw, h + ghostPadPx * 2f);
                ghostL.anchoredPosition = new Vector2(-gw * 0.5f - ghostL.sizeDelta.x * 0.5f, 0f);
                ghostR.anchoredPosition = new Vector2(gw * 0.5f + ghostR.sizeDelta.x * 0.5f, 0f);
            }
            else ghost.sizeDelta = new Vector2(gw + ghostPadding * 2f, h + ghostPadding * 2f);
            leftEnd.anchoredPosition = new Vector2(-w * 0.5f - endLW * 0.5f, 0f);
            rightEnd.anchoredPosition = new Vector2(w * 0.5f + endRW * 0.5f, 0f);
            if (!drawn)
                for (int i = 0; i < pleats.Length; i++)
                    pleats[i].anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.5f, w * 0.5f, (i + 1f) / (pleats.Length + 1f)), 0f);
            bodyImg.color = drawn
                ? Color.Lerp(Color.Lerp(artBadTint, Color.white, Accuracy), artBadTint, Strain) // the drawing, reddened when off
                : Color.Lerp(Color.Lerp(Bad, Good, Accuracy), Bad, Strain);
            keyImg.color = held ? KeyRed : Cream;
            root.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, show);
            // Choked: the bellows strain and tremble.
            // Strain: it bulges and shakes harder until it bursts.
            float choke = Running ? Mathf.Max(1f - Airflow, Strain * 1.6f) : 0f;
            root.anchoredPosition = widgetPos + choke * 5f * new Vector2(Mathf.Sin(Time.time * 53f), Mathf.Sin(Time.time * 41f));
            bellowsBody.localScale = new Vector3(1f, 1f + 0.12f * Strain * Strain, 1f);
        }

        /// <summary>A seamless loop of breathy, band-limited noise with a slow wobble: air hissing through closed reeds.</summary>
        static AudioClip WheezeLoop()
        {
            const int rate = 44100;
            int n = rate; // 1 s
            var data = new float[n];
            var rng = new System.Random(11);
            float lo = 0f, lo2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2 - 1);
                lo = Mathf.Lerp(lo, white, 0.25f);   // cut the fizz
                lo2 = Mathf.Lerp(lo2, lo, 0.03f);    // cut the rumble (band = lo - lo2)
                float wobble = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 3f * i / n); // whole cycles: loops clean
                data[i] = (lo - lo2) * wobble * 1.6f;
            }
            // Crossfade the seam.
            int fade = rate / 20;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = data[i] * k + data[n - fade + i] * (1f - k);
            }
            var trimmed = new float[n - fade];
            System.Array.Copy(data, trimmed, trimmed.Length);
            var clip = AudioClip.Create("Wheeze", trimmed.Length, 1, rate, false);
            clip.SetData(trimmed, 0);
            return clip;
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

            if (accordionArt != null)
            {
                BuildDrawn();
                BuildSpaceKey();
                root.gameObject.SetActive(false);
                return;
            }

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

            BuildSpaceKey();
            root.gameObject.SetActive(false);
        }

        // The drawing cut in three: the ends keep their drawn size, the bellows in between stretch.
        void BuildDrawn()
        {
            drawn = true;
            var tex = accordionArt.texture;
            var full = accordionArt.textureRect;
            float scale = artHeight / full.height;
            float x0 = full.x + full.width * bellowsFrom, x1 = full.x + full.width * bellowsTo;
            Sprite Slice(float a, float b) => Sprite.Create(tex, new Rect(a, full.y, b - a, full.height), new Vector2(0.5f, 0.5f), 100f);

            h = artHeight;
            endLW = (x0 - full.x) * scale;
            endRW = (full.xMax - x1) * scale;
            float bellowsW = (x1 - x0) * scale;
            openW = bellowsW * artOpen;
            closedW = bellowsW * artClosed;

            var body = Rect("Bellows", root, Color.white, new Vector2(bellowsW, h));
            body.GetComponent<Image>().sprite = Slice(x0, x1);
            bellowsBody = body;
            bodyImg = body.GetComponent<Image>();
            leftEnd = Rect("EndL", root, Color.white, new Vector2(endLW, h));
            leftEnd.GetComponent<Image>().sprite = Slice(full.x, x0);
            rightEnd = Rect("EndR", root, Color.white, new Vector2(endRW, h));
            rightEnd.GetComponent<Image>().sprite = Slice(x1, full.xMax);
            BuildShapedGhost(full, scale, endLW, bellowsW, endRW);
        }

        void BuildSpaceKey()
        {
            // The space bar (a wide key cap) under it: red while held.
            var keyOutline = Rect("SpaceKey", root, Ink, new Vector2(330f, 70f));
            keyOutline.anchoredPosition = new Vector2(0f, -h * 0.5f - 80f);
            keyImg = Rect("Cap", keyOutline, Cream, new Vector2(318f, 58f)).GetComponent<Image>();
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
            label.rectTransform.SetParent(keyOutline, false);
            label.rectTransform.sizeDelta = new Vector2(318f, 58f);
            label.font = Resources.Load<Font>("Fonts/PirataOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 38;
            label.color = Ink;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = "space";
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

        // The cream target outline shaped like the accordion: its silhouette grown by ghostPadding,
        // drawn as a line, cut in three (left end / bellows / right end) so the middle can stretch.
        void BuildShapedGhost(Rect full, float scale, float lw, float bw, float rw)
        {
            ghost.gameObject.SetActive(false); // the rectangle is only for the box gauge
            const float line = 8f;
            float pad = ghostPadding + line;
            ghostPadPx = pad;
            int P = Mathf.CeilToInt(pad) + 2;
            int aw = Mathf.Max(1, Mathf.RoundToInt(lw + bw + rw)), ah = Mathf.Max(1, Mathf.RoundToInt(h));
            int W = aw + 2 * P, H = ah + 2 * P;

            // The drawing's alpha at canvas size (works for textures that aren't CPU-readable).
            var tex = accordionArt.texture;
            var rt = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt, new Vector2(full.width / tex.width, full.height / tex.height), new Vector2(full.x / tex.width, full.y / tex.height));
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(aw, ah, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, aw, ah), 0, 0);
            read.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var src = read.GetPixels32();
            Destroy(read);

            // Distance from the silhouette (two-pass chamfer).
            const float Big = 1e6f, D = 1.41421f;
            var dist = new float[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int sx = x - P, sy = y - P;
                bool solid = sx >= 0 && sy >= 0 && sx < aw && sy < ah && src[sy * aw + sx].a > 100;
                dist[y * W + x] = solid ? 0f : Big;
            }
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; float d = dist[i];
                if (x > 0) d = Mathf.Min(d, dist[i - 1] + 1f);
                if (y > 0) { d = Mathf.Min(d, dist[i - W] + 1f); if (x > 0) d = Mathf.Min(d, dist[i - W - 1] + D); if (x < W - 1) d = Mathf.Min(d, dist[i - W + 1] + D); }
                dist[i] = d;
            }
            for (int y = H - 1; y >= 0; y--)
            for (int x = W - 1; x >= 0; x--)
            {
                int i = y * W + x; float d = dist[i];
                if (x < W - 1) d = Mathf.Min(d, dist[i + 1] + 1f);
                if (y < H - 1) { d = Mathf.Min(d, dist[i + W] + 1f); if (x < W - 1) d = Mathf.Min(d, dist[i + W + 1] + D); if (x > 0) d = Mathf.Min(d, dist[i + W - 1] + D); }
                dist[i] = d;
            }

            // A line between (pad - line) and pad away from the accordion.
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
            {
                float d = dist[i];
                float a = Mathf.Clamp01(d - (pad - line) + 0.5f) * Mathf.Clamp01(pad - d + 0.5f);
                px[i] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            var outline = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            outline.SetPixels32(px);
            outline.Apply();

            // Cut where the drawing is cut.
            float cutL = P + lw, cutR = P + lw + bw;
            Sprite Piece(float a, float b) => Sprite.Create(outline, new Rect(a, 0, b - a, H), new Vector2(0.5f, 0.5f), 100f);
            ghostL = Rect("GhostL", root, Cream, new Vector2(cutL, H));
            ghostL.GetComponent<Image>().sprite = Piece(0, cutL);
            ghostM = Rect("GhostM", root, Cream, new Vector2(bw, H));
            ghostM.GetComponent<Image>().sprite = Piece(cutL, cutR);
            ghostR = Rect("GhostR", root, Cream, new Vector2(W - cutR, H));
            ghostR.GetComponent<Image>().sprite = Piece(cutR, W);
            ghostPadPx = P;
            // Behind everything.
            ghostR.SetAsFirstSibling(); ghostM.SetAsFirstSibling(); ghostL.SetAsFirstSibling();
        }

        static Sprite frame;

        // A rounded rectangle outline (9-sliced), for the ghost.
        static Sprite RoundedFrame()
        {
            if (frame != null) return frame;
            const int n = 64, r = 16, t = 8; // line thickness (px)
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

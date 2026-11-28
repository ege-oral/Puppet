using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Deniz's coworker drawings, brought to life at Play:
    ///  - each one has its own puppeteer hand overhead (Deniz's GiantHand + bar, like Edmund's),
    ///    and the strings are the painted rope itself, running from the drawing up to the bar's
    ///    rings (one colour and texture all the way, not a grey box glued on top);
    ///  - the head is cut out of the drawing and hangs on a neck pivot from the bar's bottom ring;
    ///  - from Day 2 on, heads (and the hands working them) slowly turn to watch Edmund.
    /// Works on an already-baked scene: <see cref="OfficeSet"/> adds it to each "Coworker N".
    /// </summary>
    public class CoworkerPuppet : MonoBehaviour
    {
        [Tooltip("Heads start watching Edmund on this day (Day 1 = Monday).")]
        public int watchFromDay = 2;
        [Tooltip("Most the head tilts toward Edmund (degrees).")]
        public float maxTilt = 12f;
        [Tooltip("Degrees of tilt per world unit Edmund is to the side.")]
        public float tiltPerUnit = 5f;
        [Tooltip("How slowly the head catches up (seconds). Slow is creepier.")]
        public float lag = 0.9f;
        [Tooltip("How far the head slides toward Edmund (world units).")]
        public float maxLean = 0.035f;

        [Header("Hand")]
        [Tooltip("How high the bar's rings hang above the top of the drawing (world units).")]
        public float handAbove = 1.35f;
        [Tooltip("Sorting order of the hand (the coworker drawing is -15).")]
        public int handOrder = -14;
        [Tooltip("The bar tilts this much of the head's tilt while watching.")]
        public float barFollow = 0.45f;
        [Tooltip("The hand drifts toward Edmund this many times the head's lean.")]
        public float handDrift = 3f;
        [Tooltip("Idle sway of the hand (world units).")]
        public float sway = 0.02f;
        [Tooltip("Without a drawn hand: how far the strings go up above the drawing (world units).")]
        public float stringLength = 6f;

        // Head cut-outs, in canvas pixels (top-down, 1024x1536): the head box, where its round
        // bottom (chin/jaw) starts and that ellipse, and the neck pivot.
        struct HeadCut { public float x0, x1, y0, y1, yMid, cx, rx, pivotX, pivotY; }
        static readonly Dictionary<string, HeadCut> Cuts = new()
        {
            // The old clerk (bald, round glasses).
            ["Coworker1"] = new HeadCut { x0 = 340, x1 = 710, y0 = 180, y1 = 535, yMid = 410, cx = 555, rx = 160, pivotX = 550, pivotY = 525 },
            // The tired young man (curly hair).
            ["Coworker"] = new HeadCut { x0 = 295, x1 = 730, y0 = 130, y1 = 505, yMid = 380, cx = 512, rx = 200, pivotX = 512, pivotY = 500 },
            // The typist (hair bun).
            ["Coworker2"] = new HeadCut { x0 = 335, x1 = 690, y0 = 175, y1 = 515, yMid = 400, cx = 510, rx = 165, pivotX = 510, pivotY = 495 },
            // The boy with round glasses (messy hair).
            ["Coworker3"] = new HeadCut { x0 = 315, x1 = 710, y0 = 110, y1 = 470, yMid = 330, cx = 517, rx = 150, pivotX = 517, pivotY = 460 },
        };

        // Ring screws on Deniz's drawn bar (x from left, y from top, 0..1), as in PuppeteerHand.
        static readonly Vector2 RingL = new(0.109f, 0.773f), RingR = new(0.886f, 0.775f), RingB = new(0.494f, 0.95f);
        const float SleeveX0 = 0.449f, SleeveX1 = 0.827f;

        /// <summary>One string: painted rope tiled from its foot (on the drawing or the head) up to its grip.</summary>
        class Rope
        {
            public SpriteRenderer sr;
            public bool onHead;     // foot is head-local (moves with the head), else puppet-local
            public Vector2 foot;
            public Vector3 grip;    // hand-local ring point (or puppet-local fixed top without a hand)
        }

        SpriteRenderer body;
        Transform head, hand;
        readonly List<Rope> ropes = new();
        Vector3 headRest, handRest;
        float tilt, tiltVel, lean, leanVel, twitchAt, twitch, phase;
        StageDirector director;
        readonly List<Object> made = new();

        struct Run { public int x0, x1; public int Mid => (x0 + x1) / 2; }

        void Start()
        {
            body = transform.Find("Puppet")?.GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null) { enabled = false; return; }
            director = FindFirstObjectByType<StageDirector>();
            phase = Random.Range(0f, 10f);
            Rig();
            twitchAt = Time.time + Random.Range(4f, 9f);
        }

        void OnDestroy()
        {
            foreach (var o in made) if (o != null) Destroy(o);
        }

        void Rig()
        {
            var sp = body.sprite;
            var tex = sp.texture;
            var px = Read(tex);
            if (px == null) { enabled = false; return; }
            int W = tex.width, H = tex.height;
            float ppu = sp.pixelsPerUnit;
            Vector2 piv = sp.pivot; // pixels, bottom-up
            Vector2 Local(float x, float yTop) => new((x - piv.x) / ppu, (H - yTop - piv.y) / ppu);
            Color32 At(int x, int yTop) => px[(H - 1 - yTop) * W + x];

            // The painted strings: opaque runs along the canvas's top edge.
            var runs = new List<Run>();
            for (int x = 0, start = -1; x <= W; x++)
            {
                bool on = x < W && At(x, 2).a > 100;
                if (on && start < 0) start = x;
                if (!on && start >= 0) { runs.Add(new Run { x0 = Mathf.Max(0, start - 2), x1 = Mathf.Min(W - 1, x + 1) }); start = -1; }
            }
            if (runs.Count == 0) return;

            // Old box strings (lit grey) go; painted rope replaces them.
            foreach (Transform c in transform) if (c.name == "String") Destroy(c.gameObject);

            bool hasCut = Cuts.TryGetValue(sp.name, out var cut);
            int headRun = -1;
            if (hasCut)
            {
                float best = 70f;
                for (int i = 0; i < runs.Count; i++)
                {
                    float d = Mathf.Abs(runs[i].Mid - cut.pivotX);
                    if (d < best) { best = d; headRun = i; }
                }
            }

            // ---- The hand: Deniz's GiantHand + bar (the same art as Edmund's), rings over the strings ----
            var art = FindFirstObjectByType<Puppet.Prototype.PuppeteerHand>();
            Sprite handArt = art != null ? art.handArt : null, sleeveArt = art != null ? art.sleeveArt : null;
            float first = runs[0].Mid + 0.5f, last = runs[runs.Count - 1].Mid + 0.5f;
            Vector3 P(Vector2 uv, float nw, float nh) => new((uv.x - 0.5f) * nw, (0.5f - uv.y) * nh, 0f);
            if (handArt != null && runs.Count >= 2)
            {
                float nw = handArt.rect.width / handArt.pixelsPerUnit, nh = handArt.rect.height / handArt.pixelsPerUnit;
                Vector3 wl = body.transform.TransformPoint(Local(first, 0f)), wr = body.transform.TransformPoint(Local(last, 0f));
                float worldW = Mathf.Abs(wr.x - wl.x) / (RingR.x - RingL.x);
                float k = worldW / nw;
                hand = new GameObject("Hand").transform;
                hand.SetParent(transform, false);
                // Rings' midpoint over the strings' midpoint, handAbove over the drawing's top.
                Vector3 ringMid = (P(RingL, nw, nh) + P(RingR, nw, nh)) * 0.5f * k;
                Vector3 target = transform.InverseTransformPoint((wl + wr) * 0.5f) + new Vector3(0f, handAbove, 0f);
                handRest = target - ringMid + new Vector3(0f, 0f, -0.06f);
                hand.localPosition = handRest;
                var hsr = InkArt.Add("HandArt", hand, handArt, Vector3.zero, handOrder);
                hsr.transform.localScale = Vector3.one * k;
                hsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (sleeveArt != null)
                {
                    var sl = InkArt.Add("Sleeve", hsr.transform, sleeveArt, Vector3.zero, handOrder);
                    sl.drawMode = SpriteDrawMode.Tiled;
                    sl.tileMode = SpriteTileMode.Continuous;
                    float natW = sleeveArt.rect.width / sleeveArt.pixelsPerUnit;
                    float sw = (SleeveX1 - SleeveX0) * nw, s = sw / natW, len = nh * 4f;
                    sl.transform.localScale = Vector3.one * s;
                    sl.size = new Vector2(natW, len / s);
                    sl.transform.localPosition = new Vector3(((SleeveX0 + SleeveX1) * 0.5f - 0.5f) * nw, nh * 0.5f - 0.02f + len * 0.5f, 0f);
                }
                // Grips in hand-local units (the art child is scaled by k).
                for (int i = 0; i < runs.Count; i++)
                {
                    float t = (runs[i].Mid + 0.5f - first) / Mathf.Max(1f, last - first);
                    var g = i == headRun ? P(RingB, nw, nh) : Vector3.Lerp(P(RingL, nw, nh), P(RingR, nw, nh), t);
                    ropes.Add(new Rope { grip = g * k });
                }
            }
            else
            {
                float extra = stringLength / Mathf.Max(0.0001f, body.transform.lossyScale.y);
                for (int i = 0; i < runs.Count; i++)
                    ropes.Add(new Rope { grip = Local(runs[i].Mid + 0.5f, 0f) + new Vector2(0f, extra) });
            }

            // ---- The ropes (painted strips, tiled) ----
            for (int i = 0; i < runs.Count; i++)
            {
                var rope = ropes[i];
                var strip = Strip(px, W, H, runs[i], ppu);
                rope.sr = InkArt.Add(i == headRun ? "HeadString" : "String", body.transform, strip, Vector3.zero, body.sortingOrder);
                rope.sr.drawMode = SpriteDrawMode.Tiled;
                rope.foot = Local(runs[i].Mid + 0.5f, 0f);
            }

            if (hasCut) CutHead(px, W, H, ppu, piv, cut, runs, headRun, Local, At);
            PlaceRopes();
        }

        delegate Vector2 LocalFn(float x, float yTop);
        delegate Color32 AtFn(int x, int yTop);

        /// <summary>Cut the head out of the drawing (strings that only pass behind it stay on the body).</summary>
        void CutHead(Color32[] px, int W, int H, float ppu, Vector2 piv, HeadCut cut, List<Run> runs, int headRun, LocalFn Local, AtFn At)
        {
            int x0 = Mathf.Clamp((int)cut.x0, 0, W - 1), x1 = Mathf.Clamp((int)cut.x1, 0, W - 1);
            int y0 = Mathf.Clamp((int)cut.y0, 0, H - 1), y1 = Mathf.Clamp((int)cut.y1, 0, H - 1);
            int hw = x1 - x0 + 1, hh = y1 - y0 + 1;
            var bodyPx = (Color32[])px.Clone();
            var headPx = new Color32[hw * hh];
            float ry = Mathf.Max(1f, cut.y1 - cut.yMid);
            var clear = new Color32(0, 0, 0, 0);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (y > cut.yMid)
                {
                    float ex = (x - cut.cx) / cut.rx, ey = (y - cut.yMid) / ry;
                    if (ex * ex + ey * ey > 1f) continue;
                }
                var c = At(x, y);
                if (c.a == 0) continue;
                int ri = runs.FindIndex(r => x >= r.x0 - 2 && x <= r.x1 + 2);
                if (ri >= 0 && ri != headRun)
                {
                    // Rope with empty air on both sides is a string passing by: it stays put.
                    var r = runs[ri];
                    bool leftAir = r.x0 - 6 < 0 || At(r.x0 - 6, y).a < 40;
                    bool rightAir = r.x1 + 6 >= W || At(r.x1 + 6, y).a < 40;
                    if (leftAir && rightAir) continue;
                }
                headPx[(y1 - y) * hw + (x - x0)] = c;
                bodyPx[(H - 1 - y) * W + x] = clear;
            }
            // The head string's painted length above the head is replaced by the moving rope.
            if (headRun >= 0)
            {
                var r = runs[headRun];
                for (int y = 0; y < y0; y++)
                for (int x = r.x0 - 2; x <= r.x1 + 2; x++)
                    if (x >= 0 && x < W) bodyPx[(H - 1 - y) * W + x] = clear;
            }

            var bodyTex = Tex(W, H, bodyPx, "Body");
            body.sprite = Keep(Sprite.Create(bodyTex, new Rect(0, 0, W, H), new Vector2(piv.x / W, piv.y / H), ppu, 0, SpriteMeshType.FullRect));
            var headTex = Tex(hw, hh, headPx, "Head");
            var headPivot = new Vector2((cut.pivotX - x0) / hw, (y1 - cut.pivotY) / hh);
            var headSprite = Keep(Sprite.Create(headTex, new Rect(0, 0, hw, hh), headPivot, ppu, 0, SpriteMeshType.FullRect));
            headRest = (Vector3)Local(cut.pivotX, cut.pivotY) + new Vector3(0f, 0f, -0.005f);
            head = InkArt.Add("Head", body.transform, headSprite, headRest, body.sortingOrder).transform;

            if (headRun >= 0)
            {
                // The head string enters the head a little below the cut's top edge (inside the ring/hair).
                var rope = ropes[headRun];
                rope.onHead = true;
                rope.foot = Local(runs[headRun].Mid + 0.5f, y0 + 4) - Local(cut.pivotX, cut.pivotY);
            }
        }

        void Update()
        {
            if (body == null) return;
            if (director == null) director = FindFirstObjectByType<StageDirector>();

            float wantTilt = 0f, wantLean = 0f;
            bool watching = director != null && director.Day >= watchFromDay && director.walker != null;
            if (watching)
            {
                float hx = head != null ? head.position.x : transform.position.x;
                float dx = director.walker.transform.position.x - hx;
                if (Mathf.Abs(dx) < 16f)
                {
                    // Lean the top of the head toward him (positive z = counter-clockwise = left).
                    wantTilt = Mathf.Clamp(-dx * tiltPerUnit, -maxTilt, maxTilt);
                    wantLean = Mathf.Clamp(dx * 0.02f, -maxLean, maxLean);
                    // Now and then a little jerk, like the string was tugged.
                    if (Time.time >= twitchAt)
                    {
                        twitch = Random.Range(-1f, 1f) * 5f;
                        twitchAt = Time.time + Random.Range(3f, 8f);
                    }
                }
            }
            twitch = Mathf.MoveTowards(twitch, 0f, Time.deltaTime * 12f);

            tilt = Mathf.SmoothDamp(tilt, wantTilt, ref tiltVel, lag);
            lean = Mathf.SmoothDamp(lean, wantLean, ref leanVel, lag);
            if (head != null)
            {
                float s = Mathf.Max(0.0001f, body.transform.lossyScale.x);
                head.localPosition = headRest + new Vector3(lean / s, 0f, 0f);
                head.localRotation = Quaternion.Euler(0f, 0f, tilt + twitch);
            }
            if (hand != null)
            {
                // The hand that works them: a slow idle sway, and it tips the bar toward Edmund too.
                float t = Time.time + phase;
                hand.localPosition = handRest + new Vector3(Mathf.Sin(t * 0.43f) * sway + lean * handDrift, Mathf.Sin(t * 0.71f) * sway * 0.6f, 0f);
                hand.localRotation = Quaternion.Euler(0f, 0f, (tilt + twitch) * barFollow + Mathf.Sin(t * 0.37f) * 1.2f);
            }
            PlaceRopes();
        }

        /// <summary>Each rope runs from its foot (drawing or head) up to its grip (the bar's ring).</summary>
        void PlaceRopes()
        {
            var bt = body.transform;
            foreach (var r in ropes)
            {
                if (r.sr == null) continue;
                Vector2 foot = r.onHead && head != null
                    ? (Vector2)head.localPosition + (Vector2)(head.localRotation * r.foot)
                    : r.foot;
                Vector2 top = hand != null ? (Vector2)bt.InverseTransformPoint(hand.TransformPoint(r.grip)) : (Vector2)r.grip;
                Vector2 up = top - foot;
                r.sr.transform.localPosition = new Vector3(foot.x, foot.y, 0.01f);
                r.sr.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up);
                r.sr.size = new Vector2(r.sr.sprite.rect.width / r.sr.sprite.pixelsPerUnit, up.magnitude);
            }
        }

        // ---------- helpers ----------

        /// <summary>A vertical strip of painted rope (the top of one string column), for tiling upward.</summary>
        Sprite Strip(Color32[] px, int W, int H, Run r, float ppu)
        {
            // Rows 6..(6+half) from the top, then the same rows mirrored: the tile's two ends match,
            // so it repeats with no seam (and skips the canvas's cut edge).
            int sw = r.x1 - r.x0 + 1, half = Mathf.Min(256, H - 8), sh = half * 2;
            var s = new Color32[sw * sh];
            for (int y = 0; y < half; y++)
            for (int x = 0; x < sw; x++)
            {
                var c = px[(H - 1 - (6 + y)) * W + r.x0 + x]; // tile bottom = just above the canvas edge
                s[y * sw + x] = c;
                s[(sh - 1 - y) * sw + x] = c;
            }
            var t = Tex(sw, sh, s, "Rope");
            return Keep(Sprite.Create(t, new Rect(0, 0, sw, sh), new Vector2(0.5f, 0f) /* grows upward when tiled */, ppu, 0, SpriteMeshType.FullRect));
        }

        Texture2D Tex(int w, int h, Color32[] px, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = gameObject.name + " " + name, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(false, true);
            return Keep(t);
        }

        T Keep<T>(T o) where T : Object { made.Add(o); return o; }

        /// <summary>The drawing's pixels, even when the import isn't readable (copied through the GPU).</summary>
        static Color32[] Read(Texture2D src)
        {
            if (src.isReadable)
            {
                try { return src.GetPixels32(); } catch { /* compressed: fall through */ }
            }
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            Destroy(t);
            return px;
        }
    }
}

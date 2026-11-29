using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// The puppeteer's hand (the player): grips Edmund's control bar from above, forearm running
    /// up out of the frame. Its big soft shadow falls on the back wall behind him, like shadow
    /// puppetry ("the hand's shadow is always upon us").
    /// Placeholder art generated at runtime in Ege's ink style; swap the two sprites for drawn ones.
    /// </summary>
    [DefaultExecutionOrder(200)] // after PuppetRig has placed the bar
    public class PuppeteerHand : MonoBehaviour
    {
        public PuppetRig rig;

        [Header("Drawn hand (Deniz's GiantHand: a hand gripping a cross bar with rings)")]
        [Tooltip("Empty = the procedural placeholder hand.")]
        public Sprite handArt;
        [Tooltip("The same hand clenched into a fist on the bar (GiandHandGrip): shown while it squeezes and lifts Edmund.")]
        public Sprite gripArt;
        [Tooltip("Squeeze (0..1) above which the clenched drawing shows.")]
        [Range(0f, 1f)] public float gripFrom = 0.3f;
        // The fist drawing's rings sit ~1.7% higher and its sleeve ~3.2% further left than the open hand's:
        // shift it down so the strings stay on its rings, and slide the tiled sleeve to meet its cuff.
        const float GripDropY = 0.017f, GripSleeveShiftX = -0.032f;
        SpriteRenderer grip, sleeve;
        float sleeveBaseX, drawnW;
        [Tooltip("Seamless sleeve strip, tiled up from the cuff out of frame.")]
        public Sprite sleeveArt;
        // Ring screws on the drawn bar (x from left, y from top, 0..1), as in Deniz's EdmundPuppet.
        static readonly Vector2 RingL = new(0.109f, 0.773f), RingR = new(0.886f, 0.775f), RingB = new(0.494f, 0.95f);
        const float BarUnderV = 0.71f; // the drawn bar's underside (sprite v, from the top), between the rings
        float drawnH;
        // The sleeve's span at the top edge of the drawing.
        const float SleeveX0 = 0.449f, SleeveX1 = 0.827f;
        Vector3 gripOffset; // drawn bar point -> hand transform (local, drawing units)

        [Header("Look")]
        public Color skin = new(0.93f, 0.76f, 0.62f);
        [Tooltip("World width of the hand sprite (the bar is ~1.9 wide on a 0.55-scale Edmund).")]
        public float width = 1.5f;
        public int sortingOrder = 17; // over the bar (15), so the fingers wrap it

        [Header("Shadow on the back wall")]
        public bool castShadow = true;
        [Tooltip("World z of the back wall (the shadow sits just in front of it).")]
        public float wallZ = 2.42f;
        [Tooltip("Shadow offset from the hand (light from the upper left front) and its size. Low enough that it " +
                 "lands on the wall behind Edmund, not in the dark above the set.")]
        public Vector2 shadowOffset = new(1.3f, -2.5f);
        public float shadowScale = 2.2f;
        [Range(0f, 1f)] public float shadowAlpha = 0.5f;
        [Tooltip("Edmund's own small shadow: its offset from him on the wall.")]
        public Vector2 edmundShadowOffset = new(0.4f, -0.25f);

        [Header("Motion")]
        [Tooltip("Seconds the hand lags behind the bar (a hand, not a rigid mount).")]
        public float follow = 0.05f;
        [Tooltip("Walking: how far ahead of Edmund the hand leads, at full walking speed (world units).")]
        public float walkLead = 0.45f;
        [Tooltip("Walking: how far the wrist tips forward at full speed (degrees).")]
        public float walkTilt = 9f;
        [Tooltip("Seconds for the lead to build up and settle (higher = lazier, more swing).")]
        public float leadTime = 0.25f;
        [Tooltip("Edmund's top walking speed (world units/s), to measure how fast he's going.")]
        public float walkSpeed = 2.8f;
        float lead, leadVel;
        public float shadowFollow = 0.12f;

        [Header("Fingers (idle life, so the hand never looks frozen)")]
        public bool fingerMotion = true;
        [Tooltip("How far a tapping finger presses along its length (sprite uv, ~0.02 = a visible tap).")]
        public float fingerPress = 0.035f;
        [Tooltip("Slow sideways drift of each finger (sprite uv).")]
        public float fingerSway = 0.009f;
        [Tooltip("Seconds between little finger drums (min, max); anger shortens it.")]
        public Vector2 drumInterval = new(0.7f, 1.8f);

        [Header("Escalation (the hand gets angrier each day)")]
        [Tooltip("0 = calm (Day 1) .. 1 = furious (Day 3): redder, a bigger darker shadow, a tremble.")]
        [Range(0f, 1f)] public float anger;
        public Color angrySkin = new(1f, 0.62f, 0.55f);

        Transform bar;
        SpriteRenderer hand, shadow;
        float jerk, baseShadowScale;
        Vector3 vel, shadowVel;
        float lastX;

        // Finger segments (knuckle.xy, tip.xy) in sprite uv, v up. Drawn hand: traced off GiantHand.png
        // (tips = the nails resting on the bar). Placeholder: its four vertical fingers.
        static readonly Vector4[] DrawnFingers =
        {
            new(0.36f, 0.665f, 0.21f, 0.40f),
            new(0.43f, 0.64f, 0.345f, 0.35f),
            new(0.535f, 0.68f, 0.51f, 0.405f),
            new(0.65f, 0.672f, 0.725f, 0.417f),
        };
        static readonly Vector4[] PlaceholderFingers =
        {
            new(0.31f, 0.29f, 0.31f, 0.135f),
            new(0.44f, 0.29f, 0.44f, 0.10f),
            new(0.57f, 0.29f, 0.57f, 0.105f),
            new(0.69f, 0.29f, 0.69f, 0.14f),
        };
        static readonly int PressId = Shader.PropertyToID("_Press"), SwayId = Shader.PropertyToID("_Sway");
        Material fingerMat;
        readonly float[] tapAt = { -9f, -9f, -9f, -9f };
        float nextDrum;

        void Start()
        {
            if (rig == null) rig = GetComponentInParent<PuppetRig>();
            bar = rig != null ? rig.transform.Find("ControlBar") : null;

            var sprites = handArt != null ? (handArt, handArt) : BuildSprites(width, skin);
            hand = new GameObject("Hand").AddComponent<SpriteRenderer>();
            hand.transform.SetParent(transform, false);
            hand.sprite = sprites.Item1;
            hand.sortingOrder = sortingOrder;
            if (handArt != null) UseDrawnHand();

            if (castShadow)
            {
                shadow = new GameObject("Hand Shadow").AddComponent<SpriteRenderer>();
                shadow.transform.SetParent(transform, false);
                shadow.sprite = sprites.Item2;
                shadow.color = new Color(0f, 0f, 0f, shadowAlpha);
                shadow.sortingOrder = -10;
                shadow.transform.localScale = hand.transform.localScale * shadowScale;
            }
            baseShadowScale = shadowScale;
            // Edmund casts a small shadow on the same wall, from the same light.
            if (castShadow && rig != null && rig.GetComponent<PuppetShadow>() == null)
                rig.gameObject.AddComponent<PuppetShadow>().Init(rig.transform, wallZ, edmundShadowOffset, this);
            baseHandScale = hand.transform.localScale;
            SetupFingers();
            Snap();
        }

        void SetupFingers()
        {
            if (!fingerMotion) return;
            var sh = Resources.Load<Shader>("Shaders/PuppeteerHandFingers");
            if (sh == null || !sh.isSupported) return;
            fingerMat = new Material(sh) { name = "Hand Fingers (runtime)" };
            var s = hand.sprite;
            var tr = s.textureRect; float tw = s.texture.width, th = s.texture.height;
            fingerMat.SetVector("_UVRect", new Vector4(tr.x / tw, tr.y / th, tr.width / tw, tr.height / th));
            fingerMat.SetVectorArray("_Fingers", handArt != null ? DrawnFingers : PlaceholderFingers);
            hand.sharedMaterial = fingerMat;
            if (shadow != null) shadow.sharedMaterial = fingerMat; // the shadow's fingers move with the hand's
            nextDrum = Time.time + Random.Range(0.5f, 1.5f);
        }

        // A tap: quick press down, slower ease back.
        static float Tap(float x) => x < 0f ? 0f : x < 0.07f ? x / 0.07f : Mathf.Exp(-(x - 0.07f) * 11f);

        void UpdateFingers()
        {
            if (fingerMat == null) return;
            float now = Time.time;
            if (now >= nextDrum)
            {
                // A drum roll across the fingers (either way), or one finger tapping twice.
                int pattern = Random.Range(0, 3);
                float stagger = Mathf.Lerp(0.1f, 0.06f, anger);
                if (pattern == 2) { int k = Random.Range(0, 4); tapAt[k] = now; }
                else for (int k = 0; k < 4; k++) tapAt[k] = now + (pattern == 0 ? 3 - k : k) * stagger;
                nextDrum = now + Random.Range(drumInterval.x, drumInterval.y) * Mathf.Lerp(1f, 0.4f, anger);
                if (pattern == 2) nextDrum = Mathf.Min(nextDrum, now + 0.28f); // the second tap comes quickly
            }
            float amp = 1f + 0.5f * anger, clench = Mathf.Max(Mathf.Max(jerk, 0f), squeeze);
            Vector4 press = default, sway = default;
            for (int k = 0; k < 4; k++)
            {
                // A faint constant shifting of the grip + the taps + a clench when the hand yanks or squeezes.
                float breathe = Mathf.PerlinNoise(now * 0.7f, k * 3.7f) * 0.3f;
                press[k] = fingerPress * amp * Mathf.Clamp(breathe + Tap(now - tapAt[k]) + clench, -0.2f, 1.3f);
                sway[k] = fingerSway * amp * (Mathf.PerlinNoise(k * 5.3f, now * 0.5f) - 0.5f) * 2f;
            }
            fingerMat.SetVector(PressId, press);
            fingerMat.SetVector(SwayId, sway);
        }

        void OnDestroy()
        {
            if (fingerMat != null) Destroy(fingerMat);
        }

        // Clenched on the bar while it squeezes: swap to the fist drawing (same tint, same rings).
        void UpdateGrip()
        {
            if (grip == null) return;
            bool clenched = squeeze > gripFrom;
            grip.enabled = clenched;
            grip.color = hand.color;
            // The open-hand renderer stays the parent (the strings hang on it): only its picture hides.
            hand.enabled = !clenched;
            if (sleeve != null)
            {
                var p = sleeve.transform.localPosition;
                p.x = sleeveBaseX + (clenched ? GripSleeveShiftX * drawnW : 0f);
                sleeve.transform.localPosition = p;
            }
        }

        // Deniz's hand + bar: sized so its end rings sit where Edmund's arm strings hang, the strings
        // re-hung on its drawn rings, our plain bar hidden, the sleeve tiled up out of frame.
        void UseDrawnHand()
        {
            var a = rig.Anchor(0).position; var b = rig.Anchor(1).position; // left arm, right arm
            float nativeW = handArt.rect.width / handArt.pixelsPerUnit, nativeH = handArt.rect.height / handArt.pixelsPerUnit;
            float worldW = Vector3.Distance(a, b) / (RingR.x - RingL.x);
            hand.transform.localScale = Vector3.one * (worldW / nativeW);
            Vector3 P(Vector2 uv) => new((uv.x - 0.5f) * nativeW, (0.5f - uv.y) * nativeH, 0f);
            // Hang the strings on the drawn rings (legs between the end rings, head on the bottom ring).
            void Hang(int i, Vector3 local)
            {
                var t = rig.Anchor(i);
                t.SetParent(hand.transform, false);
                t.localPosition = local;
            }
            Vector3 l = P(RingL), r = P(RingR);
            Hang(0, l);                                // left arm
            Hang(1, r);                                // right arm
            Hang(2, Vector3.Lerp(l, r, 0.3f));         // left leg
            Hang(3, Vector3.Lerp(l, r, 0.7f));         // right leg
            Hang(4, P(RingB));                         // head
            gripOffset = (l + r) * 0.5f;
            rig.HideBarArt();
            drawnW = nativeW;
            drawnH = nativeH;
            if (gripArt != null)
            {
                grip = new GameObject("Grip").AddComponent<SpriteRenderer>();
                grip.transform.SetParent(hand.transform, false);
                grip.sprite = gripArt;
                grip.sortingOrder = sortingOrder;
                float gw = gripArt.rect.width / gripArt.pixelsPerUnit, gh = gripArt.rect.height / gripArt.pixelsPerUnit;
                grip.transform.localScale = new Vector3(nativeW / gw, nativeH / gh, 1f); // same canvas as the open hand
                grip.transform.localPosition = new Vector3(0f, -GripDropY * nativeH, 0f);
                grip.enabled = false;
            }

            if (sleeveArt != null)
            {
                var sl = new GameObject("Sleeve").AddComponent<SpriteRenderer>();
                sleeve = sl;
                sl.transform.SetParent(hand.transform, false);
                sl.sprite = sleeveArt;
                sl.drawMode = SpriteDrawMode.Tiled;
                sl.tileMode = SpriteTileMode.Continuous;
                sl.sortingOrder = sortingOrder;
                float natW = sleeveArt.rect.width / sleeveArt.pixelsPerUnit;
                float width = (SleeveX1 - SleeveX0) * nativeW, s = width / natW, len = nativeH * 4f;
                sl.transform.localScale = Vector3.one * s;
                sl.size = new Vector2(natW, len / s);
                sl.transform.localPosition = new Vector3(((SleeveX0 + SleeveX1) * 0.5f - 0.5f) * nativeW, nativeH * 0.5f - 0.02f + len * 0.5f, 0f);
                sleeveBaseX = sl.transform.localPosition.x;
            }
        }

        /// <summary>0..1: the hand clenches its grip on the bar (squashes, reddens, trembles harder).</summary>
        [System.NonSerialized] public float squeeze;
        Vector3 baseHandScale;

        /// <summary>Extra world offset of the hand from the bar (the hand visibly hauls on the strings, ahead of Edmund).</summary>
        [System.NonSerialized] public Vector3 pullOffset;

        /// <summary>Where the hand is drawn right now (for effects).</summary>
        public Vector3 GripPosition => hand != null ? hand.transform.position : transform.position;

        /// <summary>A sharp upward tug (the hand yanks the strings).</summary>
        public void Jerk() => jerk = 1f;

        /// <summary>A jab downward (the finger pokes).</summary>
        public void Poke() => jerk = -1f;

        /// <summary>The hand itself (for the big hand of the finale).</summary>
        public Sprite HandSprite => hand != null ? hand.sprite : null;

        /// <summary>Where a point on the hand (e.g. a string ring) falls on the hand's wall shadow.</summary>
        public bool TryShadowOf(Vector3 worldOnHand, out Vector3 onWall)
        {
            onWall = default;
            if (shadow == null || hand == null) return false;
            onWall = shadow.transform.TransformPoint(hand.transform.InverseTransformPoint(worldOnHand));
            return true;
        }

        /// <summary>
        /// The point on the underside of the drawn bar straight above <paramref name="worldOnHand"/>
        /// (the leg strings hang from the bar itself, between the end rings).
        /// </summary>
        public Vector3 OnBarUnderside(Vector3 worldOnHand)
        {
            if (handArt == null || hand == null || drawnH <= 0f) return worldOnHand;
            var l = hand.transform.InverseTransformPoint(worldOnHand);
            l.y = (0.5f - BarUnderV) * drawnH;
            return hand.transform.TransformPoint(l);
        }

        /// <summary>
        /// Give another renderer showing the drawn hand (e.g. the finale's big hand) the same sleeve,
        /// tiled up out of frame from its cuff, so it never ends at a floating cuff.
        /// </summary>
        public SpriteRenderer AddSleeveTo(SpriteRenderer target, int sortingOrder)
        {
            if (sleeveArt == null || handArt == null || target == null) return null;
            float nativeW = handArt.rect.width / handArt.pixelsPerUnit, nativeH = handArt.rect.height / handArt.pixelsPerUnit;
            var sl = new GameObject("Sleeve").AddComponent<SpriteRenderer>();
            sl.transform.SetParent(target.transform, false);
            sl.sprite = sleeveArt;
            sl.drawMode = SpriteDrawMode.Tiled;
            sl.tileMode = SpriteTileMode.Continuous;
            sl.sortingOrder = sortingOrder;
            float natW = sleeveArt.rect.width / sleeveArt.pixelsPerUnit;
            float width = (SleeveX1 - SleeveX0) * nativeW, s = width / natW, len = nativeH * 14f; // well past the top of the screen
            sl.transform.localScale = Vector3.one * s;
            sl.size = new Vector2(natW, len / s);
            sl.transform.localPosition = new Vector3(((SleeveX0 + SleeveX1) * 0.5f - 0.5f) * nativeW, nativeH * 0.5f - 0.02f + len * 0.5f, 0f);
            return sl;
        }

        /// <summary>How dark the hand's shadow is right now (0..1).</summary>
        public float ShadowAlpha => shadow != null ? shadow.color.a : 0f;

        /// <summary>The hand's silhouette (for the shadow that sweeps over the screen).</summary>
        public Sprite ShadowSprite => shadow != null ? shadow.sprite : hand != null ? hand.sprite : null;

        void Snap()
        {
            if (bar == null) return;
            hand.transform.position = GripPoint();
            if (shadow != null) shadow.transform.position = ShadowPoint(hand.transform.position);
            lastX = bar.position.x;
        }

        // Drawn hand: put the middle of its rings on the bar (the rings carry the strings).
        Vector3 GripPoint() => bar.position + new Vector3(0f, 0f, -0.05f)
            - (handArt != null ? hand.transform.rotation * Vector3.Scale(gripOffset, hand.transform.localScale) : Vector3.zero);

        Vector3 ShadowPoint(Vector3 handPos) => new(handPos.x + shadowOffset.x, handPos.y + shadowOffset.y, wallZ);

        void LateUpdate()
        {
            if (bar == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);

            var t = hand.transform;
            jerk = Mathf.MoveTowards(jerk, 0f, dt * 3f);
            float kick = jerk >= 0f ? jerk * jerk * 0.5f : -jerk * jerk * 0.9f;
            // Anger: a fine tremble, and the jerk kicks the hand up before it settles.
            var tremble = new Vector3(Mathf.PerlinNoise(Time.time * 9f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 9f) - 0.5f, 0f) * (0.06f * anger + 0.1f * squeeze);
            // Walking: the hand leads a little in the direction he moves (the strings slant back to him).
            float vxBar = (bar.position.x - lastX) / dt;
            float leadTarget = Mathf.Clamp(vxBar / Mathf.Max(0.1f, walkSpeed), -1f, 1f);
            lead = Mathf.SmoothDamp(lead, leadTarget, ref leadVel, leadTime);
            t.position = Vector3.SmoothDamp(t.position, GripPoint() + pullOffset + tremble + Vector3.up * kick + Vector3.right * (lead * walkLead), ref vel, follow);
            hand.color = Color.Lerp(Color.white, angrySkin, Mathf.Clamp01(anger + squeeze * 0.5f));
            UpdateGrip();
            UpdateFingers();
            // Clenching: the hand squashes onto the bar and shakes.
            float sq = squeeze * (1f + 0.15f * Mathf.Sin(Time.time * 40f));
            hand.transform.localScale = new Vector3(baseHandScale.x * (1f - 0.07f * sq), baseHandScale.y * (1f + 0.05f * sq), baseHandScale.z);
            // The wrist trails the motion a little: dragging right tilts the hand left.
            lastX = bar.position.x;
            // The bar's visible slope (stays sensible while the bar is spun round when the strings tangle).
            var right = bar.right;
            float barSlope = Mathf.Atan2(right.y * Mathf.Sign(right.x + 1e-5f), Mathf.Abs(right.x) + 1e-4f) * Mathf.Rad2Deg;
            // The wrist tips forward with the walk (top of the hand leading), from the smoothed lead.
            float tilt = -lead * walkTilt + barSlope;
            // (Drawn hand: the tangle spins it round too, so its strings cross.)
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, handArt != null ? rig.barSpin : 0f, tilt), 1f - Mathf.Exp(-10f * dt));

            if (shadow != null)
            {
                shadow.transform.position = Vector3.SmoothDamp(shadow.transform.position, ShadowPoint(t.position), ref shadowVel, shadowFollow);
                shadow.transform.rotation = t.rotation;
                shadow.transform.localScale = hand.transform.localScale * baseShadowScale * (1f + 0.35f * anger);
                // Lifted off the floor (set changes) there is no wall behind him: the shadow fades.
                float lifted = rig.transform.position.y;
                float alpha = Mathf.Lerp(shadowAlpha, Mathf.Min(0.8f, shadowAlpha * 1.4f), anger);
                shadow.color = new Color(0f, 0f, 0f, alpha * Mathf.Clamp01(1f - lifted / 1.5f));
            }
        }

        // ---------- Placeholder art: a hand seen from the back, gripping a bar, fingers down ----------

        static (Sprite hand, Sprite shadow) cached;

        static (Sprite hand, Sprite shadow) BuildSprites(float worldWidth, Color skin)
        {
            if (cached.hand != null) return cached;
            const int W = 192, H = 384; // 1 x 2 units in shape space
            var ink = new Color(0.16f, 0.11f, 0.09f);
            var handPx = new Color32[W * H];
            var shadowPx = new Color32[W * H];
            float px = 1f / W; // shape units per pixel

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var p = new Vector2((x + 0.5f) * px, (y + 0.5f) * px);
                float d = HandSdf(p, out bool knuckleLine);
                // Hand: skin fill, wobbly ink outline, hatching on the left (shadow) side.
                float edge = -d / px; // pixels inside
                if (edge > 0f)
                {
                    Color c = skin;
                    float grain = (Mathf.PerlinNoise(x * 0.25f, y * 0.25f) - 0.5f) * 0.05f;
                    c = new Color(c.r + grain, c.g + grain, c.b + grain);
                    if (p.x < 0.42f && ((x + y) % 9) < 2) c = Color.Lerp(c, ink, 0.45f);
                    float inkW = 4.5f + Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 2f;
                    if (edge < inkW || knuckleLine) c = ink;
                    c.a = Mathf.Clamp01(edge);
                    handPx[y * W + x] = c;
                }
                // Shadow: same silhouette, a lighter fill with a soft darker outline along the
                // edge (reads as a hand, not a blob), feathering out a few pixels past it.
                float dp = d / px;                                         // pixels from the edge (negative inside)
                float fill = Mathf.Clamp01(-dp / 8f + 0.5f) * 0.62f;       // body of the shadow
                float rim = Mathf.Exp(-(dp + 2f) * (dp + 2f) / 18f);       // soft line just inside the edge
                float a = Mathf.Clamp01(fill + rim * 0.55f);
                shadowPx[y * W + x] = new Color(0f, 0f, 0f, a);
            }

            float ppu = W / worldWidth;
            var pivot = new Vector2(0.5f, 0.3f / 2f); // the grip (bar) point, in sprite-normalised coords
            cached = (Make(W, H, handPx, ppu, pivot), Make(W, H, shadowPx, ppu, pivot));
            return cached;
        }

        static Sprite Make(int w, int h, Color32[] px, float ppu, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
        }

        // Signed distance (negative inside) of the hand shape in a 1 x 2 box. Bar grip at y = 0.3.
        static float HandSdf(Vector2 p, out bool knuckleLine)
        {
            float d = Capsule(p, new Vector2(0.5f, 2.3f), new Vector2(0.5f, 1.0f), 0.17f);           // forearm (off the top)
            d = Mathf.Min(d, RoundBox(p, new Vector2(0.5f, 0.72f), new Vector2(0.25f, 0.22f), 0.1f)); // back of the hand
            // Four fingers curling down over the bar.
            float[] fx = { 0.31f, 0.44f, 0.57f, 0.69f };
            float[] fy = { 0.27f, 0.2f, 0.21f, 0.28f };
            float fingers = float.MaxValue;
            for (int i = 0; i < 4; i++)
                fingers = Mathf.Min(fingers, Capsule(p, new Vector2(fx[i], 0.58f), new Vector2(fx[i], fy[i]), 0.062f));
            d = Mathf.Min(d, fingers);
            d = Mathf.Min(d, Capsule(p, new Vector2(0.27f, 0.68f), new Vector2(0.14f, 0.42f), 0.07f));  // thumb
            // Ink lines between fingers and across the knuckles.
            knuckleLine = false;
            if (p.y < 0.56f && p.y > 0.2f)
                for (int i = 0; i < 3; i++)
                    if (Mathf.Abs(p.x - (fx[i] + fx[i + 1]) * 0.5f) < 0.006f && fingers < 0f) knuckleLine = true;
            if (Mathf.Abs(p.y - 0.53f) < 0.006f && p.x > 0.26f && p.x < 0.74f) knuckleLine = true;
            return d;
        }

        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float RoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            Vector2 q = new(Mathf.Abs(p.x - c.x) - half.x + r, Mathf.Abs(p.y - c.y) - half.y + r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }
    }
}

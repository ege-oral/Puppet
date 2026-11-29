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
    /// Cursed balloons are dark (don't press). A swap flips a held cap to a new letter.
    /// Top-right: tension of the current story string; when full it SNAPS.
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
        [Tooltip("Whole words (memos) are centred on this x (canvas px), left of Edmund so they don't cover him acting.")]
        public float wordCenterX = -180f;
        public float capWidth = 190f;

        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Red = new(0.88f, 0.27f, 0.17f);
        static readonly Color DangerTint = new(1f, 0.62f, 0.5f);
        static readonly Color CursedTint = new(0.42f, 0.32f, 0.48f);
        const float ArtAspect = 197f / 224f;

        [Header("Success shine")]
        [Tooltip("Seconds for the light band to sweep one cap. Plays once per completed sequence.")]
        public float shineDuration = 0.5f;
        [Tooltip("Delay between neighbouring caps (left to right wave).")]
        public float shineStagger = 0.08f;
        [Tooltip("Max tilt in degrees (top leans back, then forward).")]
        public float shineTilt = 35f;

        class Slot
        {
            public RectTransform root;
            public Image cap, rope, glow, face, band;
            public UIPerspectiveTilt capTilt, faceTilt;
            public RectTransform cross;
            public Text tag;
            public CanvasGroup group;
            public BalloonState shown = BalloonState.Hidden;
            public float animTime;
            public Vector2 pos;
            public bool placed, done;
            public float perfectTime = -1f;
            public RectTransform pips;   // double-press letter: two dots under the cap
            public Image[] pipDots;
            public float tapFlash;       // double-press: 0 on the first tap, rising to 1 as its dot fades to gold
            public float leaveTime = -1f; // a resisted DON'T: seconds since the row moved on without it (-1 = still standing)
            public Vector2 tagPos;       // the tag's resting spot above the cap
        }

        static readonly Color Gold = new(1f, 0.82f, 0.3f);
        const float PerfectFlashSeconds = 0.6f;

        readonly List<Slot> slots = new();
        readonly Dictionary<Key, VirtualKeyboard.KeySprites> spriteMap = new();
        readonly List<Image> dots = new();
        [Tooltip("The row of dots showing how many letters are left in the sequence.")]
        public bool showProgressDots = false;

        /// <summary>Tutorial: a tiny wobbling hint floating over the letter that's waiting (null = none).</summary>
        [System.NonSerialized] public string hint;
        Text hintText;
        float hintAlpha;
        int hintSlot = -1;
        Font font;
        Sprite circle;
        RectTransform rowRoot, meterRoot;
        bool wordLayout; // the last task was a whole word (kept while its caps fly off after the task ends)
        Text headerText, statsText, snapText;
        float hintTimer;

        [Header("Debug")]
        [Tooltip("Show DONE / SKIPPED / PERFECT counters (off for players: no text).")]
        public bool showDebugStats;

        /// <summary>A patient (onboarding) balloon is waiting: wiggle its key every so often.</summary>
        void WaitingHint(Balloon b)
        {
            hintTimer -= Time.deltaTime;
            if (hintTimer > 0f) return;
            hintTimer = 1.2f;
            keyboard?.GetView(b.key)?.Shake(0.6f);
        }
        Image beatDot, meterFill;
        float feedbackFlash, snapTime = -1f;
        int snappedStage;
        Sprite bandSprite, glowSprite;
        float shineStart = -1f;
        BalloonGame.Phase lastPhase;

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
            game.SwapStarted += OnSwap;
            game.StringSnapped += OnSnapped;
            game.BalloonGrabbed += OnGrabbed;
            game.BalloonTapped += OnTapped;
        }

        void OnDisable()
        {
            if (game == null) return;
            game.BalloonPopped -= OnPopped;
            game.BalloonSpawned -= OnSpawned;
            game.WrongKey -= OnWrongKey;
            game.SwapStarted -= OnSwap;
            game.StringSnapped -= OnSnapped;
            game.BalloonGrabbed -= OnGrabbed;
            game.BalloonTapped -= OnTapped;
        }

        void OnTapped(Balloon b)
        {
            if (b.taps == 0) return; // the first tap was forgotten (too slow): the dot just goes dark
            var list = game.Balloons;
            for (int i = 0; i < list.Count && i < slots.Count; i++)
                if (list[i] == b) slots[i].tapFlash = 0f; // the dot fades in from here (no bump, no shake)
        }

        void OnGrabbed(Balloon b)
        {
            if (!b.perfect) return;
            var list = game.Balloons;
            for (int i = 0; i < list.Count && i < slots.Count; i++)
                if (list[i] == b) slots[i].perfectTime = 0f;
        }

        void OnPopped(Balloon b)
        {
            feedbackFlash = 1f;
            keyboard?.GetView(b.key)?.Shake();
        }

        // Wiggle the matching key on the keyboard so the player can find it.
        void OnSpawned(Balloon b) => keyboard?.GetView(b.key)?.Shake(0.6f);
        void OnSwap(Balloon b) => keyboard?.GetView(b.key)?.Shake(1f);

        void OnWrongKey(Key key)
        {
            keyboard?.GetView(key)?.Shake();
            feedbackFlash = Mathf.Max(feedbackFlash, 0.7f);
        }

        void OnSnapped(int stage)
        {
            snappedStage = stage;
            snapTime = 0f;
        }

        void Update()
        {
            var balloons = game.Balloons;
            double beat = game.Beat;
            float beatPulse = game.CurrentPhase == BalloonGame.Phase.Idle
                ? 0f
                : Mathf.Pow(1f - Mathf.Repeat((float)beat, 1f), 4f);

            while (slots.Count < balloons.Count) slots.Add(NewSlot());

            // Sequence complete -> start the shine.
            var phaseNow = game.CurrentPhase;
            bool completed = phaseNow is BalloonGame.Phase.Success or BalloonGame.Phase.Snap;
            if (completed && lastPhase is not (BalloonGame.Phase.Success or BalloonGame.Phase.Snap))
                shineStart = Time.time;
            if (!completed) shineStart = -1f;
            lastPhase = phaseNow;
            int heldOrder = 0;
            if (game.CurrentTask != null) wordLayout = game.CurrentTask.allAtOnce;
            if (game.Mashing) wordLayout = true; // the pair sits centred, like a word

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                var b = i < balloons.Count ? balloons[i] : null;
                var state = b != null ? b.state : BalloonState.Hidden;

                // Let a pop / fly-away / resist finish even after the logic has reset the balloon.
                if (state == BalloonState.Hidden && !s.done &&
                    (s.shown is BalloonState.Popped or BalloonState.Released or BalloonState.Resisted))
                    state = s.shown;

                if (state != s.shown)
                {
                    s.shown = state;
                    s.animTime = 0f;
                    s.done = false;
                    if (state == BalloonState.Inflating) s.placed = false;
                    // (OnGrabbed sets the flash just before the Held state shows up, so keep it then.)
                    if (state != BalloonState.Held) s.perfectTime = -1f;
                    s.leaveTime = -1f;
                }
                s.animTime += Time.deltaTime;

                bool visible = state != BalloonState.Hidden && !s.done;
                s.root.gameObject.SetActive(visible);
                if (!visible) continue;

                bool cursed = b != null && b.kind == BalloonKind.Cursed;
                // A held cap that's to be let go of turns back to cream: "lift this finger".
                bool releaseCue = b != null && b.releaseNow && state == BalloonState.Held;
                bool pressedArt = state is BalloonState.Held or BalloonState.Released && !releaseCue;
                // Mash letter: flashes its pressed (red) art on every press that counts.
                bool mashHit = b != null && b.mash && Time.unscaledTime - b.mashHitTime < 0.12f;
                if (mashHit) pressedArt = true;
                if (b != null) SetArt(s, b.key, pressedArt);

                Vector2 target = new((i - game.LayoutIndex) * spacing, 0f);
                // A whole word shows at once: centre it (off to the left), not trailing to the right over Edmund.
                if (wordLayout)
                    target = new Vector2(wordCenterX - rowCenter.x + (i - (game.Balloons.Count - 1) * 0.5f) * spacing, 0f);
                if (b != null && b.mash)
                    target = MashCentre(out float mx)
                        ? new Vector2(mx + (i - 0.5f) * spacing, 0f)
                        : new Vector2(-rowCenter.x + (i - 0.5f) * spacing, 0f); // centred on screen
                if (!s.placed) { s.pos = target; s.placed = true; }
                s.pos = Vector2.Lerp(s.pos, target, 1f - Mathf.Exp(-14f * Time.deltaTime));

                float scale = 1f, alpha = 1f, rot = 0f, tilt = 0f, shine = 0f, sweep = 0f, flash = 0f, flipX = 1f;
                Color tint = Color.white;
                Vector2 offset = Vector2.zero;
                string tag = "";

                switch (state)
                {
                    case BalloonState.Inflating:
                    {
                        if (b.mash)
                        {
                            // Mash: the one to press next bobs up, the other waits; a press squashes it.
                            int idx = i;
                            bool next = game.MashNext < 0 || game.MashNext == idx;
                            float since = Time.unscaledTime - b.mashHitTime;
                            float squash = since < 0.15f ? 1f - since / 0.15f : 0f;
                            scale = (next ? 1.08f : 0.92f) + Mathf.Sin(Time.time * 9f + i) * 0.03f - 0.12f * squash;
                            rot = Mathf.Sin(Time.time * 14f + i * 2f) * (next ? 4f : 1.5f);
                            if (next) WaitingHint(b);
                            break;
                        }
                        if (b.patient)
                        {
                            // Onboarding: no timer. It just bobs and waits for you.
                            scale = 1f + Mathf.Sin(Time.time * 3f) * 0.05f + beatPulse * 0.04f;
                            rot = Mathf.Sin(Time.time * 1.7f) * 5f;
                            WaitingHint(b);
                            break;
                        }
                        float p = b.Progress(beat);
                        scale = Mathf.Lerp(0.35f, 1.25f, p) * (1f + beatPulse * 0.06f);
                        if (cursed)
                        {
                            tint = CursedTint;
                            rot = Mathf.Sin(Time.time * 5f) * 6f;
                            tag = "DON'T"; // the one instruction word we keep
                        }
                        else
                        {
                            tint = Color.Lerp(Color.white, DangerTint, p * p);
                            rot = Mathf.Sin(Time.time * (8f + 22f * p)) * 10f * p;
                            if (b.doubleTap) rot *= 0.4f; // calmer: it stays up longer (two presses)
                        }
                        break;
                    }
                    case BalloonState.Swapping:
                    {
                        // The cap flips over: old letter -> new letter. Then it shakes until re-grabbed.
                        const float flip = 0.3f;
                        if (s.animTime < flip)
                        {
                            flipX = Mathf.Abs(Mathf.Cos(Mathf.PI * s.animTime / flip));
                            if (s.animTime < flip * 0.5f) SetArt(s, b.swapFrom, true);
                        }
                        float p = b.Progress(beat);
                        scale = 1.05f + Mathf.Sin(Time.time * 20f) * 0.05f;
                        tint = Color.Lerp(Color.white, DangerTint, p * p);
                        rot = s.animTime < flip ? 0f : Mathf.Sin(Time.time * 30f) * 8f;
                        break;
                    }
                    case BalloonState.Held:
                        scale = 0.9f + Mathf.Sin(Time.time * 6f + i) * 0.025f + beatPulse * 0.05f;
                        rot = Mathf.Sin(Time.time * 2f + i) * 2f;
                        if (releaseCue)
                        {
                            // Let go of this one: it brightens, swells gently and floats up a little.
                            scale = 1.02f + Mathf.Sin(Time.time * 4f) * 0.06f;
                            offset = new Vector2(0f, 26f + Mathf.Sin(Time.time * 3f) * 8f);
                            rot = 0f;
                        }
                        if (s.perfectTime >= 0f)
                        {
                            // PERFECT: white flash + pop + gold tag, fading out.
                            s.perfectTime += Time.deltaTime;
                            flash = 1f - s.perfectTime / PerfectFlashSeconds;
                            if (flash <= 0f) { flash = 0f; s.perfectTime = -1f; }
                            scale += 0.18f * flash * flash;
                            tag = flash > 0f ? "PERFECT" : "";
                        }
                        if (shineStart >= 0f)
                        {
                            // Left-to-right wave, plays once.
                            float local = Time.time - shineStart - heldOrder * shineStagger;
                            if (local >= 0f)
                            {
                                float u = local / shineDuration;
                                if (u <= 1f)
                                {
                                    float e = u * u * (3f - 2f * u);         // smoothstep
                                    sweep = e;                               // light band: top -> bottom
                                    shine = Mathf.Sin(u * Mathf.PI);         // 0 -> 1 -> 0
                                    tilt = Mathf.Lerp(-shineTilt, shineTilt, e) * shine; // top leans back, then forward
                                    scale += shine * 0.08f;
                                    rot = 0f;
                                }
                            }
                            // Faces stay a little lit between sweeps.
                            shine = Mathf.Max(shine, 0.4f);
                        }
                        heldOrder++;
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
                    case BalloonState.Resisted:
                    {
                        // Resisted: the DON'T stays in its place in the row (dimmed, still), so there's no
                        // gap between the letters. It only goes once the row resets without it.
                        tint = CursedTint;
                        float settle = Mathf.Clamp01(s.animTime / 0.2f);
                        scale = Mathf.Lerp(1.15f, 0.9f, settle * settle * (3f - 2f * settle));
                        alpha = Mathf.Lerp(1f, 0.6f, settle);
                        if (b == null || b.state != BalloonState.Resisted)
                        {
                            if (s.leaveTime < 0f) s.leaveTime = 0f;
                            s.leaveTime += Time.deltaTime;
                            float t = s.leaveTime / 0.3f;
                            scale = Mathf.Lerp(0.9f, 0.2f, t);
                            alpha = 0.6f * (1f - t);
                            if (t >= 1f) s.done = true;
                        }
                        break;
                    }
                    case BalloonState.Released:
                    {
                        float t = s.animTime / 0.45f;
                        scale = 0.9f;
                        if (cursed) { tint = CursedTint; alpha = 0.6f; } // a resisted DON'T flies off with the row
                        offset = new Vector2(Mathf.Sin(t * 6f + i) * 20f, t * t * 600f);
                        alpha *= 1f - t;
                        if (t >= 1f) s.done = true;
                        break;
                    }
                }

                s.root.anchoredPosition = s.pos + offset;
                s.root.localScale = new Vector3(scale * flipX, scale, 1f);
                // Cursed = a cross over the cap instead of words.
                s.cross.gameObject.SetActive(cursed && state is BalloonState.Inflating or BalloonState.Resisted);
                // Double-press = two dots under the cap; one lights per press.
                bool mashPips = b != null && b.mash && state == BalloonState.Inflating;
                bool showPips = b != null && (b.doubleTap || b.mash) && state == BalloonState.Inflating;
                s.pips.gameObject.SetActive(showPips);
                if (mashPips) MashDots(s, i);
                else if (showPips && s.pipDots[2].gameObject.activeSelf) ResetDots(s);
                if (!mashPips && showPips)
                    for (int d = 0; d < s.pipDots.Length; d++)
                    {
                        var off = new Color(Cream.r, Cream.g, Cream.b, 0.45f);
                        // A pressed dot fades softly to gold over 0.25 s.
                        float lit = d < b.taps ? Mathf.SmoothStep(0f, 1f, s.tapFlash) : 0f;
                        s.pipDots[d].color = Color.Lerp(off, Gold, lit);
                    }
                if (showPips && b.taps > 0) s.tapFlash = Mathf.Min(1f, s.tapFlash + Time.deltaTime / 0.25f);
                s.root.localRotation = Quaternion.Euler(tilt, 0, rot);
                s.capTilt.Tilt = tilt;
                s.faceTilt.Tilt = tilt;
                s.cap.color = tint;

                // Lit-up face + glossy band (masked to the cap shape) + warm glow behind.
                float capH = capWidth * ArtAspect;
                s.face.color = flash > 0f
                    ? new Color(1f, 1f, 1f, 0.55f * flash)
                    : new Color(1f, 0.9f, 0.7f, 0.1f * shine);
                s.band.color = new Color(1f, 1f, 1f, 0.85f * Mathf.Sin(sweep * Mathf.PI));
                s.band.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(capH * 0.8f, -capH * 0.8f, sweep));
                s.glow.color = new Color(1f, 0.72f, 0.4f, 0.55f * shine);
                s.glow.rectTransform.localScale = Vector3.one * (1f + 0.15f * shine);
                s.group.alpha = alpha;
                bool doubleTag = b != null && b.doubleTap && state == BalloonState.Inflating;
                if (doubleTag) tag = "DOUBLE"; // press it twice
                s.tag.text = tag; // "DON'T" on cursed balloons, "DOUBLE" on double-press ones, "PERFECT" on on-beat grabs
                // DOUBLE stays still while its cap shakes: undo the cap's wobble and pulse on the tag
                // (it still rides up as the cap grows, so it never sits on the letter).
                var tagRt = s.tag.rectTransform;
                if (doubleTag)
                {
                    tagRt.localRotation = Quaternion.Euler(0f, 0f, -rot);
                    tagRt.anchoredPosition = Quaternion.Euler(0f, 0f, -rot) * s.tagPos;
                    float steady = b.patient ? 1f : Mathf.Lerp(0.35f, 1.25f, b.Progress(beat)); // growth without the beat pulse
                    tagRt.anchoredPosition *= steady / Mathf.Max(0.01f, scale);
                    tagRt.localScale = new Vector3(1f / Mathf.Max(0.01f, scale * flipX), 1f / Mathf.Max(0.01f, scale), 1f);
                }
                else if (tagRt.localScale != Vector3.one || tagRt.localRotation != Quaternion.identity)
                {
                    tagRt.localRotation = Quaternion.identity;
                    tagRt.localScale = Vector3.one;
                    tagRt.anchoredPosition = s.tagPos;
                }
                s.tag.color = cursed ? new Color(0.75f, 0.6f, 0.9f)
                    : doubleTag ? Gold
                    : new Color(Gold.r, Gold.g, Gold.b, flash);
                s.rope.enabled = !cursed;
            }

            UpdateHud(balloons, beat, beatPulse);
        }

        const int MaxMashDots = 8;

        /// <summary>A mash pair stands beside this (e.g. Edmund, caged), not over him. Null: centred.</summary>
        [System.NonSerialized] public Transform mashBeside;
        [Tooltip("Mash pair: how far right of mashBeside its centre sits (canvas px).")]
        public float mashSideOffset = 330f;

        // The mash pair's centre in the row's space: just right of mashBeside on screen.
        bool MashCentre(out float x)
        {
            x = 0f;
            if (mashBeside == null || rowRoot == null) return false;
            var canvas = rowRoot.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var view = cam != null ? cam : Camera.main;
            if (view == null) return false;
            var screen = view.WorldToScreenPoint(mashBeside.position);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rowRoot, screen, cam, out var local)) return false;
            x = local.x + mashSideOffset;
            return true;
        }

        // A mash pair's count as the gold dots, half the row under each cap (left cap: the first half).
        void MashDots(Slot s, int capIndex)
        {
            int perCap = Mathf.Clamp(Mathf.CeilToInt(game.MashNeeded * 0.5f), 1, MaxMashDots);
            // Small enough that each cap's row stays under its own cap.
            float gap = capWidth * 0.75f / Mathf.Max(1, perCap), pip = Mathf.Min(capWidth * 0.12f, gap * 0.8f);
            float lit = game.MashProgress * 0.5f; // they alternate: each cap's row fills with half the presses
            var off = new Color(Cream.r, Cream.g, Cream.b, 0.45f);
            for (int d = 0; d < s.pipDots.Length; d++)
            {
                var dot = s.pipDots[d];
                bool on = d < perCap;
                if (dot.gameObject.activeSelf != on) dot.gameObject.SetActive(on);
                if (!on) continue;
                dot.rectTransform.sizeDelta = new Vector2(pip, pip);
                dot.rectTransform.anchoredPosition = new Vector2((d - (perCap - 1) * 0.5f) * gap, 0f);
                dot.color = Color.Lerp(off, Gold, Mathf.Clamp01(lit - d));
            }
        }

        // Back to the double-press pair (after a mash used the whole row).
        void ResetDots(Slot s)
        {
            float pip = capWidth * 0.16f;
            for (int d = 0; d < s.pipDots.Length; d++)
            {
                var dot = s.pipDots[d];
                dot.gameObject.SetActive(d < 2);
                dot.rectTransform.sizeDelta = new Vector2(pip, pip);
                if (d < 2) dot.rectTransform.anchoredPosition = new Vector2((d == 0 ? -1f : 1f) * pip * 0.85f, 0f);
            }
        }

        void SetArt(Slot s, Key key, bool pressed)
        {
            if (!spriteMap.TryGetValue(key, out var art)) return;
            var sprite = pressed && art.pressed != null ? art.pressed : art.normal;
            if (s.cap.sprite != sprite) s.cap.sprite = sprite;
        }

        void LateUpdate() => UpdateHint();

        void UpdateHint()
        {
            if (hintText == null)
            {
                hintText = new GameObject("Tutorial Hint", typeof(RectTransform)).AddComponent<Text>();
                hintText.rectTransform.SetParent(rowRoot, false);
                hintText.rectTransform.sizeDelta = new Vector2(400f, 40f);
                hintText.font = font;
                hintText.fontSize = 30;
                hintText.alignment = TextAnchor.MiddleCenter;
                hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
                hintText.raycastTarget = false;
                var o = hintText.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.16f, 0.11f, 0.09f, 0.9f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            var step = game.CurrentStep;
            bool waiting = !string.IsNullOrEmpty(hint) && step != null && game.CurrentPhase == BalloonGame.Phase.Playing
                && step.balloon < slots.Count
                && (game.Balloons[step.balloon].state == BalloonState.Inflating                       // a letter to press
                    || (step.type == StepType.Release && game.Balloons[step.balloon].releaseNow)); // one to let go
            if (waiting && hintSlot != step.balloon) { hintSlot = step.balloon; hintAlpha = 0f; } // fade in over each new letter
            hintAlpha = Mathf.MoveTowards(hintAlpha, waiting ? 1f : 0f, Time.deltaTime / (waiting ? 0.5f : 0.15f));
            hintText.gameObject.SetActive(hintAlpha > 0f);
            if (hintAlpha <= 0f) return;
            hintText.text = hint;
            hintText.transform.SetAsLastSibling();
            float t = Time.time;
            var anchor = slots[Mathf.Clamp(hintSlot, 0, slots.Count - 1)].root;
            // Floats just above the letter, bobbing and gently wobbling.
            hintText.rectTransform.anchoredPosition = anchor.anchoredPosition + new Vector2(0f, 120f + Mathf.Sin(t * 2.4f) * 6f);
            hintText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f) * 3f);
            hintText.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 3.1f) * 0.03f);
            hintText.color = new Color(Cream.r, Cream.g, Cream.b, 0.9f * hintAlpha);
        }

        void UpdateHud(IReadOnlyList<Balloon> balloons, double beat, float beatPulse)
        {
            var phase = game.CurrentPhase;
            var stage = game.Stage;

            // No instructions anywhere: the only line of text is the ending.
            headerText.text = phase == BalloonGame.Phase.Free ? "EDMUND IS FREE" : "";

            // F1: debug readout, including exactly which keys the game receives right now
            // (if a held key is missing here, the keyboard itself didn't report it: ghosting).
            var kbd = UnityEngine.InputSystem.Keyboard.current;
            if (kbd != null && kbd.f1Key.wasPressedThisFrame) showDebugStats = !showDebugStats;
            statsText.gameObject.SetActive(showDebugStats);
            if (showDebugStats)
            {
                var held = new System.Text.StringBuilder();
                if (kbd != null)
                    foreach (var k in kbd.allKeys)
                        if (k.isPressed) held.Append(k.displayName).Append(' ');
                var want = new System.Text.StringBuilder();
                foreach (var b in balloons)
                    if (b.kind == BalloonKind.Normal && b.state is BalloonState.Held or BalloonState.Inflating)
                        want.Append(b.key.ToString().Replace("Key", "")).Append(' ');
                statsText.text = $"KEYS HELD: {held}\nBALLOONS UP: {want}\nDONE {game.Completed}  PERFECT {game.Perfects}";
            }

            // Progress dots.
            while (dots.Count < balloons.Count) dots.Add(NewDot());
            for (int i = 0; i < dots.Count; i++)
            {
                // Off: showing what's still to come takes the tension out (Efe). Kept as a toggle.
                bool on = showProgressDots && i < balloons.Count && phase is not (BalloonGame.Phase.Idle or BalloonGame.Phase.Free);
                dots[i].gameObject.SetActive(on);
                if (!on) continue;
                float x = (i - (balloons.Count - 1) * 0.5f) * 36f;
                dots[i].rectTransform.anchoredPosition = new Vector2(x, 395f);
                var st = balloons[i].state;
                dots[i].color = st switch
                {
                    BalloonState.Held or BalloonState.Released => Red,
                    BalloonState.Resisted => CursedTint,
                    _ => balloons[i].kind == BalloonKind.Cursed
                        ? new Color(CursedTint.r, CursedTint.g, CursedTint.b, 0.6f)
                        : new Color(Cream.r, Cream.g, Cream.b, 0.3f),
                };
            }

            // Driven from outside (stage tasks): only show the beat while a task is running.
            beatDot.gameObject.SetActive((!game.externalControl || game.InTask) && string.IsNullOrEmpty(hint)); // the lesson waits: no beat
            beatDot.color = new Color(Cream.r, Cream.g, Cream.b, 0.15f + beatPulse * 0.85f);
            beatDot.rectTransform.localScale = Vector3.one * (1f + beatPulse * 0.4f);

            // String tension meter: trembles as it nears snapping.
            bool showMeter = game.Lesson == 0 && !game.InTask && phase is not (BalloonGame.Phase.Idle or BalloonGame.Phase.Free);
            meterRoot.gameObject.SetActive(showMeter);
            if (showMeter)
            {
                var meterStage = phase == BalloonGame.Phase.Snap ? game.stages[snappedStage] : stage;
                float tension = phase == BalloonGame.Phase.Snap ? 1f : game.Tension;
                meterFill.color = meterStage.color;
                meterFill.rectTransform.anchorMax = new Vector2(tension, 1f);
                float tremble = tension > 0.6f ? (tension - 0.6f) * 10f : 0f;
                meterRoot.anchoredPosition = new Vector2(-40f, -40f) +
                    new Vector2(Mathf.Sin(Time.time * 47f), Mathf.Sin(Time.time * 53f)) * tremble;
            }

            // SNAP! overlay.
            if (snapTime >= 0f)
            {
                snapTime += Time.deltaTime;
                float t = snapTime / 1.6f;
                snapText.gameObject.SetActive(t < 1f);
                snapText.text = "SNAP!";
                var c = game.stages[snappedStage].color;
                snapText.color = new Color(c.r, c.g, c.b, 1f - t * t);
                snapText.rectTransform.localScale = Vector3.one * (1.6f - 0.6f * Mathf.Min(1f, t * 4f));
                snapText.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(snapTime * 40f) * 6f * (1f - t));
                if (t >= 1f) snapTime = -1f;
            }
        }

        static string Title(string s) => string.IsNullOrEmpty(s) ? s : s[0] + s.Substring(1).ToLowerInvariant();

        // ---------- Construction ----------

        void Build()
        {
            font = GameFont.Font; // game font (Assets/_Game/Resources/Fonts)
            circle = MakeCircle(64);
            bandSprite = MakeBand(8, 64);
            glowSprite = MakeGlow(128);
            var root = canvasRoot != null ? canvasRoot : (RectTransform)transform;

            headerText = Txt("Ending", root, 64, new Vector2(0f, 440f));

            rowRoot = NewRect("BalloonRow", root);
            rowRoot.anchoredPosition = rowCenter;
            rowRoot.sizeDelta = Vector2.zero;

            statsText = Txt("DebugStats", root, 28, new Vector2(40f, -40f));
            var srt = statsText.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
            srt.sizeDelta = new Vector2(900f, 140f);
            statsText.horizontalOverflow = HorizontalWrapMode.Overflow;
            statsText.alignment = TextAnchor.UpperLeft;

            beatDot = NewImage("BeatDot", root, Cream);
            beatDot.sprite = circle;
            beatDot.rectTransform.anchoredPosition = new Vector2(0f, 360f);
            beatDot.rectTransform.sizeDelta = new Vector2(20f, 20f);

            // Tension meter (top-right, above Edmund).
            meterRoot = NewRect("StringMeter", root);
            meterRoot.anchorMin = meterRoot.anchorMax = meterRoot.pivot = new Vector2(1f, 1f);
            meterRoot.sizeDelta = new Vector2(380f, 40f);
            meterRoot.anchoredPosition = new Vector2(-40f, -40f);
            var barBg = NewImage("BarBG", meterRoot, new Color(Cream.r, Cream.g, Cream.b, 0.15f));
            var bbr = barBg.rectTransform;
            bbr.anchorMin = new Vector2(0f, 0f);
            bbr.anchorMax = new Vector2(1f, 0f);
            bbr.pivot = new Vector2(0.5f, 0f);
            bbr.sizeDelta = new Vector2(0f, 14f);
            bbr.anchoredPosition = new Vector2(0f, 6f);
            meterFill = NewImage("Fill", bbr, Cream);
            var mfr = meterFill.rectTransform;
            mfr.anchorMin = Vector2.zero;
            mfr.anchorMax = new Vector2(0f, 1f);
            mfr.offsetMin = mfr.offsetMax = Vector2.zero;

            snapText = Txt("Snap", root, 200, rowCenter);
            snapText.fontStyle = FontStyle.Bold;
            snapText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6f, -6f);
            snapText.gameObject.SetActive(false);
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

            float capH = capWidth * ArtAspect;

            // Warm glow behind the cap (only visible while shining).
            s.glow = NewImage("Glow", s.root, Color.clear);
            s.glow.sprite = glowSprite;
            s.glow.rectTransform.sizeDelta = new Vector2(capWidth * 1.7f, capH * 1.9f);

            s.cap = NewImage("Cap", s.root, Color.white);
            s.cap.preserveAspect = true;
            var crt = s.cap.rectTransform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            // The cap's own shape masks the shine layers.
            s.cap.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            s.capTilt = s.cap.gameObject.AddComponent<UIPerspectiveTilt>();

            s.face = NewImage("LitFace", crt, Color.clear);
            var frt = s.face.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            s.faceTilt = s.face.gameObject.AddComponent<UIPerspectiveTilt>();

            s.band = NewImage("ShineBand", crt, Color.clear);
            s.band.sprite = bandSprite;
            s.band.rectTransform.sizeDelta = new Vector2(capWidth * 1.8f, capH * 0.45f);
            s.band.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);

            // Cursed mark: a small red "no" badge on the cap's top-right corner, so the letter
            // itself stays fully readable (the dark tint + "DON'T" tag carry the rest).
            float badge = capWidth * 0.34f;
            s.cross = NewRect("NoBadge", s.root);
            s.cross.sizeDelta = new Vector2(badge, badge);
            s.cross.anchoredPosition = new Vector2(capWidth * 0.42f, capWidth * ArtAspect * 0.42f);
            var disc = NewImage("Disc", s.cross, new Color(0.85f, 0.22f, 0.3f));
            disc.sprite = circle;
            disc.rectTransform.sizeDelta = new Vector2(badge, badge);
            foreach (float angle in new[] { 45f, -45f })
            {
                var bar = NewImage("Bar", s.cross, new Color(1f, 0.95f, 0.9f));
                bar.rectTransform.sizeDelta = new Vector2(badge * 0.55f, badge * 0.14f);
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            s.cross.gameObject.SetActive(false);

            // Double-press mark: two dots either side of the string, just under the cap.
            // (A mash letter uses more of them, in a row: see MashDots.)
            float pip = capWidth * 0.16f;
            s.pips = NewRect("DoublePress", s.root);
            s.pips.anchoredPosition = new Vector2(0f, -capH * 0.5f - pip * 0.9f);
            s.pipDots = new Image[MaxMashDots];
            for (int d = 0; d < MaxMashDots; d++)
            {
                var dot = NewImage("Dot", s.pips, Cream);
                dot.sprite = circle;
                dot.rectTransform.sizeDelta = new Vector2(pip, pip);
                dot.rectTransform.anchoredPosition = new Vector2((d == 0 ? -1f : 1f) * pip * 0.85f, 0f);
                dot.gameObject.SetActive(d < 2);
                s.pipDots[d] = dot;
            }
            s.pips.gameObject.SetActive(false);

            s.tag = Txt("Tag", s.root, 30, new Vector2(0f, capWidth * ArtAspect * 0.5f + 24f));
            s.tag.fontStyle = FontStyle.Bold;
            s.tag.rectTransform.sizeDelta = new Vector2(300f, 40f);
            s.tagPos = s.tag.rectTransform.anchoredPosition;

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

        /// <summary>Horizontal light band: transparent -> white -> transparent, top to bottom.</summary>
        static Sprite MakeBand(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                byte a = (byte)(Mathf.Pow(v, 1.6f) * 255f);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Soft radial glow.</summary>
        static Sprite MakeGlow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(d * d * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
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

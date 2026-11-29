using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    /// <summary>
    /// Placeholder marionette built from primitives at runtime. Each limb is lifted by the
    /// keys mapped to it (KeyLayout): the more keys held for a limb, the higher it goes,
    /// so the puppet mirrors the shape of the player's hands.
    /// </summary>
    public class PuppetRig : MonoBehaviour
    {
        public BeatClock clock;

        /// <summary>2D sprite art for Edmund. Leave the sprites empty to fall back to the primitive placeholder.</summary>
        [System.Serializable]
        public class Art
        {
            public Sprite torso, armLeft, armRight, legLeft, legRight, controlBar;
            [Tooltip("Head shown on start (e.g. the Sad face).")]
            public Sprite face;
            [Tooltip("All expression heads, for SetFace(). They share the same neck position.")]
            public Sprite[] expressions;
            [Tooltip("Seamless vertical rope tile; repeats along each string.")]
            public Sprite rope;
            [Tooltip("Rope tile width in world units (story strings, normal strings).")]
            public float storyRopeWidth = 0.16f, ropeWidth = 0.09f;

            [Header("Scale")]
            [Tooltip("Body-part pixels per world unit.")]
            public float bodyPixelsPerUnit = 335f;
            [Tooltip("Head width in world units.")]
            public float headWidth = 1.55f;
            [Tooltip("Control bar width in world units.")]
            public float barWidth = 3.4f;

            [Header("Joints (normalized in each sprite, x from left, y from top)")]
            public Vector2 armLeftJoint = new(0.601f, 0.091f);
            public Vector2 armRightJoint = new(0.393f, 0.091f);
            public Vector2 legLeftJoint = new(0.554f, 0.064f);
            public Vector2 legRightJoint = new(0.471f, 0.064f);
            public Vector2 faceNeck = new(0.52f, 0.952f);

            public bool IsSet => torso != null && armLeft != null && armRight != null && legLeft != null && legRight != null && face != null;
        }

        public Art art = new();

        [Header("Pose")]
        public float armRaiseAngle = 140f;
        public float legRaiseAngle = 60f;
        public float response = 14f;

        [Header("Idle (standing still: a marionette is never quite still)")]
        public bool idleMotion = true;
        [Tooltip("Seconds of standing still (no walking, no keys) before the idle sway fades in.")]
        public float idleDelay = 0.4f;
        [Tooltip("How far he rocks from his feet as his weight shifts (degrees).")]
        public float idleSway = 1.5f;
        [Tooltip("How far the dangling arms / legs swing behind the body (degrees).")]
        public float idleArmSwing = 3.5f, idleLegSwing = 1.8f;
        [Tooltip("How far the slack strings let him sink (world units). Idle never lifts him.")]
        public float idleSettle = 0.03f;
        [Tooltip("Seconds between little arm tugs (the hand adjusting its grip): min, max.")]
        public Vector2 idleTugInterval = new(2.5f, 5f);

        /// <summary>0..1 set by a walker: legs kick alternately and the body hops like a marionette.</summary>
        [System.NonSerialized] public float walk;
        float walkPhase;

        static readonly Color Wood = new(0.86f, 0.70f, 0.52f);
        static readonly Color StringColor = new(0.95f, 0.95f, 0.9f);

        readonly Transform[] pivots = new Transform[4];
        readonly Transform[] tips = new Transform[4];
        readonly Transform[] anchors = new Transform[5]; // 4 limbs + head
        readonly Transform[] strings = new Transform[5];
        readonly float[] amount = new float[4];
        readonly int[] pressed = new int[4];

        Transform body, head, headTip, barRoot;
        float bounce, slump;
        float idle, idleRaw, stillFor, idleSeed, nextTug;
        Vector3 headBase;
        // Acting out a word (memo commands): a pose layer over the keys.
        string action;
        float actionT, actionDur;
        readonly float[] tug = new float[4];

        void Awake()
        {
            Build();
            headBase = head.localPosition;
            idleSeed = Random.value * 100f; // NPC puppets don't sway in lockstep
            nextTug = Random.Range(idleTugInterval.x, idleTugInterval.y);
        }

        // The three story strings: bronze (left arm), silver (right arm), gold (head).
        static readonly int[] CutOrder = { (int)Limb.LeftArm, (int)Limb.RightArm, 4 };
        static readonly Color[] CutColors =
        {
            new(0.8f, 0.5f, 0.25f), new(0.8f, 0.83f, 0.88f), new(1f, 0.8f, 0.3f),
        };

        readonly bool[] freeLimb = new bool[4];
        bool fullyFree;
        float barLift;
        /// <summary>Degrees the control bar is turned around its vertical axis (180 = strings crossed: tangled).</summary>
        [System.NonSerialized] public float barSpin;

        void OnEnable()
        {
            GameEvents.Judged += OnJudged;
            GameEvents.StringCut += OnStringCut;
        }

        void OnDisable()
        {
            GameEvents.Judged -= OnJudged;
            GameEvents.StringCut -= OnStringCut;
        }

        /// <summary>Snap a story string: its limb stops following the keys and moves on its own.</summary>
        void OnStringCut(int index)
        {
            if (index < 0 || index >= CutOrder.Length) return;
            int s = CutOrder[index];
            strings[s].gameObject.SetActive(false);
            if (s < 4) freeLimb[s] = true;
            else
            {
                // Gold = the head string: Edmund is free. Everything lets go.
                fullyFree = true;
                for (int i = 0; i < 5; i++) strings[i].gameObject.SetActive(false);
                for (int i = 0; i < 4; i++) freeLimb[i] = true;
            }
            slump = 1f;
        }

        /// <summary>Act out a command word (OBEY, NOD, SMILE, BOW, SIT, QUIET, STAY, DANCE, JUMP...).
        /// Overrides the key-driven pose for its duration. Returns how long it takes (seconds).</summary>
        public float PlayAction(string word) => PlayAction(word, 0f);

        /// <summary>Same, stretched to <paramref name="seconds"/> (0 = its usual length): a longer hold of the pose.</summary>
        public float PlayAction(string word, float seconds)
        {
            action = (word ?? "").Trim().ToUpperInvariant();
            actionT = 0f;
            actionDur = action switch
            {
                "OBEY" => 1.5f, "NOD" => 1.4f, "SMILE" => 1.5f, "BOW" => 1.9f, "SIT" => 2.1f,
                "QUIET" => 1.7f, "STAY" => 1.7f, "DANCE" => 2.6f, "JUMP" => 1.4f, _ => 1.2f,
            };
            if (seconds > 0f) actionDur = seconds;
            string face = action switch
            {
                "OBEY" or "STAY" => "Sad", "SMILE" => "Laughing", "QUIET" => "Worried", "DANCE" => "Happy",
                "JUMP" => "Surprised", "BOW" or "NOD" or "SIT" => "Sad", _ => null,
            };
            if (face != null) SetFace(face);
            return actionDur;
        }

        /// <summary>Seconds left of the word being acted out (0 = none).</summary>
        public float ActionLeft => actionDur > 0f ? Mathf.Max(0f, actionDur - actionT) : 0f;

        struct ActionPose
        {
            public float armL, armR, legL, legR;   // 0..1 lift, like the keys
            public float bodyY, bodyRot, squash;  // squash > 0 = shorter
            public float headY, headRot;
            public float barY, barTilt, shakeX;
            public float armRIn;                  // degrees the right arm swings inward, across him (salute, shush)
        }

        static float Plateau(float u, float rise = 0.25f, float fall = 0.75f) =>
            Mathf.SmoothStep(0f, 1f, u / rise) * (1f - Mathf.SmoothStep(0f, 1f, (u - fall) / (1f - fall)));

        ActionPose EvalAction(float t, float u)
        {
            var p = new ActionPose();
            float b = Plateau(u);
            switch (action)
            {
                case "OBEY": // snaps to attention and salutes, hand to his brow
                    p.armRIn = 168f * Plateau(u, 0.12f, 0.85f);
                    p.squash = -0.04f * b;  // stands tall
                    p.bodyY = 0.04f * b - 0.08f * Mathf.Exp(-Mathf.Pow((u - 0.12f) * 18f, 2f)); // heel click
                    p.barY = 0.15f * b;
                    break;
                case "NOD": // two nods on the head string
                    float nod = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI * 4f)) * Plateau(u, 0.1f, 0.9f);
                    p.headY = -0.16f * nod;
                    p.headRot = 4f * nod;
                    p.bodyY = -0.02f * nod;
                    break;
                case "SMILE": // a big grin, arms open, little bounces
                    p.armL = p.armR = 0.38f * b;
                    p.bodyY = 0.1f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * b;
                    p.headRot = 6f * Mathf.Sin(u * Mathf.PI * 2f) * b;
                    break;
                case "BOW": // facing us: the head drops behind the collar, he folds a little
                    p.headY = -0.38f * b;
                    p.headRot = 0f;
                    p.squash = 0.1f * b;
                    p.bodyY = -0.08f * b;
                    p.armL = p.armR = 0.05f;
                    p.barY = -0.35f * b; // the hand lowers him
                    break;
                case "SIT": // plops down, legs splayed like a dropped marionette
                    p.bodyY = -0.62f * b;
                    p.legL = p.legR = 0.95f * b;
                    p.armL = p.armR = 0.12f * b;
                    p.squash = 0.04f * b;
                    p.barY = -0.6f * b;
                    p.headRot = -5f * b;
                    break;
                case "QUIET": // a finger to his lips, shrinking
                    p.armRIn = 132f * b;
                    p.squash = 0.07f * b;
                    p.headRot = 9f * b;
                    p.headY = -0.06f * b;
                    p.barY = -0.15f * b;
                    break;
                case "STAY": // frozen stiff, trembling
                    p.squash = -0.02f * b;
                    p.shakeX = 0.012f * b * Mathf.Sin(t * 47f);
                    break;
                case "DANCE": // arms and legs alternate, hops, the bar swings
                    float ph = t * Mathf.PI * 2f * 1.6f;
                    float on = Plateau(u, 0.08f, 0.92f);
                    p.armL = (0.55f + 0.35f * Mathf.Sin(ph)) * on;
                    p.armR = (0.55f + 0.35f * Mathf.Sin(ph + Mathf.PI)) * on;
                    p.legL = 0.45f * Mathf.Max(0f, Mathf.Sin(ph)) * on;
                    p.legR = 0.45f * Mathf.Max(0f, Mathf.Sin(ph + Mathf.PI)) * on;
                    p.bodyY = 0.12f * Mathf.Abs(Mathf.Sin(ph)) * on;
                    p.bodyRot = 7f * Mathf.Sin(ph * 0.5f) * on;
                    p.barTilt = 9f * Mathf.Sin(ph * 0.5f) * on;
                    break;
                case "JUMP": // crouch, yanked up, legs tucked, land
                    if (u < 0.25f) { float c = Mathf.SmoothStep(0f, 1f, u / 0.25f); p.bodyY = -0.2f * c; p.squash = 0.1f * c; p.armL = p.armR = 0.1f * c; }
                    else if (u < 0.72f)
                    {
                        float a = (u - 0.25f) / 0.47f;
                        p.bodyY = Mathf.Sin(a * Mathf.PI) * 0.95f;
                        p.legL = p.legR = 0.6f * Mathf.Sin(a * Mathf.PI);
                        p.armL = p.armR = 0.9f * Mathf.Sin(a * Mathf.PI);
                        p.squash = -0.05f * Mathf.Sin(a * Mathf.PI);
                        p.barY = Mathf.Sin(a * Mathf.PI) * 0.95f;
                    }
                    else { float l = 1f - (u - 0.72f) / 0.28f; p.bodyY = -0.14f * l; p.squash = 0.08f * l; }
                    break;
                default: // any other word: a willing little hop
                    p.bodyY = 0.15f * Mathf.Sin(u * Mathf.PI);
                    p.armL = p.armR = 0.3f * Mathf.Sin(u * Mathf.PI);
                    break;
            }
            return p;
        }

        /// <summary>String anchor (0-3 limbs, 4 head): a drawn hand can take them onto its own bar.</summary>
        public Transform Anchor(int i) => anchors[i];

        /// <summary>Where string <paramref name="i"/> ties onto Edmund (wrist, knee, head).</summary>
        public Vector3 StringBottom(int i) => i < 4 ? tips[i].position : headTip.position;

        /// <summary>String <paramref name="i"/>'s object (inactive once it's gone).</summary>
        public Transform StringTransform(int i) => strings[i];

        /// <summary>The hand art carries its own control bar: hide ours (the anchors keep working).</summary>
        public void HideBarArt()
        {
            foreach (var r in barRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        /// <summary>A point along a story string (0 bronze, 1 silver, 2 gold): t = 0 at the puppet, 1 at the bar.</summary>
        public Vector3 StoryStringPoint(int index, float t)
        {
            int s = CutOrder[Mathf.Clamp(index, 0, CutOrder.Length - 1)];
            Vector3 low = s < 4 ? tips[s].position : headTip.position;
            return Vector3.Lerp(low, anchors[s].position, t);
        }

        void OnJudged(Judgement j)
        {
            if (j == Judgement.Perfect) bounce = 1f;
            else if (j == Judgement.Good) bounce = 0.5f;
            else slump = 1f;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            System.Array.Clear(pressed, 0, pressed.Length);
            var kb = Keyboard.current;
            if (kb != null)
                foreach (var key in KeyLayout.AllKeys)
                    if (kb[key].isPressed && KeyLayout.TryGetLimb(key, out var limb))
                        pressed[(int)limb]++;

            // Acting out a word: blends in and out quickly, and rules the pose meanwhile.
            float aw = 0f;
            var pose = new ActionPose();
            if (actionDur > 0f)
            {
                actionT += dt;
                if (actionT >= actionDur) actionDur = 0f;
                else
                {
                    aw = Mathf.Clamp01(Mathf.Min(actionT, actionDur - actionT) / 0.12f);
                    pose = EvalAction(actionT, actionT / actionDur);
                }
            }

            // Idle: fades in after a moment of standing still with no keys down.
            bool anyKey = pressed[0] + pressed[1] + pressed[2] + pressed[3] > 0 || aw > 0f;
            bool still = idleMotion && walk < 0.05f && !anyKey && !fullyFree;
            stillFor = still ? stillFor + dt : 0f;
            idleRaw = Mathf.MoveTowards(idleRaw, stillFor > idleDelay ? 1f : 0f, dt * (stillFor > idleDelay ? 0.8f : 4f));
            idle = Mathf.SmoothStep(0f, 1f, idleRaw);
            float it = Time.time + idleSeed;
            // A standing marionette: the puppeteer's hand drifts slowly and unevenly (noise, never a
            // visible loop); the body follows it late, rocking from the feet and shifting its weight;
            // the limbs and head follow the body later still. Slack strings let him sink, never rise.
            float hand = IdleNoise(it * 0.22f, 0f);          // where the hand is drifting (-1..1)
            float bodyShift = IdleNoise(it * 0.22f - 0.12f, 0f); // the body, a beat behind the hand
            float limbLag = IdleNoise(it * 0.22f - 0.28f, 0f);   // dangling limbs, behind the body
            float slack = Mathf.Clamp01(Mathf.PerlinNoise(it * 0.17f, 7.3f) * 1.4f - 0.2f); // 0 taut .. 1 slack
            // Now and then the hand twitches an arm string (legs stay planted).
            if (idle > 0.5f)
            {
                nextTug -= dt;
                if (nextTug <= 0f)
                {
                    nextTug = Random.Range(idleTugInterval.x, idleTugInterval.y);
                    tug[Random.Range(0, 2)] = 1f; // LeftArm or RightArm
                }
            }
            for (int i = 0; i < 4; i++) tug[i] = Mathf.MoveTowards(tug[i], 0f, dt * 2.2f);

            float k = 1f - Mathf.Exp(-response * dt);
            float danceBeat = clock != null && clock.IsRunning ? (float)clock.Beat : Time.time * 1.25f;
            walkPhase += dt * 9f * walk;
            for (int i = 0; i < 4; i++)
            {
                float target = pressed[i] == 0 ? 0f : Mathf.Clamp01(0.6f + 0.2f * (pressed[i] - 1));
                // Walking: the strings yank the legs up one after the other.
                if (walk > 0.01f && (i == (int)Limb.LeftLeg || i == (int)Limb.RightLeg))
                {
                    float step = Mathf.Sin(walkPhase + (i == (int)Limb.LeftLeg ? 0f : Mathf.PI));
                    target = Mathf.Max(target, walk * Mathf.Max(0f, step) * 0.6f);
                }
                // A freed limb ignores the keys and dances to the beat on its own.
                if (freeLimb[i]) target = 0.35f + 0.3f * Mathf.Sin(danceBeat * Mathf.PI + i * 1.7f);
                // Idle tug: a small lift of an arm that drops back (sin bump over the tug's life).
                else target = Mathf.Max(target, idle * Mathf.Sin(tug[i] * Mathf.PI) * 0.07f);
                if (aw > 0f)
                {
                    float act = i switch { 0 => pose.armL, 1 => pose.armR, 2 => pose.legL, _ => pose.legR };
                    target = Mathf.Lerp(target, act, aw);
                }
                amount[i] = Mathf.Lerp(amount[i], target, aw > 0f ? 1f - Mathf.Exp(-response * 1.6f * dt) : k);

                bool isLeft = i == (int)Limb.LeftArm || i == (int)Limb.LeftLeg;
                bool isArm = i == (int)Limb.LeftArm || i == (int)Limb.RightArm;
                float angle = (isArm ? armRaiseAngle : legRaiseAngle) * amount[i] * (isLeft ? -1f : 1f);
                // Idle: arms hang with gravity (they undo most of the body's tilt) and swing a little
                // behind it; legs stay under him, and the leg he isn't leaning on relaxes outward.
                if (isArm)
                    angle += idle * (-bodyShift * idleSway + idleArmSwing * 0.5f * (limbLag - bodyShift)
                                     + 0.6f * Mathf.Sin(it * 0.7f + i * 1.9f));
                else
                {
                    float unweighted = isLeft ? Mathf.Max(0f, -bodyShift) : Mathf.Max(0f, bodyShift);
                    angle += idle * (-bodyShift * idleSway + unweighted * idleLegSwing * (isLeft ? -1f : 1f)); // feet stay flat
                }
                if (i == (int)Limb.RightArm) angle -= aw * pose.armRIn; // inward = toward his face
                pivots[i].localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            // Beat bob: sharp drop on each beat, eases back.
            float bob = 0f;
            if (clock != null && clock.IsRunning && clock.SongTime > 0)
            {
                float frac = Mathf.Repeat((float)clock.Beat, 1f);
                bob = Mathf.Pow(1f - frac, 3f) * 0.08f;
            }

            bounce = Mathf.MoveTowards(bounce, 0f, dt * 4f);
            slump = Mathf.MoveTowards(slump, 0f, dt * 2.5f);

            float hop = walk * Mathf.Abs(Mathf.Sin(walkPhase)) * 0.18f;
            // Idle: he stands on the floor, so he rocks from his feet (rotation about the body origin)
            // with a small sideways weight shift, sinks a little as the strings slacken, and breathes as
            // a tiny chest scale. Nothing here lifts him off the ground.
            float settle = idle * idleSettle * (0.35f + 0.65f * slack);
            float breath = idle * Mathf.Sin(it * 1.4f) * 0.006f;
            float idleTilt = idle * idleSway * bodyShift;
            // Actions still swing around the neck (the head string), as before.
            var hang = new Vector3(0f, headBase.y, 0f);
            var actRot = Quaternion.Euler(0f, 0f, aw * pose.bodyRot);
            body.localRotation = Quaternion.Euler(0f, 0f, idleTilt) * actRot;
            body.localPosition = new Vector3(aw * pose.shakeX - idle * 0.03f * bodyShift, bob + hop + bounce * 0.25f - slump * 0.3f - settle + aw * pose.bodyY, 0f) + (hang - actRot * hang);
            body.localScale = new Vector3(1f + aw * pose.squash * 0.3f, 1f - aw * pose.squash + breath, 1f); // squash from the feet
            // Flat sprites tilt on Z; the 3D placeholder nods on X. Idle: the head lags the body and lolls a little.
            float loll = idle * (-(bodyShift - limbLag) * 2.5f + 1.2f * IdleNoise(it * 0.15f, 3.1f) + slack * 1f) + aw * pose.headRot;
            head.localRotation = spriteMode ? Quaternion.Euler(0f, 0f, -slump * 14f + loll) : Quaternion.Euler(slump * 30f, 0f, loll);
            head.localPosition = headBase + new Vector3(0f, aw * pose.headY, 0f);

            float tilt = ((amount[1] + amount[3]) - (amount[0] + amount[2])) * 6f + idle * 2f * hand + aw * pose.barTilt;
            barRoot.localRotation = Quaternion.Euler(0f, barSpin, tilt);
            // The control bar flies away - and stops well out of sight (it used to grow without end and
            // reach Infinity, which broke the strings and spammed "Invalid worldAABB" in the finale).
            if (fullyFree) barLift = Mathf.Min(barLift + dt * (1.5f + barLift * 2f), 30f);
            barRoot.localPosition = new Vector3(idle * 0.07f * hand, 6.5f + bob * 0.5f + bounce * 0.15f + barLift - settle * 0.6f + aw * pose.barY, 0f);
        }

        /// <summary>Smooth, never-repeating drift in about -1..1 (Perlin, recentred and stretched).</summary>
        float IdleNoise(float t, float lane) =>
            Mathf.Clamp((Mathf.PerlinNoise(t, idleSeed * 0.37f + lane) - 0.5f) * 2.6f, -1f, 1f);

        void LateUpdate()
        {
            for (int i = 0; i < 4; i++) Stretch(strings[i], anchors[i].position, tips[i].position);
            Stretch(strings[4], anchors[4].position, headTip.position);
        }

        void Stretch(Transform s, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            s.position = (a + b) * 0.5f;
            s.rotation = Quaternion.FromToRotation(Vector3.up, d);
            // Sprite strings are a 1-unit square; the 3D cylinder is 2 units tall.
            if (spriteMode && ropeRenderers != null)
            {
                // Tiled rope: uniform scale keeps the twist pattern in proportion; the size sets the length.
                int i = System.Array.IndexOf(strings, s);
                var sr = ropeRenderers[i];
                float scale = s.localScale.x;
                sr.size = new Vector2(sr.size.x, d.magnitude / Mathf.Max(0.0001f, transform.lossyScale.y * scale));
                return;
            }
            float length = spriteMode ? d.magnitude / Mathf.Max(0.0001f, transform.lossyScale.y) : d.magnitude * 0.5f;
            s.localScale = new Vector3(s.localScale.x, length, s.localScale.z);
        }

        // ---------- Construction ----------

        bool spriteMode;
        SpriteRenderer[] ropeRenderers;
        SpriteRenderer headRenderer;
        Transform headSpriteTransform;

        void Build()
        {
            if (art != null && art.IsSet) BuildSprites();
            else BuildPrimitives();
        }

        /// <summary>Swap Edmund's expression (any sprite from art.expressions).</summary>
        public void SetFace(Sprite face)
        {
            if (!spriteMode || face == null) return;
            headRenderer.sprite = face;
            PlaceOnJoint(headSpriteTransform, face, art.faceNeck, face.rect.width / art.headWidth);
        }

        /// <summary>Swap expression by name, e.g. "Face_Happy" or "Happy".</summary>
        public void SetFace(string name)
        {
            if (art?.expressions == null) return;
            foreach (var f in art.expressions)
                if (f != null && (f.name == name || f.name == "Face_" + name)) { SetFace(f); return; }
        }

        // ---------- 2D sprite Edmund ----------

        // Layout in body space (world units before the puppet's own scale). Matches the primitive rig's joints.
        const float HipY = 1.5f;

        void BuildSprites()
        {
            spriteMode = true;
            float ppu = art.bodyPixelsPerUnit;
            body = Empty("Body", transform, Vector3.zero);

            // Sorting: legs 10 < torso 11 < head 12 (over the chest) < arms 13 < story strings 14 < bar 15.
            float torsoHeight = art.torso.rect.height / ppu;
            float torsoTop = HipY + torsoHeight;
            var torso = Empty("Torso", body, new Vector3(0f, HipY + torsoHeight * 0.5f, 0f));
            AddSprite(torso, art.torso, 11, Vector2.one * 0.5f, ppu);

            head = Empty("HeadPivot", body, new Vector3(0f, torsoTop - 0.12f, 0f));
            headSpriteTransform = AddSprite(head, art.face, 12, art.faceNeck, art.face.rect.width / art.headWidth);
            headRenderer = headSpriteTransform.GetComponent<SpriteRenderer>();
            headTip = Empty("HeadTip", head, new Vector3(0f, art.headWidth * 0.8f, 0f)); // tucked into the hair

            var limbSprites = new[] { art.armLeft, art.armRight, art.legLeft, art.legRight };
            var joints = new[] { art.armLeftJoint, art.armRightJoint, art.legLeftJoint, art.legRightJoint };
            for (int i = 0; i < 4; i++)
            {
                var limb = (Limb)i;
                bool isLeft = limb == Limb.LeftArm || limb == Limb.LeftLeg;
                bool isArm = limb == Limb.LeftArm || limb == Limb.RightArm;
                float side = isLeft ? -1f : 1f;
                var pos = isArm ? new Vector3(0.3f * side, torsoTop - 0.17f, 0f) : new Vector3(0.19f * side, HipY + 0.12f, 0f);
                pivots[i] = Empty(limb.ToString(), body, pos);
                AddSprite(pivots[i], limbSprites[i], isArm ? 13 : 10, joints[i], ppu);
                float length = limbSprites[i].rect.height * (1f - joints[i].y) / ppu;
                // Arm strings hold the wrists, leg strings hold the knees (like a real marionette).
                tips[i] = Empty(isArm ? "Hand" : "Knee", pivots[i], new Vector3(0f, isArm ? -length * 0.86f : -length * 0.48f, 0f));
            }

            barRoot = Empty("ControlBar", transform, new Vector3(0, 6.5f, 0));
            float barH = 0.94f;
            if (art.controlBar != null)
            {
                AddSprite(barRoot, art.controlBar, 15, Vector2.one * 0.5f, art.controlBar.rect.width / art.barWidth);
                barH = art.controlBar.rect.height / (art.controlBar.rect.width / art.barWidth);
            }
            // Anchors on the bar's hanging rings (measured on the bar art).
            float W = art.barWidth;
            anchors[(int)Limb.LeftArm] = Empty("A_LeftArm", barRoot, new Vector3((0.105f - 0.5f) * W, (0.5f - 0.71f) * barH, 0));
            anchors[(int)Limb.LeftLeg] = Empty("A_LeftLeg", barRoot, new Vector3((0.306f - 0.5f) * W, (0.5f - 0.71f) * barH, 0));
            anchors[4] = Empty("A_Head", barRoot, new Vector3((0.497f - 0.5f) * W, (0.5f - 0.94f) * barH, 0));
            anchors[(int)Limb.RightLeg] = Empty("A_RightLeg", barRoot, new Vector3((0.692f - 0.5f) * W, (0.5f - 0.71f) * barH, 0));
            anchors[(int)Limb.RightArm] = Empty("A_RightArm", barRoot, new Vector3((0.889f - 0.5f) * W, (0.5f - 0.71f) * barH, 0));

            var white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            if (art.rope != null) ropeRenderers = new SpriteRenderer[5];
            for (int i = 0; i < 5; i++)
            {
                int story = System.Array.IndexOf(CutOrder, i);
                var go = new GameObject("String");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 14;
                if (art.rope != null)
                {
                    // Twisted ink rope, tinted bronze / silver / gold for the story strings.
                    sr.sprite = art.rope;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.tileMode = SpriteTileMode.Continuous;
                    float natural = art.rope.rect.width / art.rope.pixelsPerUnit;
                    sr.size = new Vector2(natural, 1f);
                    float w = story >= 0 ? art.storyRopeWidth : art.ropeWidth;
                    go.transform.localScale = Vector3.one * (w / natural);
                    sr.color = story >= 0 ? CutColors[story] : new Color(0.9f, 0.85f, 0.76f);
                    // Plain knee ropes pass behind Edmund so they don't cross his face; story ropes stay in front.
                    sr.sortingOrder = story >= 0 ? 14 : 9;
                    ropeRenderers[i] = sr;
                }
                else
                {
                    sr.sprite = white;
                    sr.color = story >= 0 ? CutColors[story] : new Color(0.92f, 0.88f, 0.78f, 0.85f);
                    float w = story >= 0 ? 0.045f : 0.025f; // story strings are thicker
                    go.transform.localScale = new Vector3(w, 1f, 1f);
                }
                strings[i] = go.transform;
            }
        }

        Transform AddSprite(Transform joint, Sprite sprite, int order, Vector2 jointNormalized, float pixelsPerUnit)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(joint, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            PlaceOnJoint(go.transform, sprite, jointNormalized, pixelsPerUnit);
            return go.transform;
        }

        /// <summary>Scale the sprite to pixelsPerUnit and offset it so its joint pixel sits on the parent's origin.</summary>
        static void PlaceOnJoint(Transform t, Sprite sprite, Vector2 jointNormalized, float pixelsPerUnit)
        {
            t.localScale = Vector3.one * (sprite.pixelsPerUnit / pixelsPerUnit);
            var size = sprite.rect.size;
            var jointPx = new Vector2(jointNormalized.x * size.x, (1f - jointNormalized.y) * size.y);
            t.localPosition = (Vector3)((sprite.pivot - jointPx) / pixelsPerUnit);
        }

        // ---------- primitive placeholder (Efe's original) ----------

        void BuildPrimitives()
        {
            body = Empty("Body", transform, Vector3.zero);
            Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 2.3f, 0), new Vector3(0.9f, 0.75f, 0.55f), Wood);
            head = Empty("HeadPivot", body, new Vector3(0, 3.1f, 0));
            Prim(PrimitiveType.Sphere, "Head", head, new Vector3(0, 0.45f, 0), Vector3.one * 0.75f, Wood);
            headTip = Empty("HeadTip", head, new Vector3(0, 0.85f, 0));

            for (int i = 0; i < 4; i++)
            {
                var limb = (Limb)i;
                bool isLeft = limb == Limb.LeftArm || limb == Limb.LeftLeg;
                bool isArm = limb == Limb.LeftArm || limb == Limb.RightArm;
                float side = isLeft ? -1f : 1f;
                Color c = Color.Lerp(Wood, KeyLayout.LimbColor(limb), 0.55f);

                if (isArm)
                {
                    pivots[i] = Empty(limb.ToString(), body, new Vector3(0.6f * side, 2.9f, 0));
                    Prim(PrimitiveType.Cube, "Arm", pivots[i], new Vector3(0, -0.6f, 0), new Vector3(0.22f, 1.2f, 0.22f), c);
                    tips[i] = Prim(PrimitiveType.Sphere, "Hand", pivots[i], new Vector3(0, -1.25f, 0), Vector3.one * 0.3f, Wood);
                }
                else
                {
                    pivots[i] = Empty(limb.ToString(), body, new Vector3(0.25f * side, 1.55f, 0));
                    Prim(PrimitiveType.Cube, "Leg", pivots[i], new Vector3(0, -0.75f, 0), new Vector3(0.28f, 1.5f, 0.28f), c);
                    Prim(PrimitiveType.Cube, "Foot", pivots[i], new Vector3(0, -1.45f, 0.12f), new Vector3(0.32f, 0.15f, 0.5f), Wood);
                    tips[i] = Empty("FootTip", pivots[i], new Vector3(0, -1.45f, 0.3f));
                }
            }

            barRoot = Empty("ControlBar", transform, new Vector3(0, 6.5f, 0));
            Prim(PrimitiveType.Cube, "Bar", barRoot, Vector3.zero, new Vector3(3.2f, 0.12f, 0.2f), new Color(0.45f, 0.3f, 0.2f));
            Prim(PrimitiveType.Cube, "CrossBar", barRoot, new Vector3(0, 0, 0.3f), new Vector3(1.4f, 0.1f, 0.15f), new Color(0.45f, 0.3f, 0.2f));
            anchors[(int)Limb.LeftArm] = Empty("A_LeftArm", barRoot, new Vector3(-1.5f, 0, 0));
            anchors[(int)Limb.RightArm] = Empty("A_RightArm", barRoot, new Vector3(1.5f, 0, 0));
            anchors[(int)Limb.LeftLeg] = Empty("A_LeftLeg", barRoot, new Vector3(-0.6f, 0, 0.35f));
            anchors[(int)Limb.RightLeg] = Empty("A_RightLeg", barRoot, new Vector3(0.6f, 0, 0.35f));
            anchors[4] = Empty("A_Head", barRoot, Vector3.zero);

            for (int i = 0; i < 5; i++)
            {
                int story = System.Array.IndexOf(CutOrder, i);
                strings[i] = Prim(PrimitiveType.Cylinder, "String", transform, Vector3.zero, Vector3.one,
                    story >= 0 ? CutColors[story] : StringColor);
                float w = story >= 0 ? 0.05f : 0.025f; // story strings are thicker
                strings[i].localScale = new Vector3(w, 1f, w);
            }
        }

        static Transform Empty(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localScale = scale;
            go.GetComponent<Renderer>().material.color = color;
            return t;
        }
    }
}

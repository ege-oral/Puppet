using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// The marionette. Plays command actions (WAVE, JUMP, BOW...) as procedural poses on a rig of
    /// UI parts, hangs it from a control bar with strings, and floats on a spring so it feels loose.
    /// Swap the placeholder Image sprites for real art; the motion code stays the same.
    /// </summary>
    public class PuppetController : MonoBehaviour
    {
        [Header("Rig (each part rotates around its pivot)")]
        [SerializeField] RectTransform root;      // hips
        [SerializeField] RectTransform torso;     // pivot at bottom
        [SerializeField] RectTransform head;      // pivot at neck (bottom)
        [SerializeField] RectTransform armLeft;   // pivot at shoulder (top)
        [SerializeField] RectTransform armRight;
        [SerializeField] RectTransform legLeft;   // pivot at hip (top)
        [SerializeField] RectTransform legRight;
        [SerializeField] RectTransform controlBar;
        [SerializeField] RectTransform stringsLayer;

        [Header("Strings")]
        [SerializeField] Color stringColor = new Color(0.85f, 0.8f, 0.7f, 0.8f);
        [SerializeField] Color stringPulledColor = new Color(0.88f, 0.27f, 0.17f, 1f);
        [SerializeField] float stringWidth = 3f;

        [Header("Feel")]
        [Tooltip("Higher = snappier, lower = floppier.")]
        [SerializeField] float springiness = 12f;

        public static readonly string[] Commands = { "WAVE", "JUMP", "BOW", "SPIN", "KICK", "DANCE", "CLAP", "NOD" };

        struct Pose
        {
            public float x, y, tilt, facing, headDrop;
            public float head, armL, armR, legL, legR;
            public float barY, barTilt;

            public static Pose Lerp(Pose a, Pose b, float t) => new Pose
            {
                x = Mathf.Lerp(a.x, b.x, t), y = Mathf.Lerp(a.y, b.y, t), tilt = Mathf.Lerp(a.tilt, b.tilt, t),
                facing = Mathf.Lerp(a.facing, b.facing, t), headDrop = Mathf.Lerp(a.headDrop, b.headDrop, t),
                head = Mathf.Lerp(a.head, b.head, t), armL = Mathf.Lerp(a.armL, b.armL, t),
                armR = Mathf.Lerp(a.armR, b.armR, t), legL = Mathf.Lerp(a.legL, b.legL, t),
                legR = Mathf.Lerp(a.legR, b.legR, t), barY = Mathf.Lerp(a.barY, b.barY, t),
                barTilt = Mathf.Lerp(a.barTilt, b.barTilt, t),
            };
        }

        delegate Pose ActionFn(float t, float n, Pose idle);

        class Action
        {
            public float duration;
            public ActionFn pose;
        }

        Dictionary<string, Action> actions;
        Action current;
        float actionTime;
        float jerkUntil;
        Pose shown;
        bool hasShown;

        Vector2 rootHome, barHome, headHome;
        readonly List<(Image line, RectTransform from, Vector2 fromLocal, RectTransform to, Vector2 toLocal)> strings = new();

        /// <summary>True while an action is playing.</summary>
        public bool Busy => current != null;

        void Awake()
        {
            rootHome = root.anchoredPosition;
            barHome = controlBar.anchoredPosition;
            headHome = head.anchoredPosition;
            BuildActions();
            BuildStrings();
        }

        /// <summary>Play a command. Returns how long it takes (seconds).</summary>
        public float Play(string command)
        {
            if (!actions.TryGetValue(command.ToUpperInvariant(), out var action)) action = actions["DANCE"];
            current = action;
            actionTime = 0f;
            return action.duration;
        }

        /// <summary>Puppet goes limp (timer ran out). Returns duration.</summary>
        public float Flop() => Play("_FLOP");

        /// <summary>Clumsy twitch (wrong letter).</summary>
        public void Jerk() => jerkUntil = Time.time + 0.35f;

        void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;
            Pose idle = Idle(time);
            Pose target = idle;
            float pull = 0f;

            if (current != null)
            {
                actionTime += dt;
                float n = Mathf.Clamp01(actionTime / current.duration);
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(n / 0.12f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - n) / 0.15f));
                target = Pose.Lerp(idle, current.pose(actionTime, n, idle), w);
                pull = w;
                if (n >= 1f) current = null;
            }

            if (time < jerkUntil)
            {
                float j = (jerkUntil - time) / 0.35f;
                target.armL += Random.Range(-40f, 40f) * j;
                target.armR += Random.Range(-40f, 40f) * j;
                target.head += Random.Range(-20f, 20f) * j;
                target.tilt += Random.Range(-8f, 8f) * j;
                target.barTilt += Random.Range(-10f, 10f) * j;
                pull = Mathf.Max(pull, j);
            }

            shown = hasShown ? Pose.Lerp(shown, target, 1f - Mathf.Exp(-springiness * dt)) : target;
            hasShown = true;
            Apply(shown);
            UpdateStrings(pull);
        }

        void Apply(Pose p)
        {
            root.anchoredPosition = rootHome + new Vector2(p.x, p.y);
            root.localRotation = Quaternion.Euler(0f, 0f, p.tilt);
            root.localScale = new Vector3(Mathf.Abs(p.facing) < 0.08f ? 0.08f * Mathf.Sign(p.facing + 0.0001f) : p.facing, 1f, 1f);
            head.anchoredPosition = headHome + new Vector2(0f, -p.headDrop);
            head.localRotation = Quaternion.Euler(0f, 0f, p.head);
            armLeft.localRotation = Quaternion.Euler(0f, 0f, p.armL);
            armRight.localRotation = Quaternion.Euler(0f, 0f, p.armR);
            legLeft.localRotation = Quaternion.Euler(0f, 0f, p.legL);
            legRight.localRotation = Quaternion.Euler(0f, 0f, p.legR);
            controlBar.anchoredPosition = barHome + new Vector2(p.x, p.y + p.barY);
            controlBar.localRotation = Quaternion.Euler(0f, 0f, p.barTilt);
        }

        // ---------- poses ----------
        // Angles: arms/legs hang straight down at 0. Left limbs go OUT with negative angles, right limbs with positive.

        static Pose Idle(float t) => new Pose
        {
            y = Mathf.Sin(t * 2.2f) * 5f,
            tilt = Mathf.Sin(t * 1.1f) * 2.5f,
            facing = 1f,
            head = Mathf.Sin(t * 0.9f) * 5f,
            armL = -8f + Mathf.Sin(t * 1.7f) * 5f,
            armR = 8f + Mathf.Sin(t * 1.5f + 1f) * 5f,
            legL = Mathf.Sin(t * 1.3f) * 3f,
            legR = Mathf.Sin(t * 1.3f + 2f) * 3f,
            barTilt = Mathf.Sin(t * 1.1f) * 3f,
        };

        void BuildActions()
        {
            actions = new Dictionary<string, Action>
            {
                ["WAVE"] = new Action { duration = 2.0f, pose = (t, n, p) => { p.armR = 145f + Mathf.Sin(t * 12f) * 25f; p.head = 8f; p.barTilt = 10f; return p; } },
                ["JUMP"] = new Action { duration = 1.2f, pose = (t, n, p) =>
                {
                    float s = Mathf.Sin(Mathf.PI * n);
                    p.y = s * 190f; p.armL = -130f * s; p.armR = 130f * s; p.legL = 25f * s; p.legR = -25f * s; p.barY = -20f * s;
                    return p;
                } },
                ["BOW"] = new Action { duration = 1.8f, pose = (t, n, p) =>
                {
                    float s = Mathf.Sin(Mathf.PI * n);
                    p.headDrop = 45f * s; p.head = 0f; p.y = -45f * s; p.armL = 35f * s; p.armR = -35f * s; p.barY = -30f * s; p.barTilt = 0f;
                    return p;
                } },
                ["SPIN"] = new Action { duration = 1.3f, pose = (t, n, p) =>
                {
                    float s = Mathf.Sin(Mathf.PI * n);
                    p.facing = Mathf.Cos(2f * Mathf.PI * n); p.armL = -85f * s; p.armR = 85f * s; p.y = 50f * s;
                    return p;
                } },
                ["KICK"] = new Action { duration = 1.2f, pose = (t, n, p) =>
                {
                    float s = Mathf.Sin(Mathf.PI * n);
                    p.legR = 90f * s; p.armL = -75f * s; p.armR = 30f * s; p.tilt = -10f * s; p.barTilt = -12f * s;
                    return p;
                } },
                ["DANCE"] = new Action { duration = 2.4f, pose = (t, n, p) =>
                {
                    float a = Mathf.Sin(t * 8f);
                    p.armL = -70f - 50f * a; p.armR = 70f - 50f * a; p.legL = -20f * a; p.legR = -20f * a;
                    p.tilt = 10f * Mathf.Sin(t * 4f); p.y = Mathf.Abs(a) * 35f; p.head = 12f * a; p.barTilt = 12f * Mathf.Sin(t * 4f);
                    return p;
                } },
                ["CLAP"] = new Action { duration = 1.6f, pose = (t, n, p) =>
                {
                    float c = 0.5f + 0.5f * Mathf.Sin(t * 16f);
                    p.armL = 25f + 25f * c; p.armR = -25f - 25f * c; p.head = 6f * Mathf.Sin(t * 8f);
                    return p;
                } },
                ["NOD"] = new Action { duration = 1.4f, pose = (t, n, p) => { p.headDrop = 18f * Mathf.Abs(Mathf.Sin(t * 9f)); p.head = 0f; return p; } },
                ["_FLOP"] = new Action { duration = 1.5f, pose = (t, n, p) =>
                {
                    p.head = 28f; p.headDrop = 22f; p.armL = 14f; p.armR = -12f; p.y = -70f; p.tilt = -12f;
                    p.legL = 12f; p.legR = -6f; p.barTilt = -18f; p.barY = 30f;
                    return p;
                } },
            };
        }

        // ---------- strings ----------

        void BuildStrings()
        {
            float bw = controlBar.rect.width;
            AddString(new Vector2(-bw * 0.45f, 0f), armLeft, new Vector2(0f, -armLeft.rect.height));
            AddString(Vector2.zero, head, new Vector2(0f, head.rect.height));
            AddString(new Vector2(bw * 0.45f, 0f), armRight, new Vector2(0f, -armRight.rect.height));
            AddString(new Vector2(-bw * 0.25f, 0f), legLeft, new Vector2(0f, -legLeft.rect.height * 0.5f));
            AddString(new Vector2(bw * 0.25f, 0f), legRight, new Vector2(0f, -legRight.rect.height * 0.5f));
        }

        void AddString(Vector2 barLocal, RectTransform to, Vector2 toLocal)
        {
            var line = new GameObject("String", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            line.raycastTarget = false;
            var rt = line.rectTransform;
            rt.SetParent(stringsLayer, false);
            rt.pivot = new Vector2(0.5f, 0f);
            strings.Add((line, controlBar, barLocal, to, toLocal));
        }

        void UpdateStrings(float pull)
        {
            Color color = Color.Lerp(stringColor, stringPulledColor, pull);
            foreach (var s in strings)
            {
                Vector2 a = stringsLayer.InverseTransformPoint(s.from.TransformPoint(s.fromLocal));
                Vector2 b = stringsLayer.InverseTransformPoint(s.to.TransformPoint(s.toLocal));
                Vector2 d = a - b;
                var rt = s.line.rectTransform;
                rt.anchoredPosition = b;
                rt.sizeDelta = new Vector2(stringWidth, d.magnitude);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                s.line.color = color;
            }
        }

#if UNITY_EDITOR
        public void EditorSetRig(RectTransform root, RectTransform torso, RectTransform head, RectTransform armLeft,
            RectTransform armRight, RectTransform legLeft, RectTransform legRight, RectTransform controlBar, RectTransform stringsLayer)
        {
            this.root = root; this.torso = torso; this.head = head; this.armLeft = armLeft; this.armRight = armRight;
            this.legLeft = legLeft; this.legRight = legRight; this.controlBar = controlBar; this.stringsLayer = stringsLayer;
        }
#endif
    }
}

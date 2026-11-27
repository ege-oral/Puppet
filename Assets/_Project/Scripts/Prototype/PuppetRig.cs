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

        [Header("Pose")]
        public float armRaiseAngle = 140f;
        public float legRaiseAngle = 60f;
        public float response = 14f;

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

        void Awake() => Build();

        // The three story strings: bronze (left arm), silver (right arm), gold (head).
        static readonly int[] CutOrder = { (int)Limb.LeftArm, (int)Limb.RightArm, 4 };
        static readonly Color[] CutColors =
        {
            new(0.8f, 0.5f, 0.25f), new(0.8f, 0.83f, 0.88f), new(1f, 0.8f, 0.3f),
        };

        readonly bool[] freeLimb = new bool[4];
        bool fullyFree;
        float barLift;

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

            float k = 1f - Mathf.Exp(-response * dt);
            float danceBeat = clock != null && clock.IsRunning ? (float)clock.Beat : Time.time * 1.25f;
            for (int i = 0; i < 4; i++)
            {
                float target = pressed[i] == 0 ? 0f : Mathf.Clamp01(0.6f + 0.2f * (pressed[i] - 1));
                // A freed limb ignores the keys and dances to the beat on its own.
                if (freeLimb[i]) target = 0.35f + 0.3f * Mathf.Sin(danceBeat * Mathf.PI + i * 1.7f);
                amount[i] = Mathf.Lerp(amount[i], target, k);

                bool isLeft = i == (int)Limb.LeftArm || i == (int)Limb.LeftLeg;
                bool isArm = i == (int)Limb.LeftArm || i == (int)Limb.RightArm;
                float angle = (isArm ? armRaiseAngle : legRaiseAngle) * amount[i] * (isLeft ? -1f : 1f);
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

            body.localPosition = new Vector3(0f, bob + bounce * 0.25f - slump * 0.3f, 0f);
            head.localRotation = Quaternion.Euler(slump * 30f, 0f, 0f);

            float tilt = ((amount[1] + amount[3]) - (amount[0] + amount[2])) * 6f;
            barRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            if (fullyFree) barLift += dt * (1.5f + barLift * 2f); // the control bar flies away
            barRoot.localPosition = new Vector3(0f, 6.5f + bob * 0.5f + bounce * 0.15f + barLift, 0f);
        }

        void LateUpdate()
        {
            for (int i = 0; i < 4; i++) Stretch(strings[i], anchors[i].position, tips[i].position);
            Stretch(strings[4], anchors[4].position, headTip.position);
        }

        static void Stretch(Transform s, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            s.position = (a + b) * 0.5f;
            s.rotation = Quaternion.FromToRotation(Vector3.up, d);
            s.localScale = new Vector3(s.localScale.x, d.magnitude * 0.5f, s.localScale.z);
        }

        // ---------- Construction ----------

        void Build()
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

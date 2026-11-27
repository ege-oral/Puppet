using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    public enum StationKind { Shower, Coffee, Breakfast, Accordion }

    /// <summary>
    /// A morning-routine task in the apartment. Walk up to it and its balloon sequence starts
    /// (no text, no "press E"). Builds its own placeholder prop (InkArt) and reacts to the task:
    /// water while holding, steam, boil-over, burnt pan, dust coming off the accordion...
    /// </summary>
    public class Station : MonoBehaviour
    {
        public StationKind kind;
        public TaskSpec task = new();
        [Tooltip("Edmund stands here (local x offset) while doing the task.")]
        public float standOffset = 0f;
        [Tooltip("How close Edmund must get for the task to start.")]
        public float triggerRange = 1.2f;
        [Tooltip("Edmund's face once this is done (art.expressions name).")]
        public string faceOnDone = "Happy";

        public bool Done { get; private set; }
        public bool Active { get; private set; }
        public float StandX => transform.position.x + standOffset;
        /// <summary>The accordion body, so the apartment can hand it to Edmund.</summary>
        public Transform Prop { get; private set; }

        SpriteRenderer glow;
        float highlight;
        BalloonGame game;

        // Effects
        readonly List<Transform> particles = new();
        readonly List<Vector3> velocities = new();
        Transform result;          // what appears on success (cup, plate...)
        Transform dust;            // accordion dust layer
        SpriteRenderer flame;      // stove flame
        float emitTimer;
        float boilOver;            // >0 while the pot is boiling over / pan is smoking

        void Awake()
        {
            glow = InkArt.Add("Glow", transform, InkArt.Glow(), new Vector3(0f, 1.4f, 0.2f), -5, new Color(1f, 0.85f, 0.55f, 0f));
            glow.transform.localScale = Vector3.one * 5f;
            BuildProp();
        }

        public void Bind(BalloonGame g) => game = g;

        /// <summary>Glow + wobble when Edmund comes close and it's still to do.</summary>
        public void SetHighlight(bool on) => highlight = on && !Done ? 1f : 0f;

        public void Begin()
        {
            Active = true;
            highlight = 0f;
        }

        public void Fail()
        {
            boilOver = 1f;
            ScreenShake.Add(0.3f);
        }

        public void Succeed()
        {
            Active = false;
            Done = true;
            if (result != null) result.gameObject.SetActive(true);
            if (dust != null) dust.gameObject.SetActive(false);
            if (flame != null) flame.enabled = false;
        }

        int HeldCount()
        {
            if (game == null || !Active) return 0;
            int n = 0;
            foreach (var b in game.Balloons) if (b.state == BalloonState.Held) n++;
            return n;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Highlight: soft pulsing glow behind the prop.
            var gc = glow.color;
            float target = highlight * (0.35f + 0.15f * Mathf.Sin(Time.time * 4f));
            gc.a = Mathf.MoveTowards(gc.a, target, dt * 2f);
            glow.color = gc;
            if (Prop != null)
            {
                float wob = highlight > 0f ? Mathf.Sin(Time.time * 6f) * 2f : 0f;
                Prop.localRotation = Quaternion.Euler(0f, 0f, wob);
            }

            int held = HeldCount();
            boilOver = Mathf.MoveTowards(boilOver, 0f, dt * 0.8f);

            switch (kind)
            {
                case StationKind.Shower:
                    // Water runs while you hold the taps.
                    Emit(held > 0 ? 40f * held : 0f, new Vector3(0f, 3.05f, 0f), new Vector2(0.5f, 0.1f),
                         new Vector3(0f, -6f, 0f), InkArt.Water, 0.09f, 0.5f, order: 16); // falls in front of Edmund
                    break;
                case StationKind.Coffee:
                    // Steam builds while brewing; brown splash when it boils over.
                    Emit(Active ? 3f + 4f * held : (Done ? 1.5f : 0f), new Vector3(0f, 1.95f, 0f), new Vector2(0.1f, 0f),
                         new Vector3(0f, 0.9f, 0f), new Color(0.95f, 0.92f, 0.86f, 0.6f), 0.16f, 1.6f);
                    if (boilOver > 0.6f)
                        Emit(60f, new Vector3(0f, 1.8f, 0f), new Vector2(0.15f, 0f), new Vector3(0f, 2.5f, 0f),
                             new Color(0.35f, 0.2f, 0.1f), 0.12f, 0.6f, gravity: true);
                    break;
                case StationKind.Breakfast:
                    if (flame != null)
                    {
                        flame.enabled = Active || boilOver > 0f;
                        flame.transform.localScale = new Vector3(1f, 0.8f + 0.25f * Mathf.Sin(Time.time * 23f), 1f);
                    }
                    // Burnt: black smoke.
                    if (boilOver > 0.2f)
                        Emit(25f, new Vector3(0f, 1.55f, 0f), new Vector2(0.3f, 0f), new Vector3(0f, 1.4f, 0f),
                             new Color(0.12f, 0.1f, 0.1f, 0.8f), 0.25f, 1.4f);
                    break;
                case StationKind.Accordion:
                    // Each held letter wipes a bit more dust off.
                    if (dust != null && Active)
                    {
                        float clean = game != null && game.Balloons.Count > 0 ? held / (float)game.Balloons.Count : 0f;
                        foreach (Transform d in dust)
                            d.gameObject.SetActive(d.GetSiblingIndex() >= Mathf.RoundToInt(clean * dust.childCount));
                    }
                    if (Done && Prop != null && emitTimer < 2f)
                    {
                        emitTimer += dt;
                        Emit(12f, new Vector3(0f, 1.2f, 0f), new Vector2(0.6f, 0.3f), new Vector3(0f, 0.6f, 0f),
                             InkArt.Brass, 0.08f, 0.7f);
                    }
                    break;
            }

            TickParticles(dt);
        }

        // ---------- Tiny particle helper (sprites, works everywhere incl. WebGL) ----------

        float emitAccumulator;

        void Emit(float perSecond, Vector3 at, Vector2 spread, Vector3 velocity, Color color, float size, float life,
                  bool gravity = false, int order = 6)
        {
            emitAccumulator += perSecond * Time.deltaTime;
            while (emitAccumulator >= 1f)
            {
                emitAccumulator -= 1f;
                var p = InkArt.Add("P", transform, InkArt.Blob(size, size, color, 0f),
                    at + new Vector3(Random.Range(-spread.x, spread.x), Random.Range(-spread.y, spread.y), -0.3f), order);
                p.color = color;
                particles.Add(p.transform);
                velocities.Add(velocity + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.2f), 0f) * velocity.magnitude * 0.3f
                               + (gravity ? new Vector3(Random.Range(-1.5f, 1.5f), 0f, 0f) : Vector3.zero));
                p.gameObject.AddComponent<Life>().Set(life, gravity);
            }
        }

        void TickParticles(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                if (p == null) { particles.RemoveAt(i); velocities.RemoveAt(i); continue; }
                var life = p.GetComponent<Life>();
                if (life.gravity) velocities[i] += new Vector3(0f, -9f, 0f) * dt;
                p.localPosition += velocities[i] * dt;
                if (p.localPosition.y < 0.05f && life.gravity) velocities[i] = Vector3.zero;
            }
        }

        class Life : MonoBehaviour
        {
            public bool gravity;
            float left, total;
            SpriteRenderer sr;

            public void Set(float seconds, bool g)
            {
                left = total = seconds;
                gravity = g;
                sr = GetComponent<SpriteRenderer>();
            }

            void Update()
            {
                left -= Time.deltaTime;
                if (sr != null) { var c = sr.color; c.a = Mathf.Clamp01(left / total) * 0.9f; sr.color = c; }
                if (left <= 0f) Destroy(gameObject);
            }
        }

        // ---------- Props (placeholder art, Ege's palette) ----------

        void BuildProp()
        {
            var prop = new GameObject("Prop").transform;
            prop.SetParent(transform, false);
            Prop = prop;

            switch (kind)
            {
                case StationKind.Shower:
                {
                    // Tiled alcove, pipe, shower head, rust curtain pulled aside, tap knobs.
                    InkArt.Add("Tiles", prop, Tiles(2.4f, 3.6f), new Vector3(0f, 1.8f, 0.5f), -3);
                    InkArt.Rect("Pipe", prop, 0.08f, 1.0f, InkArt.Ink, new Vector3(0.55f, 3.45f, 0f), 1);
                    InkArt.Add("Head", prop, InkArt.Box(0.7f, 0.22f, InkArt.Brass, 0.3f, 0.1f), new Vector3(0.25f, 3.05f, 0f), 2);
                    InkArt.Add("Curtain", prop, InkArt.Box(0.5f, 3.2f, InkArt.Rust, 0.1f, 0.05f), new Vector3(-1.15f, 1.85f, 0f), 2);
                    InkArt.Add("TapHot", prop, InkArt.Blob(0.22f, 0.22f, InkArt.Rust), new Vector3(0.75f, 1.55f, 0f), 2);
                    InkArt.Add("TapCold", prop, InkArt.Blob(0.22f, 0.22f, InkArt.Water), new Vector3(1.05f, 1.55f, 0f), 2);
                    var towel = InkArt.Add("Towel", prop, InkArt.Box(0.5f, 0.8f, InkArt.Cream, 0.25f), new Vector3(1.55f, 2.2f, 0f), 2);
                    towel.gameObject.SetActive(false);
                    result = towel.transform;
                    break;
                }
                case StationKind.Coffee:
                {
                    InkArt.Add("Counter", prop, InkArt.Box(2.2f, 1.3f, InkArt.Wood, 0.2f, 0.05f), new Vector3(0f, 0.65f, 0.3f), -2);
                    InkArt.Add("CounterTop", prop, InkArt.Box(2.4f, 0.16f, InkArt.Cream, 0f, 0.03f), new Vector3(0f, 1.32f, 0.2f), -1);
                    InkArt.Add("Pot", prop, InkArt.Box(0.55f, 0.6f, new Color(0.3f, 0.3f, 0.33f), 0.2f, 0.12f), new Vector3(0f, 1.7f, 0f), 2);
                    InkArt.Add("Spout", prop, InkArt.Box(0.25f, 0.1f, new Color(0.3f, 0.3f, 0.33f), 0f, 0.04f), new Vector3(0.36f, 1.88f, 0f), 2);
                    InkArt.Add("Knob", prop, InkArt.Blob(0.14f, 0.1f, InkArt.Ink), new Vector3(0f, 2.04f, 0f), 3);
                    var cup = new GameObject("Cup").transform;
                    cup.SetParent(prop, false);
                    cup.localPosition = new Vector3(0.75f, 1.55f, 0f);
                    InkArt.Add("Mug", cup, InkArt.Box(0.3f, 0.32f, InkArt.Cream, 0.2f, 0.06f), Vector3.zero, 3);
                    InkArt.Add("Coffee", cup, InkArt.Box(0.24f, 0.06f, new Color(0.3f, 0.18f, 0.1f), 0f, 0.02f, 0f), new Vector3(0f, 0.11f, -0.01f), 4);
                    cup.gameObject.SetActive(false);
                    result = cup;
                    break;
                }
                case StationKind.Breakfast:
                {
                    InkArt.Add("Stove", prop, InkArt.Box(1.6f, 1.3f, new Color(0.85f, 0.82f, 0.75f), 0.15f, 0.06f), new Vector3(0f, 0.65f, 0.3f), -2);
                    InkArt.Add("OvenDoor", prop, InkArt.Box(1.1f, 0.6f, new Color(0.25f, 0.22f, 0.22f), 0f, 0.04f), new Vector3(0f, 0.55f, 0.2f), -1);
                    flame = InkArt.Add("Flame", prop, InkArt.Blob(0.55f, 0.22f, new Color(1f, 0.55f, 0.15f), 0f), new Vector3(0f, 1.38f, 0f), 1);
                    flame.enabled = false;
                    InkArt.Add("Pan", prop, InkArt.Box(0.8f, 0.14f, InkArt.Ink, 0f, 0.05f), new Vector3(0f, 1.5f, 0f), 2);
                    InkArt.Add("Handle", prop, InkArt.Box(0.55f, 0.07f, InkArt.DarkWood, 0f, 0.03f), new Vector3(0.65f, 1.53f, 0f), 2);
                    var plate = new GameObject("Plate").transform;
                    plate.SetParent(prop, false);
                    plate.localPosition = new Vector3(-1.2f, 1.42f, 0f);
                    InkArt.Add("Dish", plate, InkArt.Blob(0.7f, 0.14f, InkArt.Cream), Vector3.zero, 3);
                    InkArt.Add("Egg", plate, InkArt.Blob(0.34f, 0.16f, Color.white), new Vector3(-0.1f, 0.07f, -0.01f), 4);
                    InkArt.Add("Yolk", plate, InkArt.Blob(0.12f, 0.08f, new Color(1f, 0.75f, 0.15f)), new Vector3(-0.1f, 0.09f, -0.02f), 5);
                    InkArt.Add("Toast", plate, InkArt.Box(0.26f, 0.2f, new Color(0.8f, 0.55f, 0.3f), 0.2f, 0.05f), new Vector3(0.17f, 0.12f, -0.01f), 4);
                    plate.gameObject.SetActive(false);
                    result = plate;
                    break;
                }
                case StationKind.Accordion:
                {
                    InkArt.Add("Chair", prop, InkArt.Box(1.1f, 0.18f, InkArt.Wood, 0f, 0.04f), new Vector3(0f, 0.95f, 0.3f), -2);
                    InkArt.Add("ChairBack", prop, InkArt.Box(0.16f, 1.6f, InkArt.Wood, 0f, 0.04f), new Vector3(-0.5f, 1.6f, 0.3f), -2);
                    InkArt.Add("LegL", prop, InkArt.Box(0.12f, 0.9f, InkArt.DarkWood, 0f, 0.03f), new Vector3(-0.45f, 0.45f, 0.3f), -3);
                    InkArt.Add("LegR", prop, InkArt.Box(0.12f, 0.9f, InkArt.DarkWood, 0f, 0.03f), new Vector3(0.45f, 0.45f, 0.3f), -3);
                    var acc = BuildAccordion(prop);
                    acc.localPosition = new Vector3(0.05f, 1.42f, 0f);
                    Prop = acc;

                    dust = new GameObject("Dust").transform;
                    dust.SetParent(acc, false);
                    for (int i = 0; i < 18; i++)
                        InkArt.Add("Speck", dust, InkArt.Blob(0.09f, 0.07f, new Color(0.55f, 0.52f, 0.48f, 0.9f), 0f),
                            new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(-0.3f, 0.3f), -0.05f), 8);
                    break;
                }
            }
        }

        /// <summary>Placeholder accordion: two rust ends, cream bellows with ink pleats, brass buttons.</summary>
        public static Transform BuildAccordion(Transform parent)
        {
            var acc = new GameObject("Accordion").transform;
            acc.SetParent(parent, false);
            InkArt.Add("Bellows", acc, InkArt.Box(0.75f, 0.62f, InkArt.Cream, 0f, 0.03f), Vector3.zero, 3);
            for (int i = 0; i < 6; i++)
                InkArt.Rect("Pleat", acc, 0.025f, 0.6f, InkArt.Ink, new Vector3(-0.3f + i * 0.12f, 0f, -0.01f), 4);
            InkArt.Add("EndL", acc, InkArt.Box(0.32f, 0.72f, InkArt.Rust, 0.15f, 0.06f), new Vector3(-0.52f, 0f, -0.01f), 5);
            InkArt.Add("EndR", acc, InkArt.Box(0.32f, 0.72f, InkArt.Rust, 0.15f, 0.06f), new Vector3(0.52f, 0f, -0.01f), 5);
            for (int i = 0; i < 3; i++)
                InkArt.Add("Button", acc, InkArt.Blob(0.09f, 0.09f, InkArt.Brass, 0.02f), new Vector3(0.52f, 0.2f - i * 0.18f, -0.02f), 6);
            for (int i = 0; i < 4; i++)
                InkArt.Rect("Key", acc, 0.18f, 0.06f, InkArt.Cream, new Vector3(-0.52f, 0.24f - i * 0.15f, -0.02f), 6);
            return acc;
        }

        static Sprite Tiles(float w, float h)
        {
            // Cream tiles: a box with an ink grid drawn on top.
            var baseBox = InkArt.Box(w, h, new Color(0.88f, 0.86f, 0.8f), 0f, 0.02f);
            var tex = baseBox.texture;
            var px = tex.GetPixels32();
            int pw = tex.width, ph = tex.height, cell = 40;
            for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
                if ((x % cell < 2 || y % cell < 2) && px[y * pw + x].a > 0)
                    px[y * pw + x] = new Color32(120, 110, 100, 255);
            var t2 = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t2.SetPixels32(px);
            t2.Apply();
            return Sprite.Create(t2, new Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}

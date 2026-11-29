using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    public enum StationKind { Shower, Coffee, Breakfast, Accordion, Bed }

    /// <summary>Idle → (timed tasks: Cooking → Ready → Burnt) → Done.</summary>
    public enum StationPhase { Idle, Cooking, Ready, Burnt, Done }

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
        [Tooltip("Short name used when Edmund lists what's left (\"shower\", \"coffee\"...).")]
        public string todoName = "";
        [Tooltip("Only available at night (bedtime); hidden from the morning routine.")]
        public bool nightOnly;
        [Tooltip("What Edmund says when he walks up to it (speech bubble).")]
        public string line = "";
        [Tooltip("Edmund's face once this is done (art.expressions name).")]
        public string faceOnDone = "Happy";
        [Tooltip("Build the prop from Deniz's 3D boxes (Kukla.Prims) instead of flat ink sprites.")]
        public bool deniz3D;
        [Tooltip("Local z of the highlight glow for 3D props (just in front of the back wall).")]
        public float glowDepth = 1.0f;

        [Header("Painted prop (Deniz's style drawings; replaces the box prop when set)")]
        public Sprite paintedSprite;
        [Tooltip("Accordion: the piece Edmund picks up, cut from the same drawing (sits exactly over it).")]
        public Sprite paintedPieceSprite;
        [Tooltip("Accordion: the same chair, empty - shown while Edmund has the accordion.")]
        public Sprite paintedEmptySprite;
        [Tooltip("Local height of the painted prop (the station's scale applies on top).")]
        public float paintedHeight = 3f;
        [SerializeField, HideInInspector] List<SpriteRenderer> paintedRenderers = new();
        /// <summary>The painted sprites (the apartment tints them at night).</summary>
        public List<SpriteRenderer> PaintedRenderers => paintedRenderers;
        [SerializeField, HideInInspector] Vector3 waterFrom = new(0f, 3.05f, 0f);   // shower head
        [SerializeField, HideInInspector] Vector3 panAt = new(0f, 1.55f, 0f);       // where the pan sizzles/smokes

        [Header("Timed task (overlapping): start it, it cooks in the background, come back to finish")]
        public bool timed;
        [Tooltip("Seconds it cooks after you started it.")]
        public float cookSeconds = 15f;
        [Tooltip("Seconds it waits for you once ready, before it boils over / burns.")]
        public float readyWindow = 15f;
        [Tooltip("The sequence that finishes it (pour, plate...).")]
        public TaskSpec finishTask = new();
        [Tooltip("Harder finishing sequence if you came back too late.")]
        public TaskSpec burntTask = new();
        public string readyLine = "", burntLine = "";

        public StationPhase Phase { get; private set; }
        public bool Done => Phase == StationPhase.Done;
        /// <summary>Something to do here right now (not cooking, not finished).</summary>
        public bool Available => Phase is StationPhase.Idle or StationPhase.Ready or StationPhase.Burnt;
        /// <summary>0..1 while cooking.</summary>
        public float CookProgress => Phase == StationPhase.Cooking ? Mathf.Clamp01(phaseTime / cookSeconds) : Phase == StationPhase.Idle ? 0f : 1f;
        /// <summary>1..0 while ready (how much of the window is left).</summary>
        public float ReadyLeft => Phase == StationPhase.Ready ? 1f - Mathf.Clamp01(phaseTime / readyWindow) : 0f;
        public TaskSpec CurrentTask => Phase switch
        {
            StationPhase.Ready => finishTask,
            StationPhase.Burnt => burntTask,
            _ => task,
        };
        public string CurrentLine => Phase switch
        {
            StationPhase.Ready => readyLine,
            StationPhase.Burnt => burntLine,
            _ => line,
        };
        public event System.Action<Station> BecameReady, BurntOver;
        float phaseTime;
        public bool Active { get; private set; }
        public float StandX => transform.position.x + standOffset;
        /// <summary>The accordion body, so the apartment can hand it to Edmund.</summary>
        [field: SerializeField, HideInInspector] public Transform Prop { get; private set; }

        [SerializeField, HideInInspector] SpriteRenderer glow;
        [SerializeField, HideInInspector] bool built;
        float highlight;
        BalloonGame game;

        // Effects
        readonly List<Transform> particles = new();
        readonly List<Vector3> velocities = new();
        [SerializeField, HideInInspector] Transform result;   // what appears on success (cup, plate...)
        [SerializeField, HideInInspector] Transform dust;     // accordion dust layer
        [SerializeField, HideInInspector] Transform flame;    // stove flame
        float emitTimer;
        float boilOver;            // >0 while the pot is boiling over / pan is smoking

        void Awake()
        {
            EnsureBuilt();
            if (Prop != null) { propParent = Prop.parent; propLocalPos = Prop.localPosition; propLocalRot = Prop.localRotation; }
        }

        /// <summary>Build the glow and the prop (the scene builder bakes them; Play builds them if missing).</summary>
        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            // 3D: the glow sits in front of the prop's back (tiles, counter) but behind Edmund.
            glow = InkArt.Add("Glow", transform, InkArt.Glow(), new Vector3(0f, 1.4f, deniz3D ? glowDepth : 0.2f), -5, new Color(1f, 0.85f, 0.55f, 0f));
            glow.transform.localScale = Vector3.one * 5f;
            if (paintedSprite != null && kind is StationKind.Shower or StationKind.Breakfast or StationKind.Accordion) BuildPropPainted();
            else if (deniz3D) BuildProp3D();
            else BuildProp();
        }

        public void Bind(BalloonGame g) => game = g;

        Transform propParent;
        Vector3 propLocalPos;
        Quaternion propLocalRot;

        /// <summary>Put the prop back where it started (the accordion back on its chair).</summary>
        public void ReturnProp()
        {
            if (Prop == null || propParent == null) return;
            Prop.SetParent(propParent, false);
            Prop.localPosition = propLocalPos;
            Prop.localRotation = propLocalRot;
        }

        /// <summary>A new morning: everything back to untouched (the accordion back on its chair).</summary>
        /// <summary>Dev skip: count this task as done.</summary>
        public void DevComplete()
        {
            Active = false;
            Phase = StationPhase.Done;
            if (result != null) result.gameObject.SetActive(true);
            if (flame != null) flame.gameObject.SetActive(false);
            if (dust != null) dust.gameObject.SetActive(false);
        }

        public void ResetForNewDay()
        {
            Phase = StationPhase.Idle;
            phaseTime = 0f;
            Active = false;
            boilOver = 0f;
            emitTimer = 0f;
            if (result != null) result.gameObject.SetActive(false);
            if (flame != null) flame.gameObject.SetActive(false);
            if (dust != null)
            {
                dust.gameObject.SetActive(true);
                foreach (Transform d in dust) d.gameObject.SetActive(true);
            }
            if (Prop != null && propParent != null)
            {
                Prop.SetParent(propParent, false);
                Prop.localPosition = propLocalPos;
                Prop.localRotation = propLocalRot;
            }
        }

        /// <summary>0 = off, 0.5 = the hand's Guide ("do this next", soft pulse),
        /// 1 = Edmund stands in range: stop here and it starts (bright + wobble).</summary>
        public void SetHighlight(float level) => highlight = Done ? 0f : level;

        public void Begin()
        {
            Active = true;
            highlight = 0f;
        }

        /// <summary>The player walked away (Esc): nothing done, nothing lost. A timed task keeps its state.</summary>
        public void Cancel()
        {
            Active = false;
        }

        public void Fail()
        {
            boilOver = 1f;
            ScreenShake.Add(0.3f);
        }

        public void Succeed()
        {
            Active = false;
            if (timed && Phase == StationPhase.Idle)
            {
                // Started: now it cooks on its own while Edmund does something else.
                Phase = StationPhase.Cooking;
                phaseTime = 0f;
                return;
            }
            Phase = StationPhase.Done;
            if (result != null) result.gameObject.SetActive(true);
            if (dust != null) dust.gameObject.SetActive(false);
            if (flame != null) flame.gameObject.SetActive(false);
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
            // The accordion chair: empty while Edmund has the accordion.
            if (kind == StationKind.Accordion && paintedEmptySprite != null && paintedSprite != null && paintedRenderers.Count > 0 && paintedRenderers[0] != null)
            {
                bool taken = Prop != null && propParent != null && Prop.parent != propParent;
                paintedRenderers[0].sprite = taken ? paintedEmptySprite : paintedSprite;
            }

            // Highlight: soft pulsing glow behind the prop.
            var gc = glow.color;
            float target = highlight * (0.35f + 0.15f * Mathf.Sin(Time.time * 4f));
            gc.a = Mathf.MoveTowards(gc.a, target, dt * 2.5f);
            glow.color = gc;
            if (Prop != null)
            {
                float wob = highlight >= 1f ? Mathf.Sin(Time.time * 6f) * 2f : 0f;
                Prop.localRotation = Quaternion.Euler(0f, 0f, wob);
            }

            int held = HeldCount();
            boilOver = Mathf.MoveTowards(boilOver, 0f, dt * 0.8f);
            TickPhase(dt);
            bool cooking = Phase is StationPhase.Cooking or StationPhase.Ready or StationPhase.Burnt;
            bool ready = Phase == StationPhase.Ready, burnt = Phase == StationPhase.Burnt;

            switch (kind)
            {
                case StationKind.Shower:
                    // Water runs while you hold the taps.
                    Emit(held > 0 ? 40f * held : 0f, waterFrom, new Vector2(0.5f, 0.1f),
                         new Vector3(0f, -6f, 0f), InkArt.Water, 0.09f, 0.5f, order: 16); // falls in front of Edmund
                    break;
                case StationKind.Coffee:
                    // Steam builds while brewing, gushes when ready; brown splash + smoke when it boiled over.
                    Emit(Active ? 3f + 4f * held : ready ? 14f : cooking ? 2f + 4f * CookProgress : (Done ? 1.5f : 0f),
                         new Vector3(0f, 1.95f, 0f), new Vector2(0.1f, 0f),
                         new Vector3(0f, ready ? 1.6f : 0.9f, 0f), new Color(0.95f, 0.92f, 0.86f, 0.6f), 0.16f, 1.6f);
                    if (burnt)
                        Emit(10f, new Vector3(0f, 1.9f, 0f), new Vector2(0.2f, 0f), new Vector3(0f, 1.2f, 0f),
                             new Color(0.12f, 0.1f, 0.1f, 0.8f), 0.22f, 1.6f);
                    if (boilOver > 0.6f)
                        Emit(60f, new Vector3(0f, 1.8f, 0f), new Vector2(0.15f, 0f), new Vector3(0f, 2.5f, 0f),
                             new Color(0.35f, 0.2f, 0.1f), 0.12f, 0.6f, gravity: true);
                    break;
                case StationKind.Breakfast:
                    if (flame != null)
                    {
                        flame.gameObject.SetActive(Active || cooking || boilOver > 0f);
                        var fs = flame.localScale;
                        flame.localScale = new Vector3(fs.x, flameBaseY * (0.8f + 0.25f * Mathf.Sin(Time.time * 23f)), fs.z);
                    }
                    // Sizzle when ready, black smoke when burnt.
                    if (ready)
                        Emit(8f, panAt, new Vector2(0.3f, 0f), new Vector3(0f, 1.0f, 0f),
                             new Color(0.95f, 0.92f, 0.86f, 0.6f), 0.12f, 0.9f);
                    if (boilOver > 0.2f || burnt)
                        Emit(25f, panAt, new Vector2(0.3f, 0f), new Vector3(0f, 1.4f, 0f),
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

        void TickPhase(float dt)
        {
            if (Active) return; // the clock stops while Edmund is working on it
            switch (Phase)
            {
                case StationPhase.Cooking:
                    phaseTime += dt;
                    if (phaseTime >= cookSeconds) { Phase = StationPhase.Ready; phaseTime = 0f; BecameReady?.Invoke(this); }
                    break;
                case StationPhase.Ready:
                    phaseTime += dt;
                    if (phaseTime >= readyWindow) { Phase = StationPhase.Burnt; phaseTime = 0f; boilOver = 1f; BurntOver?.Invoke(this); }
                    break;
            }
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
                var tint = ApartmentSet.CurrentTint; // purple at night, like the rest of the set
                p.color = new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a);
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
                    flame = InkArt.Add("Flame", prop, InkArt.Blob(0.55f, 0.22f, new Color(1f, 0.55f, 0.15f), 0f), new Vector3(0f, 1.38f, 0f), 1).transform;
                    flameBaseY = 1f;
                    flame.gameObject.SetActive(false);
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

        [SerializeField, HideInInspector] float flameBaseY = 1f;

        // ---------- Props in Deniz's 3D box style (Kukla.Prims). Same local layout as the sprite props:
        // floor y = 0, Edmund's plane z = 0, positive z = towards the back wall. ----------

        void BuildProp3D()
        {
            var prop = new GameObject("Prop").transform;
            prop.SetParent(transform, false);
            Prop = prop;
            var ink = new Color(0.15f, 0.12f, 0.12f);

            switch (kind)
            {
                case StationKind.Shower:
                {
                    var tile = new Color(0.88f, 0.9f, 0.88f);
                    Prims.Box(prop, "TileWall", new Vector3(0f, 1.9f, 1.9f), new Vector3(2.4f, 3.8f, 0.1f), tile);
                    for (int i = 1; i < 6; i++) // grout lines
                        Prims.Box(prop, "Grout", new Vector3(0f, i * 0.62f, 1.84f), new Vector3(2.4f, 0.03f, 0.02f), Prims.Shade(tile, 0.75f));
                    for (int i = -1; i <= 1; i++)
                        Prims.Box(prop, "Grout", new Vector3(i * 0.6f, 1.9f, 1.84f), new Vector3(0.03f, 3.8f, 0.02f), Prims.Shade(tile, 0.75f));
                    Prims.Box(prop, "Tray", new Vector3(0f, 0.06f, 0.9f), new Vector3(2.4f, 0.12f, 1.9f), Color.white);
                    Prims.Box(prop, "Pipe", new Vector3(0.55f, 3.45f, 1.5f), new Vector3(0.08f, 1.0f, 0.08f), new Color(0.6f, 0.6f, 0.62f));
                    Prims.Box(prop, "Arm", new Vector3(0.4f, 3.05f, 1.1f), new Vector3(0.08f, 0.08f, 0.8f), new Color(0.6f, 0.6f, 0.62f));
                    Prims.Box(prop, "Head", new Vector3(0.25f, 3.0f, 0.7f), new Vector3(0.5f, 0.06f, 0.5f), new Color(0.75f, 0.75f, 0.78f), PrimitiveType.Cylinder);
                    Prims.Box(prop, "Curtain", new Vector3(-1.15f, 1.85f, 0.9f), new Vector3(0.08f, 3.4f, 1.6f), new Color(0.86f, 0.4f, 0.18f));
                    Prims.Box(prop, "TapHot", new Vector3(0.75f, 1.55f, 1.8f), Vector3.one * 0.2f, new Color(0.9f, 0.25f, 0.2f), PrimitiveType.Sphere);
                    Prims.Box(prop, "TapCold", new Vector3(1.05f, 1.55f, 1.8f), Vector3.one * 0.2f, new Color(0.3f, 0.5f, 0.9f), PrimitiveType.Sphere);
                    result = Prims.Box(prop, "Towel", new Vector3(1.55f, 2.2f, 1.75f), new Vector3(0.5f, 0.8f, 0.08f), new Color(0.97f, 0.9f, 0.78f));
                    result.gameObject.SetActive(false);
                    break;
                }
                case StationKind.Coffee:
                {
                    // Deniz's counter + coffee machine (from his Home set).
                    Prims.Box(prop, "Counter", new Vector3(0f, 0.65f, 1.2f), new Vector3(2.4f, 1.3f, 1.3f), new Color(0.82f, 0.82f, 0.8f));
                    Prims.Box(prop, "Machine", new Vector3(0f, 1.67f, 1.2f), new Vector3(0.6f, 0.75f, 0.55f), new Color(0.15f, 0.12f, 0.12f));
                    Prims.GlowBox(prop, "Led", new Vector3(0.16f, 1.85f, 0.91f), Vector3.one * 0.06f, new Color(0.2f, 1f, 0.3f));
                    Prims.Box(prop, "Pot", new Vector3(0f, 1.45f, 0.85f), new Vector3(0.3f, 0.3f, 0.3f), new Color(0.3f, 0.3f, 0.33f), PrimitiveType.Cylinder);
                    var cup = new GameObject("Cup").transform;
                    cup.SetParent(prop, false);
                    cup.localPosition = new Vector3(0.75f, 1.45f, 1.0f);
                    Prims.Box(cup, "Mug", Vector3.zero, new Vector3(0.24f, 0.15f, 0.24f), Color.white, PrimitiveType.Cylinder);
                    Prims.Box(cup, "Coffee", new Vector3(0f, 0.15f, 0f), new Vector3(0.2f, 0.01f, 0.2f), new Color(0.3f, 0.18f, 0.1f), PrimitiveType.Cylinder);
                    cup.gameObject.SetActive(false);
                    result = cup;
                    break;
                }
                case StationKind.Breakfast:
                {
                    Prims.Box(prop, "Stove", new Vector3(0f, 0.65f, 1.2f), new Vector3(1.6f, 1.3f, 1.3f), new Color(0.88f, 0.86f, 0.82f));
                    Prims.Box(prop, "OvenDoor", new Vector3(0f, 0.55f, 0.54f), new Vector3(1.1f, 0.6f, 0.03f), new Color(0.2f, 0.18f, 0.18f));
                    Prims.Box(prop, "Burner", new Vector3(0f, 1.31f, 1.0f), new Vector3(0.6f, 0.02f, 0.6f), ink, PrimitiveType.Cylinder);
                    flame = Prims.GlowBox(prop, "Flame", new Vector3(0f, 1.36f, 1.0f), new Vector3(0.55f, 0.06f, 0.55f), new Color(1f, 0.55f, 0.15f), PrimitiveType.Cylinder);
                    flameBaseY = flame.localScale.y;
                    flame.gameObject.SetActive(false);
                    Prims.Box(prop, "Pan", new Vector3(0f, 1.45f, 1.0f), new Vector3(0.8f, 0.05f, 0.8f), ink, PrimitiveType.Cylinder);
                    Prims.Box(prop, "Handle", new Vector3(0.65f, 1.47f, 1.0f), new Vector3(0.55f, 0.05f, 0.1f), new Color(0.33f, 0.21f, 0.14f));
                    var plate = new GameObject("Plate").transform;
                    plate.SetParent(prop, false);
                    plate.localPosition = new Vector3(-1.25f, 1.32f, 0.9f);
                    Prims.Box(plate, "Dish", Vector3.zero, new Vector3(0.6f, 0.02f, 0.6f), Color.white, PrimitiveType.Cylinder);
                    Prims.Box(plate, "Egg", new Vector3(-0.1f, 0.03f, 0f), new Vector3(0.3f, 0.04f, 0.25f), Color.white, PrimitiveType.Sphere);
                    Prims.Box(plate, "Yolk", new Vector3(-0.1f, 0.06f, 0f), Vector3.one * 0.1f, new Color(1f, 0.75f, 0.15f), PrimitiveType.Sphere);
                    Prims.Box(plate, "Toast", new Vector3(0.15f, 0.05f, 0f), new Vector3(0.22f, 0.05f, 0.2f), new Color(0.8f, 0.55f, 0.3f));
                    plate.gameObject.SetActive(false);
                    result = plate;
                    break;
                }
                case StationKind.Accordion:
                {
                    var wood = new Color(0.55f, 0.36f, 0.22f);
                    Prims.Box(prop, "Seat", new Vector3(0f, 0.95f, 0.8f), new Vector3(1.1f, 0.12f, 1.0f), wood);
                    Prims.Box(prop, "Back", new Vector3(0f, 1.65f, 1.3f), new Vector3(1.1f, 1.3f, 0.1f), wood);
                    foreach (var lx in new[] { -0.45f, 0.45f })
                    foreach (var lz in new[] { 0.4f, 1.2f })
                        Prims.Box(prop, "Leg", new Vector3(lx, 0.45f, lz), new Vector3(0.1f, 0.9f, 0.1f), Prims.Shade(wood, 0.7f));
                    var acc = BuildAccordion3D(prop);
                    acc.localPosition = new Vector3(0.05f, 1.42f, 0.7f);
                    Prop = acc;

                    dust = new GameObject("Dust").transform;
                    dust.SetParent(acc, false);
                    for (int i = 0; i < 18; i++)
                        InkArt.Add("Speck", dust, InkArt.Blob(0.09f, 0.07f, new Color(0.55f, 0.52f, 0.48f, 0.9f), 0f),
                            new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(-0.3f, 0.3f), -0.32f), 8);
                    break;
                }
            }
        }

        // ---------- Painted props: one drawing standing on the floor (bottom centre at the station),
        // with the task's effects placed on the drawing (shower head, pan, accordion). ----------

        SpriteRenderer Painted(Transform parent, string name, Sprite sp, float height, Vector3 bottomCentre, int order)
        {
            float native = sp.rect.height / sp.pixelsPerUnit;
            var sr = InkArt.Add(name, parent, sp, bottomCentre + new Vector3(0f, height * 0.5f, 0f), order);
            sr.transform.localScale = Vector3.one * (height / native);
            paintedRenderers.Add(sr);
            return sr;
        }

        // A point given in the drawing's pixels (top-left origin) -> local position on a prop placed by Painted().
        static Vector3 OnDrawing(Sprite sp, float height, Vector3 bottomCentre, float px, float py)
        {
            float k = height / sp.rect.height;
            return bottomCentre + new Vector3((px - sp.rect.width * 0.5f) * k, (sp.rect.height - py) * k, -0.05f);
        }

        void BuildPropPainted()
        {
            var prop = new GameObject("Prop").transform;
            prop.SetParent(transform, false);
            Prop = prop;
            paintedRenderers.Clear();
            var at = new Vector3(0f, 0f, 1.0f);
            float h = paintedHeight;
            var sp = paintedSprite;

            switch (kind)
            {
                case StationKind.Shower:
                    // The clawfoot tub and its brass shower; the towel is already on its hook.
                    Painted(prop, "Shower", sp, h, at, -22);
                    waterFrom = OnDrawing(sp, h, at, 660f, 185f);
                    waterFrom.z = 0f;
                    standOffset = waterFrom.x * transform.localScale.x; // he stands under the shower head
                    break;
                case StationKind.Breakfast:
                {
                    // The cast-iron stove: the frying pan is on the left burner.
                    Painted(prop, "Stove", sp, h, at, -22);
                    panAt = OnDrawing(sp, h, at, 200f, 380f);
                    panAt.z = 0f;
                    var under = OnDrawing(sp, h, at, 200f, 410f);
                    var f = InkArt.Add("Flame", prop, InkArt.Glow(), new Vector3(under.x, under.y, at.z - 0.1f), -21, new Color(1f, 0.55f, 0.15f, 0.9f));
                    f.transform.localScale = new Vector3(1.3f, 0.35f, 1f);
                    flame = f.transform;
                    flameBaseY = flame.localScale.y;
                    flame.gameObject.SetActive(false);
                    // The plate appears on the painted worktop, left of the stove.
                    var plate = new GameObject("Plate").transform;
                    plate.SetParent(prop, false);
                    plate.localPosition = new Vector3(-1.75f, 1.74f, 1.3f);
                    Prims.Box(plate, "Dish", Vector3.zero, new Vector3(0.6f, 0.02f, 0.6f), Color.white, PrimitiveType.Cylinder);
                    Prims.Box(plate, "Egg", new Vector3(-0.1f, 0.03f, 0f), new Vector3(0.3f, 0.04f, 0.25f), Color.white, PrimitiveType.Sphere);
                    Prims.Box(plate, "Yolk", new Vector3(-0.1f, 0.06f, 0f), Vector3.one * 0.1f, new Color(1f, 0.75f, 0.15f), PrimitiveType.Sphere);
                    Prims.Box(plate, "Toast", new Vector3(0.15f, 0.05f, 0f), new Vector3(0.22f, 0.05f, 0.2f), new Color(0.8f, 0.55f, 0.3f));
                    plate.gameObject.SetActive(false);
                    result = plate;
                    break;
                }
                case StationKind.Accordion:
                {
                    // The chair with the accordion on it; the accordion itself is a cut-out laid exactly
                    // over the drawing, so Edmund can pick it up.
                    Painted(prop, "Chair", sp, h, at, -22);
                    if (paintedPieceSprite == null) break;
                    // Where the cut-out sits on the drawing (pixels, measured when it was cut).
                    var c = OnDrawing(sp, h, at, 488f, 596f);
                    float k = h / sp.rect.height;
                    var acc = new GameObject("Accordion").transform;
                    acc.SetParent(prop, false);
                    acc.localPosition = new Vector3(c.x, c.y, at.z - 0.05f);
                    var sr = InkArt.Add("Body", acc, paintedPieceSprite, Vector3.zero, -21);
                    sr.transform.localScale = Vector3.one * (k * paintedPieceSprite.pixelsPerUnit);
                    paintedRenderers.Add(sr);
                    Prop = acc;

                    dust = new GameObject("Dust").transform;
                    dust.SetParent(acc, false);
                    for (int i = 0; i < 18; i++)
                        InkArt.Add("Speck", dust, InkArt.Blob(0.09f, 0.07f, new Color(0.55f, 0.52f, 0.48f, 0.9f), 0f),
                            new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.28f, 0.28f), -0.05f), -20);
                    break;
                }
            }
        }

        /// <summary>Box-built accordion: rust end boxes, cream bellows with dark pleats, brass buttons, cream keys.</summary>
        public static Transform BuildAccordion3D(Transform parent)
        {
            var acc = new GameObject("Accordion").transform;
            acc.SetParent(parent, false);
            var rust = new Color(0.86f, 0.4f, 0.18f);
            Prims.Box(acc, "Bellows", Vector3.zero, new Vector3(0.75f, 0.62f, 0.5f), new Color(0.97f, 0.9f, 0.78f));
            for (int i = 0; i < 6; i++)
                Prims.Box(acc, "Pleat", new Vector3(-0.3f + i * 0.12f, 0f, -0.26f), new Vector3(0.025f, 0.6f, 0.02f), new Color(0.16f, 0.11f, 0.09f));
            Prims.Box(acc, "EndL", new Vector3(-0.52f, 0f, 0f), new Vector3(0.3f, 0.72f, 0.55f), rust);
            Prims.Box(acc, "EndR", new Vector3(0.52f, 0f, 0f), new Vector3(0.3f, 0.72f, 0.55f), rust);
            for (int i = 0; i < 3; i++)
                Prims.Box(acc, "Button", new Vector3(0.52f, 0.2f - i * 0.18f, -0.29f), Vector3.one * 0.08f, new Color(0.85f, 0.66f, 0.3f), PrimitiveType.Sphere);
            for (int i = 0; i < 4; i++)
                Prims.Box(acc, "Key", new Vector3(-0.52f, 0.24f - i * 0.15f, -0.29f), new Vector3(0.18f, 0.06f, 0.02f), new Color(0.97f, 0.9f, 0.78f));
            return acc;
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

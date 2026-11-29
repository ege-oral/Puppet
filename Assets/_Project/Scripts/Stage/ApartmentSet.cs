using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Edmund's apartment as a side-view stage set (Deniz's Kukla.Prims boxes, lighting and colours).
    /// Laid out so Edmund lands in the middle (his bed) and the tasks sit on both sides:
    ///   bathroom -13..-6.5 (shower) | bedroom -6.5..1.8 (bed = landing)
    ///   | kitchen 1.8..10 (coffee, breakfast) | living room 10..17 (accordion, front door on the right)
    /// Floor y = 0, back wall z = 2.6, puppets walk on z = 0, foreground posts at z = -1.4.
    /// Baked into the scene by the builder (editable in the Scene view); built at Play if missing.
    /// </summary>
    public class ApartmentSet : StageSet
    {
        static readonly Color WoodFloor = new(0.42f, 0.3f, 0.22f);
        static readonly Color Wood = new(0.4f, 0.27f, 0.18f);
        [field: SerializeField, HideInInspector] public Transform FrontDoor { get; private set; }

        [Header("Night")]
        [Tooltip("Evening / bedtime: dark, purple moonlight through the bedroom window.")]
        public bool night;
        public Color nightBackground = new(0.03f, 0.02f, 0.06f);
        public Color nightAmbient = new(0.17f, 0.13f, 0.27f);
        public Color moonColor = new(0.6f, 0.42f, 1f);
        [SerializeField, HideInInspector] Renderer windowGlass;
        [SerializeField, HideInInspector] Light moonLight;
        [SerializeField, HideInInspector] SpriteRenderer moonBeam;
        static readonly Color DayGlass = new(0.72f, 0.85f, 1f);
        static readonly Color NightGlass = new(0.42f, 0.3f, 0.75f);

        [Header("Painted art (Deniz's BG_Home, cut into depth layers by Tools/cut_painting.py)")]
        [Tooltip("Build from the painted layers when they're assigned; off = the box placeholder.")]
        public bool painted = true;
        public List<Sprite> paintedSprites = new();
        public Texture2D paintedFloor;
        [Tooltip("Painted layers are unlit (they keep Deniz's colours): tinted like this at night.")]
        public Color nightTint = new(0.36f, 0.3f, 0.52f);
        public Color nightWindowTint = new(0.62f, 0.5f, 1f);
        [SerializeField, HideInInspector] List<SpriteRenderer> paintedRenderers = new();
        [SerializeField, HideInInspector] SpriteRenderer paintedWindow;
        [SerializeField, HideInInspector] Renderer paintedFloorRenderer;
        [Tooltip("Drawn props (Assets/_Game/Art/Props): the calendar, and the bed in two layers (frame + blanket).")]
        public Sprite calendarSprite;
        public Sprite bedBackSprite, bedBlanketSprite;
        [SerializeField, HideInInspector] SpriteRenderer blanket;
        [SerializeField, HideInInspector] float blanketBaseY;

        /// <summary>The set was built from the painted layers (not boxes).</summary>
        public bool IsPainted => paintedRenderers.Count > 0;

        Sprite P(string n) => paintedSprites.Find(s => s != null && s.name == n);

        /// <summary>Coming home in the evening: he's lowered just inside the front door.</summary>
        public override float EveningLandingX => X0 + 13.6f;

        public override void ApplyLighting(Light sun, Camera cam)
        {
            base.ApplyLighting(sun, cam);
            if (night)
            {
                RenderSettings.ambientLight = nightAmbient;
                if (cam != null) cam.backgroundColor = nightBackground;
                if (sun != null) { sun.color = moonColor; sun.intensity = 0.3f; }
            }
            if (windowGlass != null) windowGlass.material.color = night ? NightGlass : DayGlass;
            if (windowGlass != null) windowGlass.material.SetColor("_BaseColor", night ? NightGlass : DayGlass);
            if (moonLight != null) moonLight.enabled = night;
            foreach (var sr in paintedRenderers) if (sr != null) sr.color = night ? nightTint : Color.white;
            if (paintedWindow != null) paintedWindow.color = night ? nightWindowTint : Color.white;
            if (paintedFloorRenderer != null) paintedFloorRenderer.sharedMaterial.SetColor("_BaseColor", night ? nightTint : Color.white);
            if (moonBeam != null) moonBeam.enabled = night;
            foreach (var st in GetComponentsInChildren<Station>(true))
                foreach (var sr in st.PaintedRenderers) if (sr != null) sr.color = night ? nightTint : Color.white;
            TintEverything();
            ShowBlanket(blanketShown);
        }

        /// <summary>
        /// The tint anything new in the apartment should take right now (white by day): e.g. steam
        /// and splashes the stations spawn while it's night.
        /// </summary>
        public static Color CurrentTint { get; private set; } = Color.white;

        // Day colours of everything we tint at night, taken the first time (props, posts, wings, labels...).
        readonly Dictionary<Object, Color> dayColors = new();
        MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// Night: every sprite, mesh and label in the set goes purple, not just the painted layers
        /// (the stove, shower, accordion, chair, front posts, wings, calendar text, silhouettes...).
        /// Things that keep their own colour logic are left alone: the window and moonbeam (their own
        /// night colours), the task glows and the blanket (driven every frame / by bedtime).
        /// </summary>
        void TintEverything()
        {
            CurrentTint = night ? nightTint : Color.white;
            if (!Application.isPlaying) return; // never bake the tint into the scene
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (Skip(r)) continue;
                if (r is SpriteRenderer sr)
                {
                    if (!dayColors.TryGetValue(sr, out var day)) dayColors[sr] = day = Untinted(sr.color);
                    sr.color = Tinted(day);
                }
                else if (r.TryGetComponent<TextMesh>(out var tm))
                {
                    if (!dayColors.TryGetValue(tm, out var day)) dayColors[tm] = day = Untinted(tm.color);
                    tm.color = Tinted(day);
                }
                else if (r is MeshRenderer && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId))
                {
                    if (!dayColors.TryGetValue(r, out var day)) dayColors[r] = day = r.sharedMaterial.GetColor(BaseColorId);
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, Tinted(day));
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        bool Skip(Renderer r) =>
            r == paintedWindow || r == windowGlass || r == paintedFloorRenderer || r == blanket
            || (moonBeam != null && r == moonBeam) || r.name == "Glow" || r.name == "P";

        // Painted layers were already set to the night tint above: read them back as white.
        Color Untinted(Color c) => night && Approximately(c, nightTint) ? new Color(1f, 1f, 1f, c.a) : c;
        static bool Approximately(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
        Color Tinted(Color day) => night ? new Color(day.r * nightTint.r, day.g * nightTint.g, day.b * nightTint.b, day.a) : day;

        float blanketShown;

        /// <summary>Bedtime: the blanket comes up over Edmund (0 = hidden, 1 = tucked in).</summary>
        public void ShowBlanket(float amount)
        {
            blanketShown = amount;
            if (blanket == null) return;
            var c = night ? nightTint : Color.white;
            c.a = Mathf.Clamp01(amount);
            blanket.color = c;
            var p = blanket.transform.localPosition;
            p.y = blanketBaseY + Mathf.SmoothStep(0f, 1f, amount) * 0.3f; // pulled up to his chest
            blanket.transform.localPosition = p;
        }
        [SerializeField, HideInInspector] TextMesh calendarDay, calendarNumber;

        static readonly string[] DayNames = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };

        const int CalendarOrder = -29;

        protected override void Awake()
        {
            base.Awake();
            SortCalendarText(); // also fixes calendars already baked into the scene
        }

        /// <summary>The day text sits in the calendar's sorting slot (just above its sheet), not at the
        /// default 0 where it drew over Edmund and everything else in front of the wall.</summary>
        void SortCalendarText()
        {
            foreach (var t in new[] { calendarDay, calendarNumber })
            {
                if (t == null) continue;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                mr.sortingLayerID = 0;
                mr.sortingOrder = CalendarOrder + 1;
            }
        }

        /// <summary>Day 1 = Monday the 1st.</summary>
        public void SetDay(int day)
        {
            if (calendarDay != null) calendarDay.text = DayNames[(day - 1) % 7];
            if (calendarNumber != null) calendarNumber.text = day.ToString();
        }

        void Reset() { minX = -13f; maxX = 17f; landingX = -2.2f; exitOnLeft = false; }

        protected override void Build()
        {
            if (painted && P("Wall") != null && paintedFloor != null) BuildPainted();
            else BuildBoxes();
        }

        // ---------- Painted (Deniz's art in depth layers) ----------
        // Pixels -> world: 137 px per unit puts the painting's wall (630 px, floor line at y 630) at
        // the stage's 4.6-unit wall height. Each piece keeps its painted size; wall-hung pieces keep
        // their painted height, furniture stands on the floor. Depth (z) separates the layers, so the
        // perspective camera gives real parallax between them.
        const float Ppu = 137f, FloorPy = 630f;

        SpriteRenderer Card(Transform parent, string name, Vector3 pos, int order)
        {
            var sr = InkArt.Add(name, parent, P(name), pos, order);
            paintedRenderers.Add(sr);
            return sr;
        }

        // A piece hung on the wall: painted pixel rows top..bottom keep their height above the floor.
        SpriteRenderer Hung(Transform r, string name, float x, float pyTop, float pyBottom, float z, int order) =>
            Card(r, name, new Vector3(x, (FloorPy - (pyTop + pyBottom) * 0.5f) / Ppu, z), order);

        // Furniture standing on the floor.
        SpriteRenderer Stand(Transform r, string name, float x, float pyTop, float pyBottom, float z, int order) =>
            Card(r, name, new Vector3(x, (pyBottom - pyTop) * 0.5f / Ppu, z), order);

        void BuildPainted()
        {
            var r = transform;
            paintedRenderers.Clear();

            // One painted room end to end (the bathroom behind its own door on the left); dark theatre
            // wings at both ends; keep only the dark close posts (they sell the parallax).
            bool bathDoor = P("BathDoor") != null;
            if (!bathDoor)
            {
                Room(r, -13f, -6.5f, new Color(0.6f, 0.62f, 0.6f), new Color(0.78f, 0.8f, 0.78f));
                Divider(r, -6.5f, new Color(0.45f, 0.33f, 0.25f));
            }
            foreach (float x in new[] { -13f, 17f })
                Prims.GlowBox(r, "Wing", new Vector3(x, WallH * 0.5f, 1.5f), new Vector3(0.2f, WallH + 1f, 2.6f), new Color(0.06f, 0.045f, 0.04f)); // unlit: stays dark
            foreach (float x in new[] { 1.8f, 10f })
                Prims.Box(r, "PostFront", new Vector3(x, WallH * 0.5f, -1.4f), new Vector3(0.3f, WallH + 1f, 0.3f), new Color(0.16f, 0.12f, 0.09f));

            // Painted floorboards on the real floor (unlit: Deniz's colours).
            float x0 = bathDoor ? -13f : -6.5f, x1 = 17f, w = x1 - x0;
            var floor = Prims.Box(r, "PaintedFloor", new Vector3((x0 + x1) * 0.5f, -0.05f, -1f), new Vector3(w, 0.1f, 12f), Color.white);
            var fr = floor.GetComponent<Renderer>();
            var fm = new Material(Prims.Glow(Color.white)) { name = "Painted Floor" };
            fm.SetTexture("_BaseMap", paintedFloor);
            fm.SetTextureScale("_BaseMap", new Vector2(w / (paintedFloor.width / Ppu), 12f / (paintedFloor.height / Ppu) * 0.5f));
            fm.SetColor("_BaseColor", Color.white);
            fr.sharedMaterial = fm;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            paintedFloorRenderer = fr;

            // The wallpaper, tiled along the whole room.
            var wall = Card(r, "Wall", new Vector3((x0 + x1) * 0.5f, WallH * 0.5f, 2.56f), -40);
            wall.drawMode = SpriteDrawMode.Tiled;
            wall.size = new Vector2(w, WallH);

            // Bedroom: nightstand overlapping the bed's cut-off left edge; window; plants and pictures.
            if (bedBackSprite != null)
            {
                // The drawn bed in two layers: the frame behind Edmund, the blanket in front of him (bedtime).
                const float bedW = 3.0f, bedX = -2.5f;
                float k = bedW / (bedBackSprite.rect.width / bedBackSprite.pixelsPerUnit);
                float bedH = bedBackSprite.rect.height / bedBackSprite.pixelsPerUnit * k;
                var bed = InkArt.Add("Bed", r, bedBackSprite, new Vector3(bedX, bedH * 0.5f, 1.6f), -22);
                bed.transform.localScale = Vector3.one * k;
                paintedRenderers.Add(bed);
                if (bedBlanketSprite != null)
                {
                    blanketBaseY = bedH * 0.5f;
                    blanket = InkArt.Add("Blanket", r, bedBlanketSprite, new Vector3(bedX, blanketBaseY, -0.35f), 15, new Color(1f, 1f, 1f, 0f));
                    blanket.transform.localScale = Vector3.one * k;
                }
                Stand(r, "Nightstand", -4.75f, 296, 652, 1.3f, -21);
            }
            else
            {
                Stand(r, "Bed", -2.8f, 340, 692, 1.6f, -22);
                Stand(r, "Nightstand", -4.15f, 296, 652, 1.3f, -21);
            }
            paintedWindow = Hung(r, "Window", 0.2f, 50, 505, 2.5f, -30);
            Hung(r, "PlantShelf", -4.4f, 34, 336, 2.5f, -30);
            Hung(r, "Frames", -2.3f, 172, 348, 2.5f, -30);

            // Kitchen: the painted coffee machine lines up with the coffee station (x 3.9).
            Stand(r, "Counter", 4.73f, 318, 648, 1.8f, -22);
            Hung(r, "Shelf", 4.85f, 136, 334, 2.45f, -30);
            Hung(r, "Lamp", 5.6f, 0, 134, 2.0f, -25);

            // Living room: coat on its hooks, the front door (exit, far right).
            if (P("CoatRack") != null) Hung(r, "CoatRack", 11.0f, 176, 518, 2.5f, -30);
            else Hung(r, "Coat", 11.3f, 186, 514, 2.5f, -30);
            FrontDoor = new GameObject("FrontDoor").transform;
            FrontDoor.SetParent(r, false);
            FrontDoor.localPosition = new Vector3(15.9f, 0f, 0f);
            Stand(FrontDoor, "Door", 0f, 126, 672, 2.45f, -25);
            var glow = InkArt.Add("Glow", FrontDoor, InkArt.Glow(), new Vector3(0f, 1.9f, 2.3f), -24, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.localScale = Vector3.one * 3.6f;
            Prims.PointLight(r, new Vector3(5.6f, 3.6f, 1.2f), new Color(1f, 0.85f, 0.6f), 5f, 1.2f); // the hanging lamp

            // Night: moonlight through the painted window.
            moonLight = Prims.PointLight(r, new Vector3(0.2f, 2.3f, 1.6f), moonColor, 6f, 2.2f);
            moonLight.enabled = false;
            moonBeam = InkArt.Add("MoonBeam", r, InkArt.Glow(), new Vector3(0.6f, 1.4f, 2.0f), -6, new Color(moonColor.r, moonColor.g, moonColor.b, 0.22f));
            moonBeam.transform.localScale = new Vector3(2.4f, 4.2f, 1f);
            moonBeam.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            moonBeam.enabled = false;

            // Calendar (MON 1...), on the kitchen wall by the door frame.
            if (calendarSprite != null)
            {
                // The drawn tear-off calendar; the day is written on its blank sheet.
                const float calH = 1.0f;
                var cal = InkArt.Add("Calendar", r, calendarSprite, new Vector3(2.6f, 2.5f, 2.47f), CalendarOrder);
                cal.transform.localScale = Vector3.one * (calH / (calendarSprite.rect.height / calendarSprite.pixelsPerUnit));
                paintedRenderers.Add(cal);
                calendarDay = Prims.Label(r, "MON", new Vector3(2.6f, 2.5f, 2.44f), 0.026f, new Color(0.7f, 0.12f, 0.1f));
                calendarNumber = Prims.Label(r, "1", new Vector3(2.6f, 2.2f, 2.44f), 0.05f, new Color(0.16f, 0.11f, 0.09f));
            }
            else
            {
                Prims.Box(r, "Calendar", new Vector3(2.6f, 2.5f, 2.47f), new Vector3(0.7f, 0.8f, 0.02f), new Color(0.95f, 0.92f, 0.85f));
                calendarDay = Prims.Label(r, "MON", new Vector3(2.6f, 2.65f, 2.44f), 0.028f, new Color(0.8f, 0.1f, 0.1f));
                calendarNumber = Prims.Label(r, "1", new Vector3(2.6f, 2.35f, 2.44f), 0.05f, Color.black);
            }
            SortCalendarText();

            if (bathDoor)
            {
                // Bathroom: its door (the wall between it and the bedroom) and a mirror.
                Hung(r, "BathDoor", -6.5f, 128, 634, 2.45f, -25);
                Hung(r, "Mirror", -7.9f, 144, 436, 2.5f, -30);
            }
            else
            {
                Prims.Box(r, "Mirror", new Vector3(-7.8f, 2.2f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.75f, 0.85f, 0.9f));
                Prims.Box(r, "Sink", new Vector3(-7.8f, 0.85f, 2.2f), new Vector3(0.7f, 0.15f, 0.5f), Color.white);
                Prims.Box(r, "SinkLeg", new Vector3(-7.8f, 0.4f, 2.3f), new Vector3(0.15f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f));
            }

            Foreground(r);
        }

        // ---------- Box placeholder ----------

        void BuildBoxes()
        {
            var r = transform;

            Room(r, -13f, -6.5f, new Color(0.6f, 0.62f, 0.6f), new Color(0.78f, 0.8f, 0.78f)); // bathroom
            Room(r, -6.5f, 1.8f, WoodFloor, new Color(0.52f, 0.58f, 0.68f));            // bedroom (Deniz's colours)
            Room(r, 1.8f, 10f, WoodFloor, new Color(0.85f, 0.78f, 0.6f));               // kitchen
            Room(r, 10f, 17f, WoodFloor, new Color(0.6f, 0.5f, 0.45f));                 // living room
            SideWall(r, -13f);
            SideWall(r, 17f);
            foreach (float x in new[] { -6.5f, 1.8f, 10f }) Divider(r, x, new Color(0.45f, 0.33f, 0.25f));

            // ---- Bedroom: Deniz's Home set (bed in the middle = where the hand lowers Edmund) ----
            Prims.Box(r, "WindowFrame", new Vector3(-0.6f, 2.6f, 2.48f), new Vector3(2.0f, 1.4f, 0.05f), new Color(0.9f, 0.9f, 0.88f));
            windowGlass = Prims.GlowBox(r, "WindowGlass", new Vector3(-0.6f, 2.6f, 2.45f), new Vector3(1.8f, 1.2f, 0.04f), DayGlass).GetComponent<Renderer>();
            // Night: purple moonlight spilling through the window, and a soft beam down to the floor.
            moonLight = Prims.PointLight(r, new Vector3(-0.6f, 2.3f, 1.6f), moonColor, 6f, 2.2f);
            moonLight.enabled = false;
            moonBeam = InkArt.Add("MoonBeam", r, InkArt.Glow(), new Vector3(-0.2f, 1.4f, 2.0f), -6, new Color(moonColor.r, moonColor.g, moonColor.b, 0.22f));
            moonBeam.transform.localScale = new Vector3(2.4f, 4.2f, 1f);
            moonBeam.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            moonBeam.enabled = false;
            Prims.Box(r, "WindowBar", new Vector3(-0.6f, 2.6f, 2.42f), new Vector3(0.05f, 1.2f, 0.03f), new Color(0.9f, 0.9f, 0.88f));

            Prims.Box(r, "BedFrame", new Vector3(-3.2f, 0.25f, 1.2f), new Vector3(2.4f, 0.5f, 1.4f), Wood);
            Prims.Box(r, "BedHead", new Vector3(-4.45f, 0.7f, 1.2f), new Vector3(0.12f, 1.4f, 1.4f), Wood);
            Prims.Box(r, "Mattress", new Vector3(-3.2f, 0.55f, 1.2f), new Vector3(2.3f, 0.2f, 1.3f), new Color(0.95f, 0.95f, 0.92f));
            Prims.Box(r, "Pillow", new Vector3(-4.0f, 0.72f, 1.2f), new Vector3(0.5f, 0.15f, 0.9f), Color.white);
            Prims.Box(r, "Blanket", new Vector3(-2.7f, 0.67f, 1.15f), new Vector3(1.5f, 0.06f, 1.35f), new Color(0.3f, 0.4f, 0.65f));

            Prims.Box(r, "Nightstand", new Vector3(-5.3f, 0.35f, 1.6f), new Vector3(0.6f, 0.7f, 0.6f), Wood);
            Prims.Box(r, "Clock", new Vector3(-5.3f, 0.8f, 1.5f), new Vector3(0.36f, 0.2f, 0.15f), new Color(0.15f, 0.15f, 0.15f));
            Prims.Label(r, "07:00", new Vector3(-5.3f, 0.8f, 1.42f), 0.02f, new Color(1f, 0.3f, 0.2f));

            Prims.Box(r, "Calendar", new Vector3(1.0f, 2.3f, 2.47f), new Vector3(0.7f, 0.8f, 0.02f), Color.white);
            calendarDay = Prims.Label(r, "MON", new Vector3(1.0f, 2.45f, 2.44f), 0.028f, new Color(0.8f, 0.1f, 0.1f));
            calendarNumber = Prims.Label(r, "1", new Vector3(1.0f, 2.15f, 2.44f), 0.05f, Color.black);
            SortCalendarText();

            // ---- Bathroom: mirror + sink (the shower station adds itself) ----
            Prims.Box(r, "Mirror", new Vector3(-7.8f, 2.2f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.75f, 0.85f, 0.9f));
            Prims.Box(r, "Sink", new Vector3(-7.8f, 0.85f, 2.2f), new Vector3(0.7f, 0.15f, 0.5f), Color.white);
            Prims.Box(r, "SinkLeg", new Vector3(-7.8f, 0.4f, 2.3f), new Vector3(0.15f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f));

            // ---- Kitchen: wall cabinets, fridge ----
            for (int i = 0; i < 3; i++)
                Prims.Box(r, "Cabinet", new Vector3(3.2f + i * 1.0f, 2.9f, 2.3f), new Vector3(0.9f, 0.8f, 0.5f), new Color(0.9f, 0.88f, 0.82f));
            Prims.Box(r, "Fridge", new Vector3(8.9f, 1.0f, 2.0f), new Vector3(0.9f, 2.0f, 0.8f), new Color(0.92f, 0.92f, 0.9f));
            Prims.Box(r, "FridgeHandle", new Vector3(8.55f, 1.2f, 1.58f), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.5f, 0.5f, 0.5f));

            // ---- Living room: picture, lamp, front door on the far right ----
            Prims.Box(r, "Frame", new Vector3(12.2f, 2.5f, 2.47f), new Vector3(1.0f, 0.75f, 0.03f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Picture", new Vector3(12.2f, 2.5f, 2.45f), new Vector3(0.85f, 0.6f, 0.02f), new Color(0.45f, 0.55f, 0.5f));
            Prims.Box(r, "LampPole", new Vector3(10.8f, 0.8f, 2.0f), new Vector3(0.05f, 1.6f, 0.05f), new Color(0.15f, 0.15f, 0.15f));
            Prims.GlowBox(r, "LampShade", new Vector3(10.8f, 1.75f, 2.0f), new Vector3(0.5f, 0.35f, 0.5f), new Color(1f, 0.9f, 0.7f), PrimitiveType.Cylinder);
            Prims.PointLight(r, new Vector3(10.8f, 1.7f, 1.5f), new Color(1f, 0.85f, 0.6f), 4f, 1.2f);

            FrontDoor = Door(r, "FrontDoor", 15.9f, new Color(0.5f, 0.35f, 0.25f));

            Foreground(r);
        }

        static void Foreground(Transform r)
        {
            var f = ForegroundRoot(r);

            // Living room: armchair back (bottom) + hanging lamp (top).
            Fore(f, "ArmchairBack", new Vector3(13f, 0.8f, ForeZ), new Vector3(1.7f, 1.9f, 0.6f), ForeDark);
            Fore(f, "ArmchairArmL", new Vector3(12.05f, 0.65f, ForeZ + 0.1f), new Vector3(0.35f, 1.5f, 0.7f), ForeDark);
            Fore(f, "ArmchairArmR", new Vector3(13.95f, 0.65f, ForeZ + 0.1f), new Vector3(0.35f, 1.5f, 0.7f), ForeDark);
            Fore(f, "LampCord", new Vector3(10.6f, 5.6f, ForeZ), new Vector3(0.03f, 3f, 0.03f), ForeDark);
            Fore(f, "LampShade", new Vector3(10.6f, 4.0f, ForeZ), new Vector3(0.9f, 0.45f, 0.9f), ForeDark, PrimitiveType.Cylinder);

            // Bathroom: laundry basket with a towel (bottom).
            Fore(f, "Basket", new Vector3(-9.3f, 0.75f, ForeZ), new Vector3(1.0f, 1.0f, 0.8f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Towel", new Vector3(-9.05f, 1.45f, ForeZ - 0.1f), new Vector3(0.6f, 0.5f, 0.15f), new Color(0.12f, 0.12f, 0.16f));

            // Bedroom: big potted plant (bottom left) + hanging plant (top right).
            Fore(f, "Pot", new Vector3(-6f, 0.55f, ForeZ), new Vector3(0.8f, 1.1f, 0.8f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Leaf1", new Vector3(-6.3f, 1.4f, ForeZ), new Vector3(0.9f, 0.45f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Leaf2", new Vector3(-5.6f, 1.5f, ForeZ - 0.1f), new Vector3(0.8f, 0.4f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Leaf3", new Vector3(-6f, 1.6f, ForeZ + 0.1f), new Vector3(0.6f, 0.5f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "PlantRope", new Vector3(0.6f, 5.4f, ForeZ), new Vector3(0.03f, 2.6f, 0.03f), ForeDark);
            Fore(f, "PlantBasket", new Vector3(0.6f, 4.0f, ForeZ), new Vector3(0.7f, 0.35f, 0.7f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "Trail1", new Vector3(0.35f, 3.75f, ForeZ - 0.1f), new Vector3(0.25f, 0.6f, 0.25f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Trail2", new Vector3(0.85f, 3.8f, ForeZ - 0.1f), new Vector3(0.25f, 0.45f, 0.25f), ForeLeaf, PrimitiveType.Sphere);

            // Kitchen: chair back (bottom) + hanging pans (top).
            Fore(f, "ChairPostL", new Vector3(3.9f, 0.8f, ForeZ), new Vector3(0.12f, 1.8f, 0.12f), ForeDark);
            Fore(f, "ChairPostR", new Vector3(4.8f, 0.8f, ForeZ), new Vector3(0.12f, 1.8f, 0.12f), ForeDark);
            Fore(f, "ChairRail", new Vector3(4.35f, 1.6f, ForeZ), new Vector3(1.0f, 0.18f, 0.12f), ForeDark);
            Fore(f, "ChairRail2", new Vector3(4.35f, 1.25f, ForeZ), new Vector3(0.9f, 0.1f, 0.1f), ForeDark);
            Fore(f, "PanRail", new Vector3(5.9f, 4.3f, ForeZ), new Vector3(1.8f, 0.07f, 0.07f), ForeDark);
            Fore(f, "Pan1", new Vector3(5.4f, 3.85f, ForeZ), new Vector3(0.55f, 0.04f, 0.55f), ForeDark, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Fore(f, "Pan2", new Vector3(6.4f, 3.9f, ForeZ), new Vector3(0.45f, 0.04f, 0.45f), ForeDark, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Fore(f, "Ladle", new Vector3(5.9f, 3.95f, ForeZ), new Vector3(0.05f, 0.6f, 0.05f), ForeDark);
        }
    }
}

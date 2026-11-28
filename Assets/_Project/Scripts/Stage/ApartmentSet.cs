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
            if (moonBeam != null) moonBeam.enabled = night;
        }
        [SerializeField, HideInInspector] TextMesh calendarDay, calendarNumber;

        static readonly string[] DayNames = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };

        /// <summary>Day 1 = Monday the 1st.</summary>
        public void SetDay(int day)
        {
            if (calendarDay != null) calendarDay.text = DayNames[(day - 1) % 7];
            if (calendarNumber != null) calendarNumber.text = day.ToString();
        }

        void Reset() { minX = -13f; maxX = 17f; landingX = -2.2f; exitOnLeft = false; }

        protected override void Build()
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

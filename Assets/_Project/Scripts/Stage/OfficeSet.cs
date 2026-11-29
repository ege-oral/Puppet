using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder office (Deniz's box style, cold fluorescent light). No tasks yet: it exists so
    /// the set change can be tested. Edmund lands at his own desk in the middle; Grimsby's door is
    /// on the right, the exit door on the far right.
    ///   open-plan -14..6 | Grimsby's corner 6..14
    /// </summary>
    public class OfficeSet : StageSet
    {
        static readonly Color Carpet = new(0.33f, 0.35f, 0.4f);
        static readonly Color WallGreen = new(0.62f, 0.66f, 0.6f);
        static readonly Color Fabric = new(0.45f, 0.5f, 0.58f);
        static readonly Color DeskTop = new(0.72f, 0.66f, 0.56f);
        static readonly Color Metal = new(0.55f, 0.56f, 0.58f);
        static readonly Color Screen = new(0.55f, 0.85f, 0.7f);

        [field: SerializeField, HideInInspector] public Transform ExitDoor { get; private set; }
        /// <summary>Where Edmund stands to type Grimsby's memos (his own desk).</summary>
        [field: SerializeField, HideInInspector] public Transform TypewriterSpot { get; private set; }
        /// <summary>Where Edmund stands to sign Grimsby's papers (in front of the big desk).</summary>
        [field: SerializeField, HideInInspector] public Transform SignSpot { get; private set; }
        /// <summary>Where Edmund stands at Grimsby's locked cabinet (Day 2 forgery).</summary>
        [field: SerializeField, HideInInspector] public Transform CabinetSpot { get; private set; }
        /// <summary>The cabinet's two door pivots (they swing open).</summary>
        [field: SerializeField, HideInInspector] public Transform[] CabinetDoors { get; private set; }
        /// <summary>Grimsby's silver scissors, hanging inside the cabinet (NOT the window pair).</summary>
        [field: SerializeField, HideInInspector] public Transform SilverScissors { get; private set; }
        /// <summary>Where Edmund stands at Grimsby's computer (Day 2: the runaway cursor).</summary>
        [field: SerializeField, HideInInspector] public Transform ComputerSpot { get; private set; }
        /// <summary>Grimsby's hat on the desk: he's out (Day 2).</summary>
        [field: SerializeField, HideInInspector] public Transform AwayHat { get; private set; }
        /// <summary>Mr. Grimsby's puppet, behind his desk.</summary>
        [field: SerializeField, HideInInspector] public Transform Grimsby { get; private set; }
        /// <summary>Grimsby stands behind his desk (local x).</summary>
        public float GrimsbyX => 10.3f;

        void Reset()
        {
            minX = -14f; maxX = 14f; landingX = -5f;
            background = new Color(0.05f, 0.06f, 0.07f);
            ambient = new Color(0.42f, 0.46f, 0.5f);
            sunColor = new Color(0.88f, 0.95f, 1f);
            sunIntensity = 0.9f;
        }

        [Header("Painted art (Deniz's BG_Office + BG_ManagerRoom, cut by Tools/cut_painting.py)")]
        public bool painted = true;
        public List<Sprite> paintedSprites = new();
        public List<Sprite> managerSprites = new();
        public Texture2D paintedFloor;
        [Tooltip("Deniz's Boss drawing (1024x1536 canvas).")]
        public Sprite grimsbySprite;
        [Tooltip("Deniz's coworker puppets (1024x1536 canvases, strings drawn to the top edge).")]
        public List<Sprite> coworkerSprites = new();
        [Tooltip("Grimsby's computer (Assets/_Game/Art/Props/Prop_ManagerMonitor.png); a box when empty.")]
        public Sprite monitorSprite;
        [Tooltip("The exit door in Grimsby's corner (Office_ExitDoor.png): closed, straight on. Empty = the door cut from his room's painting.")]
        public Sprite exitDoorSprite;
        [Tooltip("World height of the drawn exit door (frame included), standing on the floor.")]
        public float exitDoorHeight = 2.75f;
        [Tooltip("The glass partition between the open office and Grimsby's corner (Prop_OfficePartition.png).")]
        public Sprite partitionSprite;
        [Tooltip("Grimsby's corner reuses the office wallpaper, warmer and darker.")]
        public Color grimsbyWallTint = new(0.8f, 0.62f, 0.52f);
        /// <summary>The painted safe in front of the box cabinet: it fades out as the cabinet opens.</summary>
        [field: SerializeField, HideInInspector] public SpriteRenderer SafeFront { get; private set; }

        [Header("Grimsby's desk (Vintage Desk Writing Essentials, cut by Tools/cut_props.py)")]
        public Sprite letterStackArt, inkwellArt, nameplateArt;

        [Tooltip("The scissors drawing (Art/Props/Prop_Scissors_Grey.png): Grimsby's pair in the safe, tinted silver.")]
        public Sprite scissorsSprite;

        Sprite P(string n) => paintedSprites.Find(x => x != null && x.name == n);
        Sprite M(string n) => managerSprites.Find(x => x != null && x.name == n);
        bool IsPainted => painted && P("Wall") != null && paintedFloor != null;

        protected override void Awake()
        {
            base.Awake();
            // The silver pair in the safe: the drawn scissors over the box placeholder.
            if (scissorsSprite != null && SilverScissors != null)
                StreetSet.DrawScissors(SilverScissors, StreetSet.Greyscale(scissorsSprite), StreetSet.Silver);
            // Coworkers come alive at Play (painted-rope strings, heads that watch Edmund from Day 2).
            foreach (Transform c in transform)
                if (c.name.StartsWith("Coworker ") && c.GetComponent<CoworkerPuppet>() == null)
                    c.gameObject.AddComponent<CoworkerPuppet>();
        }

        protected override void Build()
        {
            var r = transform;
            if (IsPainted) PaintedDecor(r);
            else BoxDecor(r);
            Gameplay(r, IsPainted);
        }

        // ---------- Painted decor ----------
        // Office pieces: 131.7 px/unit puts the painting's floor line (y 606) at the 4.6-unit wall
        // height. Grimsby's furniture: 182.7 px/unit (his room's 632 px wall, at 3/4 size so his desk
        // and safe fit his corner).
        const float OfficePpu = 131.7f, OfficeFloorPy = 606f, ManagerPpu = 182.7f, ManagerFloorPy = 632f;

        SpriteRenderer Card(Transform parent, Sprite sp, string name, Vector3 pos, int order)
        {
            var sr = InkArt.Add(name, parent, sp, pos, order);
            return sr;
        }

        SpriteRenderer OHung(Transform r, string n, float x, float top, float bottom, float z, int order) =>
            Card(r, P(n), n, new Vector3(x, (OfficeFloorPy - (top + bottom) * 0.5f) / OfficePpu, z), order);
        SpriteRenderer OStand(Transform r, string n, float x, float top, float bottom, float z, int order) =>
            Card(r, P(n), n, new Vector3(x, (bottom - top) * 0.5f / OfficePpu, z), order);
        SpriteRenderer MHung(Transform r, string n, float x, float top, float bottom, float z, int order) =>
            Card(r, M(n), n, new Vector3(x, (ManagerFloorPy - (top + bottom) * 0.5f) / ManagerPpu, z), order);
        SpriteRenderer MStand(Transform r, string n, float x, float top, float bottom, float z, int order) =>
            Card(r, M(n), n, new Vector3(x, (bottom - top) * 0.5f / ManagerPpu, z), order);

        void PaintedDecor(Transform r)
        {
            Wing(r, -14f);
            Wing(r, 14f);
            if (partitionSprite != null)
            {
                // The glass partition into Grimsby's corner (the dark close post stays: it sells the depth).
                const float pw = 2.4f;
                float k = pw / (partitionSprite.rect.width / partitionSprite.pixelsPerUnit);
                float ph = partitionSprite.rect.height / partitionSprite.pixelsPerUnit * k;
                var part = InkArt.Add("Partition", r, partitionSprite, new Vector3(6f, ph * 0.5f, 2.4f), -29);
                part.transform.localScale = Vector3.one * k;
                Prims.Box(r, "PostFront", new Vector3(6f, WallH * 0.5f, -1.4f), new Vector3(0.3f, WallH + 1f, 0.3f), new Color(0.1f, 0.08f, 0.06f));
            }
            else Divider(r, 6f, new Color(0.3f, 0.22f, 0.15f));

            // Painted floorboards along the whole office (unlit: Deniz's colours).
            var floor = Prims.Box(r, "PaintedFloor", new Vector3(0f, -0.05f, -1f), new Vector3(28f, 0.1f, 12f), Color.white);
            var fr = floor.GetComponent<Renderer>();
            var fm = new Material(Prims.Glow(Color.white)) { name = "Painted Office Floor" };
            fm.SetTexture("_BaseMap", paintedFloor);
            fm.SetTextureScale("_BaseMap", new Vector2(28f / (paintedFloor.width / OfficePpu), 12f / (paintedFloor.height / OfficePpu) * 0.5f));
            fr.sharedMaterial = fm;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The wallpaper: open-plan, and Grimsby's corner warmer/darker.
            var wall = Card(r, P("Wall"), "Wall", new Vector3(-4f, WallH * 0.5f, 2.56f), -40);
            wall.drawMode = SpriteDrawMode.Tiled;
            wall.size = new Vector2(20f, WallH);
            var gwall = Card(r, P("Wall"), "GrimsbyWall", new Vector3(10f, WallH * 0.5f, 2.56f), -40);
            gwall.drawMode = SpriteDrawMode.Tiled;
            gwall.size = new Vector2(8f, WallH);
            gwall.color = grimsbyWallTint;

            // ---- Open-plan: three windows with lamps, the notice board, clock, plant shelf ----
            float[] wx = { -11f, -6.5f, -2f };
            for (int i = 0; i < 3; i++)
            {
                OHung(r, "Window" + (i + 1), wx[i], 216, 438, 2.5f, -30);
                OHung(r, "Lamp" + (i + 1), wx[i] + 0.25f, 104, 190, 2.0f, -26);
            }
            OHung(r, "Board", -8.75f, 272, 360, 2.5f, -30);
            OHung(r, "Clock", 2.2f, 218, 298, 2.5f, -30);
            OHung(r, "PlantShelf", 3.7f, 290, 424, 2.45f, -29);
            // Desk clusters (Edmund's is the one at x 0), filing, the side doors, a plant.
            OStand(r, "Desks1", -10f, 396, 618, 1.6f, -22);
            OStand(r, "Desks2", -5f, 396, 618, 1.6f, -22);
            OStand(r, "Desks3", 0f, 396, 618, 1.6f, -22);
            OStand(r, "FilingL", -12.1f, 350, 610, 2.0f, -24);
            OStand(r, "ExitDoor", -13.35f, 300, 606, 2.45f, -28);
            OStand(r, "PlantL", -12.95f, 456, 612, 1.2f, -20);
            OStand(r, "Door", 4.6f, 236, 606, 2.45f, -28);

            // ---- Grimsby's corner (his room's furniture) ----
            MHung(r, "Window", 10f, 0, 472, 2.5f, -30);          // the window with his chair peeking up
            MStand(r, "DeskFront", 10f, 492, 664, 1.0f, -18);    // in front of him
            SafeFront = MStand(r, "Safe", 7f, 106, 638, 1.55f, -19);
            MHung(r, "Certificate", 8.2f, 168, 312, 2.5f, -30);
            MHung(r, "Sconce", 11.9f, 186, 304, 2.45f, -29);
            MStand(r, "CoatStand", 11.95f, 288, 650, 1.8f, -23);
            Prims.PointLight(r, new Vector3(11.9f, 2.2f, 1.8f), new Color(1f, 0.8f, 0.55f), 4f, 1.2f);

            // Coworkers: Deniz's puppets on strings, standing by their desks (strings run up out of frame).
            float[] cx = { -11.3f, -7.6f, 2.6f }; // clear of Edmund's landing (-5) and his desk (0)
            for (int i = 0; i < coworkerSprites.Count && i < cx.Length; i++)
                if (coworkerSprites[i] != null) Coworker(r, coworkerSprites[i], new Vector3(cx[i], 0f, 1.15f), i);
        }

        // String columns at the top edge of the coworker canvases (px, 1024 wide).
        static readonly float[] CoworkerStrings = { 250f, 414f, 514f, 621f, 765f };
        static readonly float[] Coworker3Strings = { 294.5f, 405f, 520.5f, 619f, 727f };
        const float CharacterPpu = 545f;

        void Coworker(Transform r, Sprite sp, Vector3 pos, int i)
        {
            var root = new GameObject("Coworker " + (i + 1)).transform;
            root.SetParent(r, false);
            root.localPosition = pos;
            float h = sp.rect.height / CharacterPpu, w = sp.rect.width / CharacterPpu;
            var sr = InkArt.Add("Puppet", root, sp, new Vector3(0f, h * 0.5f, 0f), -15);
            sr.transform.localScale = Vector3.one * (sp.pixelsPerUnit / CharacterPpu); // Deniz's import stays as it is
            // Extend the painted strings up into the dark.
            foreach (float px in sp.name == "Coworker3" ? Coworker3Strings : CoworkerStrings)
                Prims.Box(root, "String", new Vector3((px / sp.rect.width - 0.5f) * w, h + 2.5f, 0.02f), new Vector3(0.012f, 5f, 0.012f), new Color(0.55f, 0.47f, 0.36f));
        }

        Transform GrimsbySprite(Transform r, Vector3 pos)
        {
            var root = new GameObject("Mr. Grimsby").transform;
            root.SetParent(r, false);
            root.localPosition = pos;
            const float ppu = 565f; // 1525 px tall figure -> 2.7 units
            float h = grimsbySprite.rect.height / ppu;
            InkArt.Add("Puppet", root, grimsbySprite, new Vector3(0f, h * 0.5f, 0f), -20) // behind the desk front (-18), in front of his window (-30)
                .transform.localScale = Vector3.one * (grimsbySprite.pixelsPerUnit / ppu);
            // He's a puppet too: strings from his shoulders and head, up out of frame.
            foreach (float sx in new[] { -0.38f, 0f, 0.38f })
                Prims.Box(root, "String", new Vector3(sx, h - 0.1f + 3f, 0.02f), new Vector3(0.012f, 6f, 0.012f), new Color(0.55f, 0.47f, 0.36f));
            return root;
        }

        /// <summary>Swap the painted, half-open exit door for the drawn closed one (works on a set already
        /// in the scene: the old door is switched off, kept; re-running replaces the drawing).</summary>
        public void ApplyExitDoor()
        {
            if (exitDoorSprite == null || ExitDoor == null) return;
            var old = ExitDoor.Find("MDoor");
            if (old != null) old.gameObject.SetActive(false);
            var prev = ExitDoor.Find("DoorArt");
            if (prev != null) DestroyImmediate(prev.gameObject);
            float k = exitDoorHeight / (exitDoorSprite.rect.height / exitDoorSprite.pixelsPerUnit);
            var sr = InkArt.Add("DoorArt", ExitDoor, exitDoorSprite, new Vector3(0f, exitDoorHeight * 0.5f, 2.45f), -28);
            sr.transform.localScale = Vector3.one * k;
        }

        // ---------- Box decor (placeholder) ----------

        void BoxDecor(Transform r)
        {
            Room(r, -14f, 6f, Carpet, WallGreen);
            Room(r, 6f, 14f, new Color(0.4f, 0.3f, 0.24f), new Color(0.55f, 0.45f, 0.38f)); // Grimsby's: wood + warmer
            SideWall(r, -14f);
            SideWall(r, 14f);
            Divider(r, 6f, new Color(0.4f, 0.42f, 0.45f));

            foreach (float x in new[] { -11f, -6.5f, -2f })
            {
                Prims.Box(r, "WindowFrame", new Vector3(x, 2.7f, 2.48f), new Vector3(1.6f, 2.0f, 0.05f), Metal);
                Prims.GlowBox(r, "WindowGlass", new Vector3(x, 2.7f, 2.45f), new Vector3(1.45f, 1.85f, 0.04f), new Color(0.62f, 0.68f, 0.74f));
            }
            for (float x = -12f; x <= 4f; x += 4f)
                Prims.GlowBox(r, "Tube", new Vector3(x, 4.4f, 1.2f), new Vector3(2.2f, 0.08f, 0.25f), new Color(0.92f, 0.98f, 1f));
            Prims.Box(r, "Clock", new Vector3(2.2f, 3.6f, 2.47f), new Vector3(0.7f, 0.02f, 0.7f), Color.white, PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Label(r, "09:00", new Vector3(2.2f, 3.6f, 2.4f), 0.022f, new Color(0.15f, 0.15f, 0.15f));
            foreach (float x in new[] { -10f, -5f, 0f })
            {
                Prims.Box(r, "Partition", new Vector3(x, 0.75f, 2.0f), new Vector3(3.6f, 1.5f, 0.1f), Fabric);
                Prims.Box(r, "PartitionSide", new Vector3(x - 1.8f, 0.75f, 1.4f), new Vector3(0.1f, 1.5f, 1.2f), Fabric);
                Prims.Box(r, "Desk", new Vector3(x, 0.78f, 1.4f), new Vector3(2.4f, 0.08f, 1.0f), DeskTop);
                Prims.Box(r, "DeskLeg", new Vector3(x - 1.1f, 0.38f, 1.4f), new Vector3(0.08f, 0.76f, 0.9f), Metal);
                Prims.Box(r, "DeskLeg", new Vector3(x + 1.1f, 0.38f, 1.4f), new Vector3(0.08f, 0.76f, 0.9f), Metal);
                Prims.Box(r, "Monitor", new Vector3(x, 1.2f, 1.7f), new Vector3(0.8f, 0.55f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
                Prims.GlowBox(r, "Screen", new Vector3(x, 1.2f, 1.65f), new Vector3(0.7f, 0.45f, 0.02f), Screen);
                Prims.Box(r, "Stand", new Vector3(x, 0.92f, 1.75f), new Vector3(0.08f, 0.2f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
            }
            // Edmund's own desk (the middle one): a typewriter with a memo in it, and a sad little plant.
            Prims.Box(r, "Typewriter", new Vector3(-0.4f, 0.92f, 1.2f), new Vector3(0.7f, 0.22f, 0.5f), new Color(0.12f, 0.12f, 0.13f));
            Prims.Box(r, "Roller", new Vector3(-0.4f, 1.07f, 1.35f), new Vector3(0.75f, 0.08f, 0.08f), new Color(0.2f, 0.2f, 0.22f));
            Prims.Box(r, "MemoSheet", new Vector3(-0.4f, 1.25f, 1.38f), new Vector3(0.4f, 0.32f, 0.01f), new Color(0.96f, 0.92f, 0.82f));
            Prims.Box(r, "Pot", new Vector3(0.9f, 0.9f, 1.5f), new Vector3(0.18f, 0.18f, 0.18f), new Color(0.6f, 0.35f, 0.2f), PrimitiveType.Cylinder);
            Prims.Box(r, "Wilt", new Vector3(0.95f, 1.08f, 1.5f), new Vector3(0.22f, 0.12f, 0.12f), new Color(0.45f, 0.5f, 0.25f), PrimitiveType.Sphere);
            Prims.Box(r, "CoolerBase", new Vector3(-12.6f, 0.55f, 2.0f), new Vector3(0.5f, 1.1f, 0.5f), Metal);
            Prims.GlowBox(r, "CoolerJug", new Vector3(-12.6f, 1.35f, 2.0f), new Vector3(0.4f, 0.5f, 0.4f), new Color(0.6f, 0.8f, 0.95f), PrimitiveType.Cylinder);
            for (int i = 0; i < 2; i++)
                Prims.Box(r, "Filing", new Vector3(4.2f + i * 0.7f, 0.65f, 2.1f), new Vector3(0.6f, 1.3f, 0.6f), Metal);
            // Grimsby's corner: big desk, leather chair back, a portrait.
            Prims.Box(r, "BigDesk", new Vector3(10f, 0.8f, 1.5f), new Vector3(2.8f, 0.12f, 1.2f), new Color(0.35f, 0.22f, 0.14f));
            Prims.Box(r, "BigDeskFront", new Vector3(10f, 0.4f, 0.95f), new Vector3(2.8f, 0.8f, 0.08f), new Color(0.3f, 0.19f, 0.12f));
            Prims.Box(r, "Throne", new Vector3(10f, 1.4f, 2.1f), new Vector3(1.0f, 1.6f, 0.3f), new Color(0.25f, 0.1f, 0.1f));
            Prims.Box(r, "Frame", new Vector3(8f, 2.9f, 2.47f), new Vector3(1.1f, 0.8f, 0.03f), new Color(0.8f, 0.65f, 0.3f));
            Prims.Box(r, "Portrait", new Vector3(8f, 2.9f, 2.45f), new Vector3(0.95f, 0.65f, 0.02f), new Color(0.3f, 0.25f, 0.22f));
        }

        // ---------- What the tasks need (both looks) ----------

        void Gameplay(Transform r, bool paintedLook)
        {
            float lift = paintedLook ? 0.1f : 0f; // the painted desk top sits a little higher
            TypewriterSpot = Spot(r, "TypewriterSpot", 0f);
            SignSpot = Spot(r, "SignSpot", 8.9f);
            if (letterStackArt != null && inkwellArt != null)
            {
                DeskProp(r, "Letters", letterStackArt, 9.1f, 0.78f);   // tied letters waiting for his signature
                DeskProp(r, "Inkwell", inkwellArt, 9.72f, 0.38f);        // ink and quill
            }
            else
            {
                for (int i = 0; i < 4; i++) // a stack of papers waiting for his signature
                    Prims.Box(r, "Papers", new Vector3(9.2f, 0.88f + lift + i * 0.03f, 1.3f - lift * 3f), new Vector3(0.45f, 0.02f, 0.32f), new Color(0.96f, 0.92f, 0.82f))
                        .localRotation = Quaternion.Euler(0f, i * 7f, 0f);
                Prims.Box(r, "InkPot", new Vector3(9.6f, 0.93f + lift, 1.4f - lift * 3f), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.1f, 0.1f, 0.2f), PrimitiveType.Cylinder);
                Prims.Box(r, "Quill", new Vector3(9.62f, 1.08f + lift, 1.4f - lift * 3f), new Vector3(0.02f, 0.3f, 0.06f), new Color(0.95f, 0.95f, 0.92f))
                    .localRotation = Quaternion.Euler(0f, 0f, -20f);
            }
            BuildCabinet(r, 7.0f);
            AwayHat = new GameObject("AwayHat").transform; // his top hat left on the desk: he's out
            AwayHat.SetParent(r, false);
            Prims.Box(AwayHat, "Brim", new Vector3(9.6f, 0.88f + lift, 1.0f - lift), new Vector3(0.5f, 0.03f, 0.4f), new Color(0.08f, 0.08f, 0.09f));
            Prims.Box(AwayHat, "Top", new Vector3(9.6f, 1.08f + lift, 1.0f - lift), new Vector3(0.34f, 0.4f, 0.3f), new Color(0.08f, 0.08f, 0.09f));
            AwayHat.gameObject.SetActive(false);
            // Grimsby's own computer (box until there's art), on the right of his desk.
            ComputerSpot = Spot(r, "ComputerSpot", 11.0f);
            if (paintedLook && monitorSprite != null)
            {
                // The drawn beige computer standing on his desk.
                const float monH = 1.05f;
                var mon = InkArt.Add("GMonitor", r, monitorSprite, new Vector3(11.0f, 0.86f + lift + monH * 0.5f, 1.3f), -19);
                mon.transform.localScale = Vector3.one * (monH / (monitorSprite.rect.height / monitorSprite.pixelsPerUnit));
            }
            else
            {
                Prims.Box(r, "GMonitor", new Vector3(11.0f, 1.2f + lift, 1.7f), new Vector3(0.8f, 0.55f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
                Prims.GlowBox(r, "GScreen", new Vector3(11.0f, 1.2f + lift, 1.65f), new Vector3(0.7f, 0.45f, 0.02f), new Color(0.2f, 0.35f, 0.75f));
                Prims.Box(r, "GStand", new Vector3(11.0f, 0.95f + lift, 1.75f), new Vector3(0.08f, 0.2f, 0.08f), new Color(0.15f, 0.15f, 0.16f));
            }
            if (nameplateArt != null)
            {
                var plate = DeskProp(r, "Nameplate", nameplateArt, 10.05f, 0.95f);
                // The name on its brass plate (the plate sits a little above the drawing's middle).
                var lp = plate.transform.localPosition;
                Prims.Label(r, "T. GRIMSBY", new Vector3(10.05f, lp.y + plate.bounds.size.y * 0.13f, DeskPropZ - 0.02f), 0.01f, new Color(0.2f, 0.12f, 0.05f));
            }
            else
            {
                Prims.Box(r, "Nameplate", new Vector3(10f, 0.95f, 0.88f), new Vector3(0.9f, 0.16f, 0.04f), new Color(0.85f, 0.7f, 0.3f));
                Prims.Label(r, "T. GRIMSBY", new Vector3(10f, 0.95f, 0.85f), 0.012f, new Color(0.2f, 0.12f, 0.05f));
            }

            Grimsby = paintedLook && grimsbySprite != null
                ? GrimsbySprite(r, new Vector3(GrimsbyX, 0f, 1.45f))
                : NpcPuppet.Grimsby(r, new Vector3(GrimsbyX, 0.1f, 1.75f));

            if (paintedLook && M("MDoor") != null)
            {
                ExitDoor = new GameObject("ExitDoor").transform;
                ExitDoor.SetParent(r, false);
                ExitDoor.localPosition = new Vector3(12.7f, 0f, 0f);
                MStand(ExitDoor, "MDoor", 0f, 172, 668, 2.45f, -28);
                var glow = InkArt.Add("Glow", ExitDoor, InkArt.Glow(), new Vector3(0f, 1.4f, 2.3f), -24, new Color(1f, 0.85f, 0.5f, 0f));
                glow.transform.localScale = Vector3.one * 3f;
                ApplyExitDoor();
            }
            else ExitDoor = Door(r, "ExitDoor", 12.7f, new Color(0.4f, 0.42f, 0.45f));

            // Close-up foreground.
            var f = ForegroundRoot(r);
            Fore(f, "PrinterBody", new Vector3(-9f, 0.8f, ForeZ), new Vector3(1.4f, 1.8f, 0.9f), ForeDark);
            Fore(f, "PrinterTray", new Vector3(-9f, 1.75f, ForeZ - 0.2f), new Vector3(1.0f, 0.06f, 0.6f), ForeDark);
            Fore(f, "TubeCord", new Vector3(-5f, 5.6f, ForeZ), new Vector3(0.03f, 3f, 0.03f), ForeDark);
            Fore(f, "CloseTube", new Vector3(-5f, 4.05f, ForeZ), new Vector3(2.2f, 0.14f, 0.3f), ForeDark);
            Fore(f, "ChairBack", new Vector3(-1.5f, 0.9f, ForeZ), new Vector3(1.2f, 1.6f, 0.3f), ForeDark);
            Fore(f, "PlantPot", new Vector3(3.5f, 0.55f, ForeZ), new Vector3(0.7f, 1.1f, 0.7f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "PlantLeaf", new Vector3(3.5f, 1.45f, ForeZ), new Vector3(1.0f, 0.5f, 0.5f), ForeLeaf, PrimitiveType.Sphere);
            Fore(f, "Fan", new Vector3(7.5f, 4.1f, ForeZ), new Vector3(1.6f, 0.06f, 0.25f), ForeDark);
        }

        // Grimsby's tall cabinet: dark wood, a brass signature plate instead of a keyhole.
        void BuildCabinet(Transform r, float x)
        {
            var wood = new Color(0.28f, 0.17f, 0.11f);
            CabinetSpot = Spot(r, "CabinetSpot", x + 0.95f); // beside it, so the doors and the scissors stay in view
            Prims.Box(r, "CabinetBack", new Vector3(x, 1.05f, 2.3f), new Vector3(1.1f, 2.1f, 0.05f), Prims.Shade(wood, 0.6f));
            Prims.Box(r, "CabinetSideL", new Vector3(x - 0.55f, 1.05f, 2.0f), new Vector3(0.05f, 2.1f, 0.6f), wood);
            Prims.Box(r, "CabinetSideR", new Vector3(x + 0.55f, 1.05f, 2.0f), new Vector3(0.05f, 2.1f, 0.6f), wood);
            Prims.Box(r, "CabinetTop", new Vector3(x, 2.12f, 2.0f), new Vector3(1.2f, 0.08f, 0.65f), Prims.Shade(wood, 0.8f));
            Prims.Box(r, "CabinetFloor", new Vector3(x, 0.02f, 2.0f), new Vector3(1.1f, 0.04f, 0.6f), wood);
            // Inside: a velvet back and the silver scissors on a hook.
            Prims.Box(r, "Velvet", new Vector3(x, 1.2f, 2.26f), new Vector3(0.95f, 1.5f, 0.02f), new Color(0.25f, 0.06f, 0.1f));
            SilverScissors = GrimsbyScissors(r, new Vector3(x, 1.25f, 2.15f));

            CabinetDoors = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var pivot = new GameObject(i == 0 ? "DoorL" : "DoorR").transform; // hinges on the outer edges
                pivot.SetParent(r, false);
                pivot.localPosition = new Vector3(x + side * 0.55f, 0f, 1.7f);
                Prims.Box(pivot, "Panel", new Vector3(-side * 0.275f, 1.05f, 0f), new Vector3(0.54f, 2.0f, 0.05f), wood);
                Prims.Box(pivot, "Inset", new Vector3(-side * 0.275f, 1.1f, -0.03f), new Vector3(0.38f, 1.5f, 0.01f), Prims.Shade(wood, 1.2f));
                CabinetDoors[i] = pivot;
            }
            // The brass plate where a signature goes (it's "locked by signature").
            Prims.Box(CabinetDoors[1], "SignPlate", new Vector3(-0.27f, 1.0f, -0.05f), new Vector3(0.36f, 0.22f, 0.01f), new Color(0.85f, 0.7f, 0.3f));
            Prims.Box(CabinetDoors[1], "SignLine", new Vector3(-0.27f, 0.95f, -0.06f), new Vector3(0.26f, 0.01f, 0.01f), new Color(0.3f, 0.2f, 0.1f));
        }

        // Long slender silver blades, black handles and a red ribbon: clearly not the window pair.
        static Transform GrimsbyScissors(Transform parent, Vector3 pos)
        {
            var s = new GameObject("Grimsby's Scissors").transform;
            s.SetParent(parent, false);
            s.localPosition = pos;
            var steel = new Color(0.85f, 0.88f, 0.95f);
            var b1 = Prims.Box(s, "Blade", new Vector3(0f, 0.2f, 0f), new Vector3(0.04f, 0.75f, 0.02f), steel);
            b1.localRotation = Quaternion.Euler(0f, 0f, 8f);
            var b2 = Prims.Box(s, "Blade", new Vector3(0f, 0.2f, -0.01f), new Vector3(0.04f, 0.75f, 0.02f), steel);
            b2.localRotation = Quaternion.Euler(0f, 0f, -8f);
            var black = new Color(0.08f, 0.08f, 0.09f);
            Prims.Box(s, "RingL", new Vector3(-0.1f, -0.25f, 0f), new Vector3(0.16f, 0.02f, 0.2f), black, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Box(s, "RingR", new Vector3(0.1f, -0.25f, 0f), new Vector3(0.16f, 0.02f, 0.2f), black, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Box(s, "Pivot", new Vector3(0f, -0.1f, -0.02f), Vector3.one * 0.05f, new Color(0.9f, 0.75f, 0.3f), PrimitiveType.Sphere);
            Prims.Box(s, "Ribbon", new Vector3(0.12f, -0.42f, -0.01f), new Vector3(0.06f, 0.22f, 0.01f), new Color(0.75f, 0.1f, 0.12f))
                .localRotation = Quaternion.Euler(0f, 0f, 15f);
            return s;
        }

        // Drawn props standing on Grimsby's desk top, in front of him and the painted desk front.
        const float DeskTopY = 0.94f, DeskPropZ = 0.98f;
        public const int DeskPropOrder = -17;

        /// <summary>A drawn prop standing on Grimsby's desk, <paramref name="width"/> world units wide.</summary>
        public static SpriteRenderer DeskProp(Transform r, string name, Sprite sp, float x, float width)
        {
            float w = sp.rect.width / sp.pixelsPerUnit, h = sp.rect.height / sp.pixelsPerUnit, k = width / w;
            var sr = InkArt.Add(name, r, sp, new Vector3(x, DeskTopY + h * k * 0.5f, DeskPropZ), DeskPropOrder);
            sr.transform.localScale = Vector3.one * k;
            return sr;
        }

        static Transform Spot(Transform r, string name, float x)
        {
            var t = new GameObject(name).transform;
            t.SetParent(r, false);
            t.localPosition = new Vector3(x, 0f, 0f);
            return t;
        }
    }
}

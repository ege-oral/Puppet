using System.Collections.Generic;
using UnityEngine;

namespace Kukla
{
    public enum Location { Home, Office, StorageRoom, Street, Alley, ManagerRoom, EscapeRun, Outside }

    /// <summary>Kurulmuş bir mekân: noktalar, etkileşim objeleri, NPC'ler ve ışık ayarları.</summary>
    public class Set
    {
        public Location Loc;
        public Transform Root;
        public readonly Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
        public readonly Dictionary<string, Transform> Props = new Dictionary<string, Transform>();
        public readonly List<Puppet> Workers = new List<Puppet>();
        public readonly List<Vector3> Obstacles = new List<Vector3>(); // x, genişlik, yükseklik
        public Puppet Manager, Busker;
        public float CamMinX, CamMaxX, EndX;
        public float CamHeight = 2.7f, CamLook = 2.1f, CamDistance = 11f;
        public Color Bg = Color.black, Ambient = new Color(0.5f, 0.5f, 0.55f), Sun = Color.white;
        public float SunIntensity = 1f;
        public Vector3 SunEuler = new Vector3(45f, -30f, 0f);

        public Vector3 P(string key) => Points.TryGetValue(key, out var v) ? v : Vector3.zero;
    }

    /// <summary>Mekânları primitiflerden kurar. Her şey placeholder; sonra gerçek asset'lerle değiştirilebilir.</summary>
    public class WorldBuilder
    {
        Transform root;

        static readonly Color Skin = new Color(0.93f, 0.8f, 0.68f);
        static readonly Color[] Shirts =
        {
            new Color(0.75f, 0.78f, 0.82f), new Color(0.6f, 0.65f, 0.72f), new Color(0.7f, 0.7f, 0.66f),
            new Color(0.55f, 0.6f, 0.58f), new Color(0.78f, 0.74f, 0.7f),
        };

        public void Clear()
        {
            if (root != null) Object.Destroy(root.gameObject);
            root = null;
        }

        public Set Build(Location loc, GameState st)
        {
            Clear();
            root = new GameObject("Set_" + loc).transform;
            var s = new Set { Loc = loc, Root = root };
            switch (loc)
            {
                case Location.Home: Home(s, st); break;
                case Location.Office: Office(s, st); break;
                case Location.StorageRoom: Storage(s); break;
                case Location.Street: Street(s); break;
                case Location.Alley: Alley(s); break;
                case Location.ManagerRoom: ManagerRoom(s); break;
                case Location.EscapeRun: Escape(s); break;
                case Location.Outside: Outside(s); break;
            }
            return s;
        }

        // ---------------------------------------------------------------- Ortak parçalar

        static void Room(Set s, float minX, float maxX, Color floor, Color wall, float height = 4.6f)
        {
            float w = maxX - minX + 8f, cx = (minX + maxX) * 0.5f;
            Prims.Box(s.Root, "Floor", new Vector3(cx, -0.05f, 1.5f), new Vector3(w, 0.1f, 7f), floor);
            Prims.Box(s.Root, "Wall", new Vector3(cx, height * 0.5f, 2.6f), new Vector3(w, height, 0.2f), wall);
            Prims.Box(s.Root, "Baseboard", new Vector3(cx, 0.08f, 2.48f), new Vector3(w, 0.16f, 0.05f), Prims.Shade(wall, 0.65f));
        }

        static void Door(Set s, float x, Color c, string label, Color labelColor)
        {
            Prims.Box(s.Root, "DoorFrame", new Vector3(x, 1.15f, 2.47f), new Vector3(1.2f, 2.35f, 0.06f), Prims.Shade(c, 0.6f));
            Prims.Box(s.Root, "Door", new Vector3(x, 1.1f, 2.44f), new Vector3(1.0f, 2.2f, 0.06f), c);
            Prims.Box(s.Root, "Knob", new Vector3(x + 0.35f, 1.05f, 2.4f), Vector3.one * 0.08f, new Color(0.85f, 0.75f, 0.3f), PrimitiveType.Sphere);
            if (!string.IsNullOrEmpty(label))
            {
                Prims.GlowBox(s.Root, "Sign", new Vector3(x, 2.55f, 2.44f), new Vector3(1.3f, 0.32f, 0.04f), Prims.Shade(labelColor, 0.35f));
                Prims.Label(s.Root, label, new Vector3(x, 2.55f, 2.4f), 0.035f, labelColor);
            }
        }

        /// <summary>Kameraya bakan masa. Monitörün ekranı kuklaya (arkaya, +z) dönüktür.</summary>
        static Transform Desk(Set s, float x, Color screen, float y = 0f)
        {
            var wood = new Color(0.55f, 0.42f, 0.3f);
            Prims.Box(s.Root, "DeskTop", new Vector3(x, y + 0.75f, -0.7f), new Vector3(1.6f, 0.08f, 0.75f), wood);
            Prims.Box(s.Root, "DeskFront", new Vector3(x, y + 0.4f, -1.05f), new Vector3(1.6f, 0.7f, 0.05f), Prims.Shade(wood, 0.8f));
            Prims.Box(s.Root, "Stand", new Vector3(x, y + 0.86f, -0.8f), new Vector3(0.1f, 0.15f, 0.1f), Color.black);
            Prims.Box(s.Root, "Monitor", new Vector3(x, y + 1.12f, -0.8f), new Vector3(0.85f, 0.55f, 0.06f), new Color(0.1f, 0.1f, 0.11f));
            var scr = Prims.GlowBox(s.Root, "Screen", new Vector3(x, y + 1.12f, -0.765f), new Vector3(0.78f, 0.48f, 0.01f), screen);
            Prims.Box(s.Root, "Keyboard", new Vector3(x, y + 0.8f, -0.5f), new Vector3(0.6f, 0.02f, 0.18f), new Color(0.2f, 0.2f, 0.22f));
            Prims.Box(s.Root, "Seat", new Vector3(x, y + 0.46f, 0.3f), new Vector3(0.6f, 0.08f, 0.6f), new Color(0.12f, 0.12f, 0.14f));
            Prims.Box(s.Root, "SeatLeg", new Vector3(x, y + 0.22f, 0.3f), new Vector3(0.08f, 0.44f, 0.08f), new Color(0.3f, 0.3f, 0.3f));
            Prims.Box(s.Root, "SeatBack", new Vector3(x, y + 0.95f, 0.62f), new Vector3(0.6f, 0.9f, 0.08f), new Color(0.12f, 0.12f, 0.14f));
            return scr;
        }

        static Puppet Worker(Set s, Vector3 pos, int i, bool handsVisible, bool sitting)
        {
            var p = Puppet.Create("Calisan" + i, s.Root, Shirts[i % Shirts.Length], new Color(0.2f, 0.22f, 0.28f), Skin, true,
                new Color(0.3f, 0.3f, 0.35f), new Color(0.1f + 0.1f * (i % 3), 0.08f, 0.06f));
            p.transform.position = pos;
            p.SetSitInstant(sitting);
            p.StringsVisible = handsVisible;
            p.SnapHand();
            p.SetHandVisible(handsVisible);
            s.Workers.Add(p);
            return p;
        }

        // ---------------------------------------------------------------- Ev

        static void Home(Set s, GameState st)
        {
            s.Bg = new Color(0.08f, 0.07f, 0.1f);
            s.Ambient = new Color(0.45f, 0.42f, 0.5f);
            s.Sun = new Color(1f, 0.9f, 0.78f);
            s.SunIntensity = 1.0f;
            Room(s, -6f, 6f, new Color(0.42f, 0.3f, 0.22f), new Color(0.52f, 0.58f, 0.68f));

            Prims.Box(s.Root, "WindowFrame", new Vector3(-0.6f, 2.6f, 2.48f), new Vector3(2.0f, 1.4f, 0.05f), new Color(0.9f, 0.9f, 0.88f));
            Prims.GlowBox(s.Root, "WindowGlass", new Vector3(-0.6f, 2.6f, 2.45f), new Vector3(1.8f, 1.2f, 0.04f), new Color(0.72f, 0.85f, 1f));
            Prims.Box(s.Root, "WindowBar", new Vector3(-0.6f, 2.6f, 2.42f), new Vector3(0.05f, 1.2f, 0.03f), new Color(0.9f, 0.9f, 0.88f));

            var wood = new Color(0.4f, 0.27f, 0.18f);
            Prims.Box(s.Root, "BedFrame", new Vector3(-3.2f, 0.25f, 0.4f), new Vector3(2.4f, 0.5f, 1.4f), wood);
            Prims.Box(s.Root, "BedHead", new Vector3(-4.45f, 0.7f, 0.4f), new Vector3(0.12f, 1.4f, 1.4f), wood);
            Prims.Box(s.Root, "Mattress", new Vector3(-3.2f, 0.55f, 0.4f), new Vector3(2.3f, 0.2f, 1.3f), new Color(0.95f, 0.95f, 0.92f));
            Prims.Box(s.Root, "Pillow", new Vector3(-4.0f, 0.72f, 0.4f), new Vector3(0.5f, 0.15f, 0.9f), Color.white);
            Prims.Box(s.Root, "Blanket", new Vector3(-2.7f, 0.67f, 0.35f), new Vector3(1.5f, 0.06f, 1.35f), new Color(0.3f, 0.4f, 0.65f));

            Prims.Box(s.Root, "Nightstand", new Vector3(-5.1f, 0.35f, 0.6f), new Vector3(0.6f, 0.7f, 0.6f), wood);
            Prims.Box(s.Root, "Clock", new Vector3(-5.1f, 0.8f, 0.5f), new Vector3(0.36f, 0.2f, 0.15f), new Color(0.15f, 0.15f, 0.15f));
            Prims.Label(s.Root, "07:00", new Vector3(-5.1f, 0.8f, 0.42f), 0.02f, new Color(1f, 0.3f, 0.2f));

            Prims.Box(s.Root, "Counter", new Vector3(2.4f, 0.5f, 1.5f), new Vector3(2.2f, 1.0f, 0.8f), new Color(0.82f, 0.82f, 0.8f));
            Prims.Box(s.Root, "CoffeeMachine", new Vector3(2.2f, 1.28f, 1.45f), new Vector3(0.45f, 0.56f, 0.4f), new Color(0.15f, 0.12f, 0.12f));
            Prims.GlowBox(s.Root, "CoffeeLed", new Vector3(2.32f, 1.42f, 1.24f), Vector3.one * 0.04f, new Color(0.2f, 1f, 0.3f));
            Prims.Box(s.Root, "Cup", new Vector3(2.75f, 1.08f, 1.35f), new Vector3(0.14f, 0.16f, 0.14f), Color.white, PrimitiveType.Cylinder);

            Prims.Box(s.Root, "Calendar", new Vector3(1.0f, 2.3f, 2.47f), new Vector3(0.7f, 0.8f, 0.02f), Color.white);
            Prims.Label(s.Root, st.Day == 1 ? "PZT" : "SAL", new Vector3(1.0f, 2.45f, 2.44f), 0.028f, new Color(0.8f, 0.1f, 0.1f));
            Prims.Label(s.Root, st.Day == 1 ? "1" : "2", new Vector3(1.0f, 2.15f, 2.44f), 0.05f, Color.black);

            Door(s, 4.8f, new Color(0.5f, 0.35f, 0.25f), "", Color.white);

            s.Points["bed"] = new Vector3(-2.1f, 0.96f, 0f);
            s.Points["wake"] = new Vector3(-1.6f, 0f, 0f);
            s.Points["coffee"] = new Vector3(2.2f, 0f, 0f);
            s.Points["door"] = new Vector3(4.8f, 0f, 0f);
            s.CamMinX = -2f; s.CamMaxX = 2.4f;
        }

        // ---------------------------------------------------------------- Ofis

        static readonly float[] DeskXs = { -3.6f, -1.2f, 1.2f, 3.6f };
        const int PlayerDesk = 2;

        static void Office(Set s, GameState st)
        {
            s.Bg = new Color(0.1f, 0.1f, 0.12f);
            s.Ambient = new Color(0.55f, 0.56f, 0.6f);
            s.Sun = new Color(0.95f, 0.97f, 1f);
            s.SunIntensity = 0.9f;
            Room(s, -10f, 12f, new Color(0.3f, 0.33f, 0.38f), new Color(0.72f, 0.72f, 0.67f));
            for (float x = -9f; x <= 6f; x += 3f)
                Prims.GlowBox(s.Root, "CeilLight", new Vector3(x, 4.5f, 1.2f), new Vector3(1.6f, 0.06f, 0.4f), new Color(0.95f, 0.97f, 1f));

            Door(s, -9f, new Color(0.45f, 0.47f, 0.5f), "ÇIKIŞ", new Color(0.3f, 1f, 0.4f));
            Door(s, -6.5f, new Color(0.5f, 0.4f, 0.3f), "YEDEK MALZEME", new Color(1f, 0.85f, 0.5f));
            Prims.Box(s.Root, "Plant", new Vector3(-7.8f, 0.4f, 1.8f), new Vector3(0.4f, 0.8f, 0.4f), new Color(0.5f, 0.3f, 0.2f), PrimitiveType.Cylinder);
            Prims.Box(s.Root, "Leaves", new Vector3(-7.8f, 1.1f, 1.8f), Vector3.one * 0.8f, new Color(0.25f, 0.5f, 0.25f), PrimitiveType.Sphere);
            Prims.Box(s.Root, "Clock", new Vector3(0f, 3.4f, 2.48f), new Vector3(0.6f, 0.6f, 0.03f), Color.white, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);

            bool day2 = st.Day == 2;
            for (int i = 0; i < DeskXs.Length; i++)
            {
                var scr = Desk(s, DeskXs[i], new Color(0.4f, 0.9f, 0.55f));
                if (i == PlayerDesk) s.Props["screen"] = scr;
                else Worker(s, new Vector3(DeskXs[i], 0f, 0f), i, day2, true);
            }

            // Yöneticinin üst katı
            var stone = new Color(0.42f, 0.4f, 0.45f);
            Prims.Box(s.Root, "Platform", new Vector3(9.5f, 0.6f, 1.0f), new Vector3(5.0f, 1.2f, 3.2f), stone);
            for (int i = 0; i < 4; i++)
                Prims.Box(s.Root, "Step" + i, new Vector3(6.2f + i * 0.3f, 0.15f + i * 0.15f, 0.2f), new Vector3(0.3f, 0.3f + i * 0.3f, 1.2f), Prims.Shade(stone, 1.1f));
            Prims.Box(s.Root, "Rail", new Vector3(8.6f, 1.75f, -0.5f), new Vector3(3.2f, 0.06f, 0.06f), new Color(0.7f, 0.7f, 0.72f));
            Prims.Box(s.Root, "GlassWall", new Vector3(9.6f, 2.6f, 2.0f), new Vector3(4.6f, 2.8f, 0.08f), new Color(0.55f, 0.7f, 0.78f));
            Prims.Label(s.Root, "YÖNETİCİ", new Vector3(9.6f, 3.6f, 1.94f), 0.04f, new Color(0.15f, 0.15f, 0.2f));
            Prims.Box(s.Root, "MgrDoor", new Vector3(11.2f, 2.2f, 1.94f), new Vector3(0.9f, 2.0f, 0.06f), new Color(0.35f, 0.25f, 0.18f));

            var mgr = Puppet.Create("Yonetici", s.Root, new Color(0.12f, 0.14f, 0.25f), new Color(0.1f, 0.1f, 0.15f), Skin, false,
                new Color(0.8f, 0.1f, 0.1f), new Color(0.6f, 0.6f, 0.6f));
            mgr.transform.position = new Vector3(9.4f, 1.2f, 0.4f);
            s.Manager = mgr;

            s.Points["entrance"] = new Vector3(-9f, 0f, 0f);
            s.Points["storage"] = new Vector3(-6.5f, 0f, 0f);
            s.Points["desk"] = new Vector3(DeskXs[PlayerDesk], 0f, 0f);
            s.Points["deskL"] = new Vector3(DeskXs[0] + 0.9f, 0f, 0f);
            s.Points["stairs"] = new Vector3(5.6f, 0f, 0f);
            s.Points["mgrDoor"] = new Vector3(11.2f, 1.2f, 0.4f);
            s.CamMinX = -6.5f; s.CamMaxX = 8f;
        }

        // ---------------------------------------------------------------- Yedek malzeme odası

        static void Storage(Set s)
        {
            s.Bg = new Color(0.05f, 0.05f, 0.05f);
            s.Ambient = new Color(0.32f, 0.3f, 0.28f);
            s.Sun = new Color(1f, 0.85f, 0.6f);
            s.SunIntensity = 0.5f;
            Room(s, -4f, 4f, new Color(0.35f, 0.35f, 0.33f), new Color(0.48f, 0.5f, 0.43f), 3.8f);
            Prims.GlowBox(s.Root, "Bulb", new Vector3(0f, 3.4f, 0.8f), Vector3.one * 0.22f, new Color(1f, 0.9f, 0.6f), PrimitiveType.Sphere);
            Prims.Box(s.Root, "Cord", new Vector3(0f, 3.65f, 0.8f), new Vector3(0.02f, 0.4f, 0.02f), Color.black);
            Prims.PointLight(s.Root, new Vector3(0f, 3.2f, 0.2f), new Color(1f, 0.85f, 0.6f), 8f, 3f);

            var shelf = new Color(0.45f, 0.45f, 0.48f);
            var card = new Color(0.65f, 0.5f, 0.32f);
            foreach (float sx in new[] { -2.9f, 2.9f })
            {
                for (int k = 0; k < 2; k++)
                    Prims.Box(s.Root, "Post", new Vector3(sx + (k == 0 ? -0.7f : 0.7f), 1.4f, 1.9f), new Vector3(0.06f, 2.8f, 0.06f), shelf);
                for (int b = 0; b < 3; b++)
                {
                    float y = 0.5f + b * 0.9f;
                    Prims.Box(s.Root, "Board", new Vector3(sx, y, 1.9f), new Vector3(1.5f, 0.05f, 0.6f), shelf);
                    Prims.Box(s.Root, "Carton", new Vector3(sx - 0.3f + b * 0.15f, y + 0.22f, 1.9f), new Vector3(0.5f, 0.4f, 0.45f), Prims.Shade(card, 0.85f + b * 0.08f));
                    Prims.Box(s.Root, "Carton", new Vector3(sx + 0.4f, y + 0.15f, 1.85f), new Vector3(0.35f, 0.25f, 0.35f), card);
                }
            }

            var cab = new Color(0.4f, 0.45f, 0.38f);
            Prims.Box(s.Root, "Cabinet", new Vector3(0f, 1.0f, 1.9f), new Vector3(1.2f, 2.0f, 0.8f), cab);
            for (int i = 0; i < 4; i++)
            {
                float y = 1.68f - i * 0.45f;
                var d = Prims.Box(s.Root, "Drawer" + (i + 1), new Vector3(0f, y, 1.48f), new Vector3(1.05f, 0.38f, 0.08f), Prims.Shade(cab, 1.2f));
                Prims.Box(d, "Handle", new Vector3(0f, 0f, -0.8f), new Vector3(0.3f, 0.1f, 0.6f), new Color(0.8f, 0.8f, 0.8f));
                Prims.Label(d, (i + 1).ToString(), new Vector3(-0.38f, 0f, -0.7f), 0.03f, Color.white).transform.localScale =
                    new Vector3(1f / 1.05f, 1f / 0.38f, 1f);
                s.Props["drawer" + (i + 1)] = d;
            }

            s.Points["door"] = new Vector3(-3.2f, 0f, 0f);
            s.Points["cabinet"] = new Vector3(0.6f, 0f, 0f);
            s.CamMinX = -1f; s.CamMaxX = 1f;
            s.CamHeight = 2.3f; s.CamLook = 1.8f; s.CamDistance = 9f;
        }

        // ---------------------------------------------------------------- Sokak

        static void Street(Set s)
        {
            s.Bg = new Color(0.04f, 0.04f, 0.1f);
            s.Ambient = new Color(0.22f, 0.22f, 0.36f);
            s.Sun = new Color(0.55f, 0.6f, 0.9f);
            s.SunIntensity = 0.35f;

            float minX = -13f, maxX = 15f, cx = (minX + maxX) / 2f, w = maxX - minX + 8f;
            Prims.Box(s.Root, "Road", new Vector3(cx, -0.12f, -3f), new Vector3(w, 0.1f, 5f), new Color(0.12f, 0.12f, 0.14f));
            Prims.Box(s.Root, "Sidewalk", new Vector3(cx, -0.06f, 1.2f), new Vector3(w, 0.12f, 4f), new Color(0.38f, 0.38f, 0.4f));
            Prims.Box(s.Root, "Curb", new Vector3(cx, -0.04f, -0.75f), new Vector3(w, 0.14f, 0.12f), new Color(0.5f, 0.5f, 0.5f));

            var rng = new System.Random(3);
            for (float x = minX; x < maxX; x += 4.5f)
            {
                if (Mathf.Abs(x - 9.5f) < 2.2f) continue; // ara sokak boşluğu
                float h = 5f + (float)rng.NextDouble() * 3f;
                var col = Prims.Shade(new Color(0.42f, 0.25f, 0.22f), 0.7f + (float)rng.NextDouble() * 0.4f);
                Prims.Box(s.Root, "Building", new Vector3(x, h / 2f, 3.4f), new Vector3(4.3f, h, 1f), col);
                for (int wy = 0; wy < 3; wy++)
                for (int wx = 0; wx < 3; wx++)
                {
                    bool on = rng.NextDouble() < 0.45;
                    var wc = on ? new Color(1f, 0.85f, 0.5f) : new Color(0.1f, 0.1f, 0.15f);
                    Prims.GlowBox(s.Root, "Win", new Vector3(x - 1.2f + wx * 1.2f, 1.8f + wy * 1.3f, 2.88f), new Vector3(0.6f, 0.7f, 0.04f), wc);
                }
            }
            Prims.Box(s.Root, "AlleyDark", new Vector3(9.5f, 3f, 4.2f), new Vector3(2.4f, 6f, 0.4f), new Color(0.02f, 0.02f, 0.03f));
            Prims.Box(s.Root, "AlleyWallL", new Vector3(8.3f, 3f, 3.4f), new Vector3(0.1f, 6f, 1.6f), new Color(0.2f, 0.12f, 0.1f));
            Prims.Box(s.Root, "AlleyWallR", new Vector3(10.7f, 3f, 3.4f), new Vector3(0.1f, 6f, 1.6f), new Color(0.2f, 0.12f, 0.1f));

            foreach (float lx in new[] { -6f, 2f, 10f })
            {
                Prims.Box(s.Root, "Pole", new Vector3(lx, 1.6f, 1.8f), new Vector3(0.1f, 3.2f, 0.1f), new Color(0.1f, 0.1f, 0.1f));
                Prims.GlowBox(s.Root, "Lamp", new Vector3(lx, 3.25f, 1.6f), Vector3.one * 0.35f, new Color(1f, 0.8f, 0.45f), PrimitiveType.Sphere);
                Prims.PointLight(s.Root, new Vector3(lx, 3f, 0.8f), new Color(1f, 0.75f, 0.45f), 7f, 4f);
            }

            var busker = Puppet.Create("Calgici", s.Root, new Color(0.25f, 0.45f, 0.3f), new Color(0.35f, 0.25f, 0.18f), Skin, false,
                new Color(0.9f, 0.7f, 0.2f), new Color(0.35f, 0.2f, 0.1f));
            busker.transform.position = new Vector3(4.2f, 0f, 0.3f);
            var guitar = Prims.Empty(s.Root, "Guitar", new Vector3(4.2f, 1.1f, 0.05f));
            guitar.localRotation = Quaternion.Euler(0, 0, -35f);
            Prims.Box(guitar, "GBody", Vector3.zero, new Vector3(0.5f, 0.6f, 0.1f), new Color(0.6f, 0.35f, 0.15f));
            Prims.Box(guitar, "GHole", new Vector3(0, 0.05f, -0.055f), new Vector3(0.14f, 0.14f, 0.01f), Color.black, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
            Prims.Box(guitar, "GNeck", new Vector3(0, 0.6f, 0), new Vector3(0.08f, 0.7f, 0.05f), new Color(0.3f, 0.18f, 0.08f));
            Prims.Box(s.Root, "Hat", new Vector3(3.3f, 0.06f, -0.2f), new Vector3(0.45f, 0.12f, 0.45f), new Color(0.1f, 0.08f, 0.08f), PrimitiveType.Cylinder);
            Prims.GlowBox(s.Root, "Coin", new Vector3(3.3f, 0.13f, -0.25f), new Vector3(0.08f, 0.01f, 0.08f), new Color(1f, 0.85f, 0.3f), PrimitiveType.Cylinder);
            s.Busker = busker;

            s.Points["start"] = new Vector3(-10f, 0f, 0f);
            s.Points["busker"] = new Vector3(2.8f, 0f, 0f);
            s.Points["alley"] = new Vector3(9.5f, 0f, 0f);
            s.CamMinX = -7f; s.CamMaxX = 8f;
        }

        // ---------------------------------------------------------------- Ara sokak

        static void Alley(Set s)
        {
            s.Bg = new Color(0.02f, 0.02f, 0.04f);
            s.Ambient = new Color(0.18f, 0.16f, 0.24f);
            s.Sun = new Color(0.5f, 0.5f, 0.8f);
            s.SunIntensity = 0.25f;
            Room(s, -5f, 5f, new Color(0.18f, 0.18f, 0.2f), new Color(0.32f, 0.16f, 0.13f), 6f);
            for (int r = 0; r < 12; r++)
                Prims.Box(s.Root, "BrickLine", new Vector3(0f, 0.4f + r * 0.45f, 2.48f), new Vector3(18f, 0.03f, 0.02f), new Color(0.2f, 0.1f, 0.08f));
            Prims.Label(s.Root, "İPLERİ KES", new Vector3(-0.2f, 2.6f, 2.44f), 0.08f, new Color(0.85f, 0.15f, 0.15f));

            Prims.Box(s.Root, "Bin", new Vector3(-1.8f, 0.55f, 1.0f), new Vector3(0.9f, 1.1f, 0.8f), new Color(0.25f, 0.35f, 0.3f));
            Prims.Box(s.Root, "BinLid", new Vector3(-1.8f, 1.13f, 1.0f), new Vector3(0.95f, 0.06f, 0.85f), new Color(0.2f, 0.28f, 0.24f));
            var cardboard = Prims.Box(s.Root, "Cardboard", new Vector3(1.6f, 0.35f, 0.6f), new Vector3(1.1f, 0.7f, 0.9f), new Color(0.65f, 0.5f, 0.3f));
            s.Props["cardboard"] = cardboard;
            Prims.GlowBox(s.Root, "Puddle", new Vector3(0.2f, 0.005f, -0.6f), new Vector3(1.4f, 0.01f, 0.6f), new Color(0.15f, 0.2f, 0.35f), PrimitiveType.Cylinder);
            Prims.GlowBox(s.Root, "Lamp", new Vector3(0.5f, 4.2f, 2.2f), new Vector3(0.5f, 0.2f, 0.3f), new Color(0.7f, 0.9f, 1f));
            Prims.PointLight(s.Root, new Vector3(0.5f, 3.8f, 1.2f), new Color(0.7f, 0.85f, 1f), 7f, 3f);

            s.Points["entry"] = new Vector3(-3.8f, 0f, 0f);
            s.Points["bin"] = new Vector3(-1.1f, 0f, 0f);
            s.Points["cardboard"] = new Vector3(0.7f, 0f, 0f);
            s.CamMinX = -1f; s.CamMaxX = 1f;
            s.CamHeight = 2.4f; s.CamLook = 1.9f; s.CamDistance = 9.5f;
        }

        // ---------------------------------------------------------------- Yönetici odası

        static void ManagerRoom(Set s)
        {
            s.Bg = new Color(0.06f, 0.04f, 0.04f);
            s.Ambient = new Color(0.4f, 0.34f, 0.32f);
            s.Sun = new Color(1f, 0.85f, 0.7f);
            s.SunIntensity = 0.7f;
            Room(s, -5f, 5f, new Color(0.35f, 0.12f, 0.12f), new Color(0.35f, 0.25f, 0.18f));

            Prims.Box(s.Root, "WindowFrame", new Vector3(-1f, 2.7f, 2.48f), new Vector3(3.2f, 1.6f, 0.05f), new Color(0.2f, 0.15f, 0.1f));
            Prims.GlowBox(s.Root, "City", new Vector3(-1f, 2.7f, 2.45f), new Vector3(3f, 1.4f, 0.03f), new Color(0.12f, 0.14f, 0.3f));
            for (int i = 0; i < 6; i++)
                Prims.GlowBox(s.Root, "Tower", new Vector3(-2.2f + i * 0.48f, 2.3f + (i % 3) * 0.15f, 2.43f), new Vector3(0.3f, 0.6f + (i % 3) * 0.3f, 0.01f), new Color(0.25f, 0.25f, 0.4f));

            Prims.Box(s.Root, "Bookshelf", new Vector3(-4f, 1.4f, 2.1f), new Vector3(1.4f, 2.8f, 0.6f), new Color(0.3f, 0.2f, 0.12f));
            for (int i = 0; i < 4; i++)
                Prims.Box(s.Root, "Books", new Vector3(-4f, 0.5f + i * 0.65f, 1.82f), new Vector3(1.2f, 0.4f, 0.06f), new Color(0.3f + 0.15f * (i % 2), 0.15f, 0.15f + 0.1f * i));

            var scr = Desk(s, -1f, new Color(0.25f, 0.5f, 0.9f));
            s.Props["screen"] = scr;
            Prims.Box(s.Root, "BigDesk", new Vector3(-1f, 0.745f, -0.7f), new Vector3(2.4f, 0.1f, 0.95f), new Color(0.35f, 0.18f, 0.1f));
            var notebook = Prims.Box(s.Root, "Notebook", new Vector3(-1.75f, 0.81f, -0.6f), new Vector3(0.45f, 0.02f, 0.32f), new Color(0.95f, 0.93f, 0.85f));
            s.Props["notebook"] = notebook;
            Prims.Box(s.Root, "Nameplate", new Vector3(-0.3f, 0.84f, -1.0f), new Vector3(0.5f, 0.1f, 0.05f), new Color(0.8f, 0.7f, 0.3f));

            var safe = Prims.Box(s.Root, "Safe", new Vector3(3.2f, 0.6f, 1.2f), new Vector3(1.0f, 1.2f, 0.9f), new Color(0.35f, 0.37f, 0.4f));
            var safeDoor = Prims.Box(s.Root, "SafeDoor", new Vector3(3.2f, 0.6f, 0.74f), new Vector3(0.85f, 1.0f, 0.05f), new Color(0.45f, 0.47f, 0.5f));
            Prims.Box(safeDoor, "Dial", new Vector3(0f, 0.1f, -1f), new Vector3(0.25f, 0.2f, 1f), new Color(0.8f, 0.8f, 0.8f), PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
            s.Props["safe"] = safe;
            s.Props["safeDoor"] = safeDoor;

            s.Points["door"] = new Vector3(-4.6f, 0f, 0f);
            s.Points["desk"] = new Vector3(-1f, 0f, 0f);
            s.Points["safe"] = new Vector3(2.4f, 0f, 0f);
            s.CamMinX = -1.2f; s.CamMaxX = 1.2f;
            s.CamHeight = 2.5f; s.CamLook = 1.9f; s.CamDistance = 10f;
        }

        // ---------------------------------------------------------------- Kaçış koridoru

        static void Escape(Set s)
        {
            float len = Tuning.EscapeLength;
            s.Bg = new Color(0.1f, 0.02f, 0.02f);
            s.Ambient = new Color(0.5f, 0.32f, 0.32f);
            s.Sun = new Color(1f, 0.6f, 0.55f);
            s.SunIntensity = 0.6f;
            Room(s, -6f, len + 6f, new Color(0.3f, 0.33f, 0.38f), new Color(0.6f, 0.58f, 0.55f));

            var rng = new System.Random(5);
            for (float x = 6f; x < len - 6f; x += 7f)
            {
                Prims.Box(s.Root, "BgDesk", new Vector3(x, 0.75f, 1.8f), new Vector3(1.6f, 0.08f, 0.7f), new Color(0.55f, 0.42f, 0.3f));
                Prims.Box(s.Root, "BgMonitor", new Vector3(x, 1.1f, 1.95f), new Vector3(0.8f, 0.5f, 0.06f), new Color(0.1f, 0.1f, 0.1f));
                Prims.GlowBox(s.Root, "Alarm", new Vector3(x + 3.5f, 4.0f, 2.45f), new Vector3(0.4f, 0.2f, 0.05f), new Color(1f, 0.15f, 0.1f));
            }
            for (float x = 20f; x < len - 10f; x += 34f)
                Worker(s, new Vector3(x, 0f, 1.2f), (int)x, true, false);

            string[] kinds = { "Koli", "Sandalye", "Yazıcı", "Kâğıt" };
            Vector2[] dims = { new Vector2(0.9f, 0.8f), new Vector2(0.8f, 1.0f), new Vector2(1.2f, 0.9f), new Vector2(1.4f, 0.5f) };
            Color[] cols = { new Color(0.65f, 0.5f, 0.32f), new Color(0.15f, 0.15f, 0.18f), new Color(0.85f, 0.85f, 0.82f), new Color(0.95f, 0.95f, 0.9f) };
            int k = 0;
            for (float x = 14f; x < len - 10f; x += 9f + (float)rng.NextDouble() * 6f)
            {
                int t = k++ % kinds.Length;
                var d = dims[t];
                Prims.Box(s.Root, kinds[t], new Vector3(x, d.y / 2f, 0f), new Vector3(d.x, d.y, 0.9f), cols[t]);
                s.Obstacles.Add(new Vector3(x, d.x, d.y));
            }

            Door(s, len, new Color(0.45f, 0.47f, 0.5f), "ÇIKIŞ", new Color(0.3f, 1f, 0.4f));
            Prims.GlowBox(s.Root, "ExitLight", new Vector3(len, 1.1f, 2.4f), new Vector3(1.0f, 2.2f, 0.02f), new Color(0.9f, 1f, 0.9f));

            s.Points["start"] = new Vector3(2f, 0f, 0f);
            s.EndX = len;
            s.CamMinX = 4f; s.CamMaxX = len - 3f;
            s.CamDistance = 10f;
        }

        // ---------------------------------------------------------------- Dışarısı

        static void Outside(Set s)
        {
            s.Bg = new Color(0.98f, 0.66f, 0.45f);
            s.Ambient = new Color(0.75f, 0.62f, 0.58f);
            s.Sun = new Color(1f, 0.82f, 0.62f);
            s.SunIntensity = 1.2f;
            s.SunEuler = new Vector3(15f, -40f, 0f);

            Prims.GlowBox(s.Root, "SkyTop", new Vector3(0f, 16f, 30f), new Vector3(120f, 20f, 0.1f), new Color(0.55f, 0.65f, 0.95f));
            Prims.GlowBox(s.Root, "SkyMid", new Vector3(0f, 6f, 30.1f), new Vector3(120f, 10f, 0.1f), new Color(0.98f, 0.66f, 0.45f));
            Prims.GlowBox(s.Root, "Sun", new Vector3(5f, 4.5f, 29f), Vector3.one * 3f, new Color(1f, 0.92f, 0.6f), PrimitiveType.Sphere);
            Prims.Box(s.Root, "Ground", new Vector3(0f, -0.05f, 6f), new Vector3(60f, 0.1f, 16f), new Color(0.35f, 0.5f, 0.3f));
            Prims.Box(s.Root, "Path", new Vector3(0f, -0.02f, 0.3f), new Vector3(60f, 0.06f, 1.6f), new Color(0.6f, 0.55f, 0.5f));

            Prims.Box(s.Root, "Office", new Vector3(-7f, 4f, 3f), new Vector3(7f, 8f, 2f), new Color(0.55f, 0.55f, 0.6f));
            Door(s, -4.2f, new Color(0.45f, 0.47f, 0.5f), "", Color.white);
            for (int i = 0; i < 3; i++)
            {
                float x = 2f + i * 4f;
                Prims.Box(s.Root, "Trunk", new Vector3(x, 1f, 4f + i), new Vector3(0.3f, 2f, 0.3f), new Color(0.35f, 0.22f, 0.12f), PrimitiveType.Cylinder);
                Prims.Box(s.Root, "Crown", new Vector3(x, 2.6f, 4f + i), Vector3.one * 2f, new Color(0.3f, 0.55f, 0.3f), PrimitiveType.Sphere);
            }

            s.Points["door"] = new Vector3(-4.2f, 0f, 0f);
            s.Points["center"] = new Vector3(0.8f, 0f, 0f);
            s.CamMinX = -1f; s.CamMaxX = 1.2f;
            s.CamHeight = 1.8f; s.CamLook = 2.6f; s.CamDistance = 9f;
        }
    }
}

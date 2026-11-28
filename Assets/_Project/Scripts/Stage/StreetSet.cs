using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Placeholder evening street in Ashworth (Deniz's box style, warm gas lamps). Edmund lands at
    /// his busking spot in the middle; Old Mortimer's pawnshop is on the left with the three
    /// scissors in its window (bronze cheap, silver and gold absurdly priced). Walking off to the
    /// right ends the day: the hand carries him home.
    ///   pawnshop -14..-5 | busking square -5..6 | lane home 6..14
    /// </summary>
    public class StreetSet : StageSet
    {
        static readonly Color Cobble = new(0.3f, 0.28f, 0.28f);
        static readonly Color Brick = new(0.45f, 0.26f, 0.2f);
        static readonly Color BrickDark = new(0.35f, 0.21f, 0.17f);
        static readonly Color Plaster = new(0.55f, 0.5f, 0.42f);
        static readonly Color ShopGreen = new(0.18f, 0.3f, 0.24f);
        static readonly Color Bronze = new(0.8f, 0.5f, 0.25f);
        static readonly Color Silver = new(0.8f, 0.83f, 0.88f);
        static readonly Color Gold = new(1f, 0.8f, 0.3f);
        static readonly Color LampGlow = new(1f, 0.8f, 0.45f);

        /// <summary>Where Edmund plays (the performance station goes here).</summary>
        [field: SerializeField, HideInInspector] public Transform BuskingSpot { get; private set; }
        /// <summary>The scissors in Mortimer's window (bronze, silver, gold), so they can disappear when bought.</summary>
        [field: SerializeField, HideInInspector] public Transform[] WindowScissors { get; private set; }
        /// <summary>Day 3: the contest booth (red carpet, judge's table, the prize on a cushion).</summary>
        [field: SerializeField, HideInInspector] public Transform ContestBooth { get; private set; }
        /// <summary>Where Edmund stands to enter, and performs.</summary>
        [field: SerializeField, HideInInspector] public Transform ContestSpot { get; private set; }
        /// <summary>The gold prize scissors on the judge's cushion (the poster pair, NOT the window pair).</summary>
        [field: SerializeField, HideInInspector] public Transform PrizeScissors { get; private set; }
        /// <summary>Old Mortimer, in his shop doorway (he leans out when you buy).</summary>
        [field: SerializeField, HideInInspector] public Transform Mortimer { get; private set; }
        /// <summary>The contest judge, behind his table (Day 3 booth).</summary>
        [field: SerializeField, HideInInspector] public Transform Judge { get; private set; }
        /// <summary>The judge stands behind the table here (local x).</summary>
        public float JudgeX => 10.1f;
        /// <summary>The contest poster (goes up on Day 2): the gold scissors are the prize.</summary>
        [field: SerializeField, HideInInspector] public Transform ContestPoster { get; private set; }
        /// <summary>Old Mortimer's shop door (Mortimer leans out of it).</summary>
        [field: SerializeField, HideInInspector] public Transform ShopDoor { get; private set; }

        void Reset()
        {
            minX = -14f; maxX = 14f; landingX = 0.5f;
            background = new Color(0.07f, 0.08f, 0.16f); // evening sky
            ambient = new Color(0.38f, 0.36f, 0.48f);
            sunColor = new Color(1f, 0.72f, 0.5f);       // low sunset light
            sunIntensity = 0.7f;
        }

        protected override void Build()
        {
            var r = transform;

            // Street + building fronts (the "wall" is the row of facades).
            Room(r, -14f, -5f, Cobble, ShopGreen);
            Room(r, -5f, 6f, Cobble, Brick);
            Room(r, 6f, 14f, Cobble, BrickDark);
            SideWall(r, -14f);
            SideWall(r, 14f);
            // Pavement kerb along the walk line.
            Prims.Box(r, "Kerb", new Vector3(0f, 0.04f, -0.9f), new Vector3(28f, 0.08f, 0.25f), new Color(0.45f, 0.43f, 0.42f));
            // Brick courses on the facades.
            for (int i = 1; i < 7; i++)
                Prims.Box(r, "Course", new Vector3(0.5f, i * 0.62f, 2.48f), new Vector3(11f, 0.03f, 0.02f), Prims.Shade(Brick, 0.75f));

            // ---- Old Mortimer's pawnshop: big shop window with the three scissors ----
            Prims.Box(r, "ShopSign", new Vector3(-9.5f, 3.9f, 2.45f), new Vector3(4.2f, 0.6f, 0.08f), new Color(0.12f, 0.2f, 0.16f));
            Prims.Label(r, "MORTIMER'S", new Vector3(-9.5f, 3.92f, 2.38f), 0.03f, Gold);
            Prims.Box(r, "WindowFrame", new Vector3(-10.4f, 1.9f, 2.47f), new Vector3(3.4f, 2.2f, 0.06f), new Color(0.12f, 0.2f, 0.16f));
            Prims.GlowBox(r, "WindowGlow", new Vector3(-10.4f, 1.9f, 2.44f), new Vector3(3.2f, 2.0f, 0.03f), new Color(0.95f, 0.8f, 0.5f));
            Prims.Box(r, "Shelf", new Vector3(-10.4f, 1.35f, 2.3f), new Vector3(3.2f, 0.06f, 0.3f), new Color(0.35f, 0.22f, 0.14f));
            Prims.Box(r, "Velvet", new Vector3(-10.4f, 1.4f, 2.28f), new Vector3(3.0f, 0.04f, 0.26f), new Color(0.45f, 0.08f, 0.12f));
            WindowScissors = new Transform[3];
            var colors = new[] { Bronze, Silver, Gold };
            var prices = new[] { "12", "999", "9999" };
            for (int i = 0; i < 3; i++)
            {
                float x = -11.45f + i * 1.05f;
                WindowScissors[i] = Scissors(r, $"Scissors {i}", new Vector3(x, 1.75f, 2.25f), colors[i]);
                // Price tag: a coin + the number (signs are the one place we use text).
                Prims.Box(r, "Tag", new Vector3(x, 1.05f, 2.2f), new Vector3(0.9f, 0.34f, 0.02f), new Color(0.95f, 0.9f, 0.78f));
                Prims.Box(r, "Coin", new Vector3(x - 0.3f, 1.05f, 2.18f), new Vector3(0.18f, 0.01f, 0.18f), Gold, PrimitiveType.Cylinder)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Label(r, prices[i], new Vector3(x + 0.08f, 1.05f, 2.17f), 0.024f, new Color(0.15f, 0.1f, 0.08f));
            }
            Prims.PointLight(r, new Vector3(-10.4f, 1.9f, 1.6f), new Color(1f, 0.8f, 0.5f), 4f, 1.4f);
            ShopDoor = Door(r, "ShopDoor", -6.6f, new Color(0.15f, 0.25f, 0.2f));
            Mortimer = NpcPuppet.Mortimer(ShopDoor, new Vector3(0f, 0f, 1.9f));

            // ---- Busking square: crate, hat for coins, a gas lamp on each side ----
            BuskingSpot = new GameObject("BuskingSpot").transform;
            BuskingSpot.SetParent(r, false);
            BuskingSpot.localPosition = new Vector3(0.5f, 0f, 0f);
            Prims.Box(r, "Crate", new Vector3(1.6f, 0.3f, 1.0f), new Vector3(0.7f, 0.6f, 0.6f), new Color(0.5f, 0.36f, 0.2f));
            Prims.Box(r, "HatBrim", new Vector3(-0.6f, 0.03f, -0.4f), new Vector3(0.6f, 0.02f, 0.45f), new Color(0.12f, 0.1f, 0.1f), PrimitiveType.Cylinder);
            Prims.Box(r, "HatCrown", new Vector3(-0.6f, 0.09f, -0.4f), new Vector3(0.38f, 0.05f, 0.3f), new Color(0.15f, 0.12f, 0.12f), PrimitiveType.Cylinder);
            foreach (float x in new[] { -4f, 5f })
            {
                Prims.Box(r, "LampPost", new Vector3(x, 1.7f, 1.8f), new Vector3(0.1f, 3.4f, 0.1f), new Color(0.12f, 0.12f, 0.13f));
                Prims.GlowBox(r, "LampHead", new Vector3(x, 3.5f, 1.8f), new Vector3(0.35f, 0.45f, 0.35f), LampGlow);
                Prims.PointLight(r, new Vector3(x, 3.3f, 1.2f), LampGlow, 6f, 1.6f);
            }
            BuildPoster(r, 3.5f);
            BuildBooth(r, 8.6f);

            // Upstairs windows, a few lit.
            for (int i = 0; i < 6; i++)
            {
                float x = -3.5f + i * 2f;
                bool lit = i % 3 != 1;
                if (lit) Prims.GlowBox(r, "UpWindow", new Vector3(x, 3.6f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(1f, 0.85f, 0.55f));
                else Prims.Box(r, "UpWindow", new Vector3(x, 3.6f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.12f, 0.13f, 0.2f));
            }

            // ---- Lane home (exit on the right) ----
            Prims.Box(r, "Arch", new Vector3(12.3f, 2.4f, 2.4f), new Vector3(2.4f, 0.4f, 0.4f), BrickDark);
            Prims.Box(r, "ArchPostL", new Vector3(11.2f, 1.1f, 2.4f), new Vector3(0.3f, 2.2f, 0.4f), BrickDark);
            Prims.Box(r, "ArchPostR", new Vector3(13.4f, 1.1f, 2.4f), new Vector3(0.3f, 2.2f, 0.4f), BrickDark);
            Prims.Box(r, "ArchDark", new Vector3(12.3f, 1.1f, 2.5f), new Vector3(1.9f, 2.2f, 0.05f), new Color(0.05f, 0.05f, 0.08f));

            // ---- Close-up foreground ----
            var f = ForegroundRoot(r);
            Fore(f, "Barrel", new Vector3(-8.5f, 0.75f, ForeZ), new Vector3(1.1f, 1.0f, 1.1f), ForeDark, PrimitiveType.Cylinder);
            Fore(f, "SignBracket", new Vector3(-5.5f, 4.1f, ForeZ), new Vector3(1.4f, 0.08f, 0.08f), ForeDark);
            Fore(f, "HangingSign", new Vector3(-5.2f, 3.75f, ForeZ), new Vector3(0.9f, 0.6f, 0.06f), ForeDark);
            Fore(f, "PostBottom", new Vector3(-1.8f, 0.9f, ForeZ), new Vector3(0.18f, 1.8f, 0.18f), ForeDark);
            Fore(f, "PostTopBall", new Vector3(-1.8f, 1.8f, ForeZ), new Vector3(0.3f, 0.3f, 0.3f), ForeDark, PrimitiveType.Sphere);
            Fore(f, "Railing", new Vector3(3.5f, 1.2f, ForeZ), new Vector3(2.4f, 0.08f, 0.08f), ForeDark);
            Fore(f, "RailPost1", new Vector3(2.4f, 0.7f, ForeZ), new Vector3(0.08f, 1.1f, 0.08f), ForeDark);
            Fore(f, "RailPost2", new Vector3(4.6f, 0.7f, ForeZ), new Vector3(0.08f, 1.1f, 0.08f), ForeDark);
            Fore(f, "Bunting", new Vector3(7f, 4.05f, ForeZ), new Vector3(3f, 0.05f, 0.05f), ForeDark);
            for (int i = 0; i < 4; i++)
                Fore(f, "Flag", new Vector3(5.9f + i * 0.75f, 3.8f, ForeZ), new Vector3(0.3f, 0.35f, 0.04f), ForeDark).localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // Day 3 contest booth: red carpet to perform on, the judge's table with the prize on a cushion.
        void BuildBooth(Transform r, float x)
        {
            var b = new GameObject("ContestBooth").transform;
            b.SetParent(r, false);
            ContestBooth = b;
            ContestSpot = new GameObject("ContestSpot").transform;
            ContestSpot.SetParent(r, false);
            ContestSpot.localPosition = new Vector3(x, 0f, 0f);
            var red = new Color(0.6f, 0.1f, 0.12f);
            Prims.Box(b, "Carpet", new Vector3(x, 0.01f, 0.2f), new Vector3(2.2f, 0.02f, 1.6f), red);
            // Bunting arch over the carpet.
            Prims.Box(b, "ArchPostL", new Vector3(x - 1.2f, 1.6f, 1.4f), new Vector3(0.08f, 3.2f, 0.08f), new Color(0.35f, 0.24f, 0.14f));
            Prims.Box(b, "ArchPostR", new Vector3(x + 2.4f, 1.6f, 1.4f), new Vector3(0.08f, 3.2f, 0.08f), new Color(0.35f, 0.24f, 0.14f));
            Prims.Box(b, "ArchRope", new Vector3(x + 0.6f, 3.15f, 1.4f), new Vector3(3.6f, 0.03f, 0.03f), new Color(0.3f, 0.25f, 0.2f));
            var flagColors = new[] { red, Gold, new Color(0.2f, 0.35f, 0.6f) };
            for (int i = 0; i < 7; i++)
                Prims.Box(b, "Flag", new Vector3(x - 0.9f + i * 0.5f, 2.95f, 1.4f), new Vector3(0.22f, 0.25f, 0.02f), flagColors[i % 3])
                    .localRotation = Quaternion.Euler(0f, 0f, 45f);
            // The judge's table, a cushion, the prize.
            float tx = JudgeX - 0.1f;
            Prims.Box(b, "Table", new Vector3(tx, 0.85f, 1.2f), new Vector3(1.6f, 0.08f, 0.8f), new Color(0.4f, 0.26f, 0.15f));
            Prims.Box(b, "TableCloth", new Vector3(tx, 0.5f, 0.82f), new Vector3(1.6f, 0.7f, 0.02f), red);
            Prims.Box(b, "Cushion", new Vector3(tx - 0.45f, 0.95f, 1.0f), new Vector3(0.5f, 0.1f, 0.4f), new Color(0.5f, 0.1f, 0.35f));
            PrizeScissors = Scissors(b, "Prize Scissors", new Vector3(tx - 0.45f, 1.25f, 0.95f), Gold);
            PrizeScissors.localScale = Vector3.one * 1.1f;
            // The prize is showy: a big gold bow on the handles.
            Prims.Box(PrizeScissors, "Bow", new Vector3(0f, -0.3f, -0.03f), new Vector3(0.3f, 0.1f, 0.02f), new Color(1f, 0.9f, 0.5f));
            Prims.Box(b, "Bell", new Vector3(tx + 0.5f, 0.98f, 1.1f), new Vector3(0.14f, 0.14f, 0.14f), Gold, PrimitiveType.Sphere);
            Judge = NpcPuppet.Judge(b, new Vector3(JudgeX, 0f, 1.75f));
            b.gameObject.SetActive(false);
        }

        // GRAND CONTEST poster: the gold prize scissors (a showy pair, not the window ones) + the entry fee.
        void BuildPoster(Transform r, float x)
        {
            var p = new GameObject("ContestPoster").transform;
            p.SetParent(r, false);
            p.localPosition = new Vector3(x, 2.6f, 2.43f); // above his head, so he doesn't cover it
            p.localScale = Vector3.one * 1.15f;
            ContestPoster = p;
            var paper = new Color(0.93f, 0.85f, 0.62f);
            var ink = new Color(0.25f, 0.1f, 0.08f);
            Prims.Box(p, "Edge", new Vector3(0f, 0f, 0.01f), new Vector3(1.3f, 1.75f, 0.01f), new Color(0.3f, 0.2f, 0.12f));
            Prims.GlowBox(p, "Paper", Vector3.zero, new Vector3(1.2f, 1.65f, 0.01f), paper);
            Prims.GlowBox(p, "Band", new Vector3(0f, 0.6f, -0.01f), new Vector3(1.2f, 0.32f, 0.005f), new Color(0.6f, 0.12f, 0.1f));
            Prims.Label(p, "GRAND", new Vector3(0f, 0.66f, -0.02f), 0.012f, new Color(1f, 0.85f, 0.4f));
            Prims.Label(p, "CONTEST", new Vector3(0f, 0.55f, -0.02f), 0.011f, new Color(1f, 0.85f, 0.4f));
            // The prize: big gold scissors with a star burst behind.
            Prims.GlowBox(p, "Burst", new Vector3(0f, 0.05f, -0.01f), new Vector3(0.75f, 0.75f, 0.005f), new Color(1f, 0.92f, 0.6f), PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            var prize = Scissors(p, "Prize", new Vector3(0f, 0.05f, -0.03f), Gold);
            prize.localScale = Vector3.one * 1.1f;
            prize.localRotation = Quaternion.Euler(0f, 0f, -25f);
            Prims.Label(p, "WEDNESDAY", new Vector3(0f, -0.48f, -0.02f), 0.009f, ink);
            Prims.Box(p, "FeeCoin", new Vector3(-0.22f, -0.66f, -0.02f), new Vector3(0.14f, 0.01f, 0.14f), Gold, PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Label(p, "25", new Vector3(0.08f, -0.66f, -0.02f), 0.012f, ink);
            p.gameObject.SetActive(false);
        }

        // A pair of scissors made of boxes: two crossed blades and two ring handles.
        static Transform Scissors(Transform parent, string name, Vector3 pos, Color c)
        {
            var s = new GameObject(name).transform;
            s.SetParent(parent, false);
            s.localPosition = pos;
            s.localScale = Vector3.one * 0.8f;
            var b1 = Prims.Box(s, "Blade", new Vector3(0f, 0.12f, 0f), new Vector3(0.06f, 0.5f, 0.02f), c);
            b1.localRotation = Quaternion.Euler(0f, 0f, 14f);
            var b2 = Prims.Box(s, "Blade", new Vector3(0f, 0.12f, -0.01f), new Vector3(0.06f, 0.5f, 0.02f), c);
            b2.localRotation = Quaternion.Euler(0f, 0f, -14f);
            Prims.Box(s, "RingL", new Vector3(-0.11f, -0.2f, 0f), new Vector3(0.14f, 0.02f, 0.14f), c, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Box(s, "RingR", new Vector3(0.11f, -0.2f, 0f), new Vector3(0.14f, 0.02f, 0.14f), c, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prims.Box(s, "Pivot", new Vector3(0f, -0.04f, -0.02f), Vector3.one * 0.05f, new Color(0.2f, 0.2f, 0.2f), PrimitiveType.Sphere);
            return s;
        }
    }
}

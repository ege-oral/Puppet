using System.Collections.Generic;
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
        public static readonly Color Silver = new(0.8f, 0.83f, 0.88f);
        public static readonly Color Gold = new(1f, 0.8f, 0.3f);
        static readonly Color LampGlow = new(1f, 0.8f, 0.45f);
        static readonly Color RoadPainted = new(0.23f, 0.17f, 0.13f);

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
        [Tooltip("The judge's drawing (Assets/_Game/Art/Characters/Judge.png); a box puppet when empty.")]
        public Sprite judgeSprite;
        [Header("Old Mortimer's shop (drawn art; the box placeholders when empty)")]
        [Tooltip("One drawn pair, grey (Art/Props/Prop_Scissors_Grey.png), tinted bronze / silver / gold for the window. A coloured drawing is turned grey at load.")]
        public Sprite scissorsSprite;
        [Tooltip("Price tag under each pair (Art/Props/Prop_Nameplate.png): a coin + the price go on its plate.")]
        public Sprite priceTagSprite;
        [Tooltip("Old Mortimer standing in his doorway, full figure, feet at the bottom (same canvas as the coworkers).")]
        public Sprite mortimerSprite;
        /// <summary>Degrees the drawn scissors are turned so the blades point up (the drawing lies diagonally).</summary>
        public const float ScissorsArtAngle = -121f;
        [Header("Painted street (Deniz's style): two backdrops side by side + drawn props; boxes when empty")]
        public Sprite streetSprite;
        public Sprite streetRightSprite, boothSprite, posterSprite, hatSprite;
        [Tooltip("Repeating road texture cut from the street painting's own road (Art/Painted/Street/StreetFloor.png).")]
        public Texture2D paintedFloor;
        bool PaintedBackdrop => streetSprite != null && streetRightSprite != null;
        /// <summary>The judge stands behind the table here (local x).</summary>
        public float JudgeX => 10.1f;
        /// <summary>The contest poster (goes up on Day 2): the gold scissors are the prize.</summary>
        [field: SerializeField, HideInInspector] public Transform ContestPoster { get; private set; }
        /// <summary>Old Mortimer's shop door (Mortimer leans out of it).</summary>
        [field: SerializeField, HideInInspector] public Transform ShopDoor { get; private set; }

        void Reset()
        {
            minX = -14f; maxX = 14f; landingX = -12f; // lands at Mortimer's pawnshop (far left)
            background = new Color(0.07f, 0.08f, 0.16f); // evening sky
            ambient = new Color(0.38f, 0.36f, 0.48f);
            sunColor = new Color(1f, 0.72f, 0.5f);       // low sunset light
            sunIntensity = 0.7f;
        }

        protected override void Awake()
        {
            base.Awake();
            DressShop();
        }

        // ---------- Old Mortimer's shop: drawn art over the box placeholders ----------

        /// <summary>
        /// Swaps the shop's box placeholders for the drawings that are assigned (scissors, price tags,
        /// Mortimer). Runs at load on top of whatever is baked into the scene, so the set never has to
        /// be rebuilt; the boxes stay (hidden) so nothing that refers to them breaks.
        /// </summary>
        [ContextMenu("Dress Shop (bake the drawn art into the scene)")]
        public void DressShop()
        {
            if (scissorsSprite != null && WindowScissors != null)
            {
                var grey = Greyscale(scissorsSprite);
                var metals = new[] { Bronze, Silver, Gold };
                for (int i = 0; i < WindowScissors.Length && i < metals.Length; i++)
                    if (WindowScissors[i] != null) DrawScissors(WindowScissors[i], grey, metals[i]);
                // The contest prize on the judge's cushion: the same drawing, in gold.
                if (PrizeScissors != null) DrawScissors(PrizeScissors, grey, Gold);
            }

            if (priceTagSprite != null)
            {
                var tags = new List<Transform>();
                foreach (Transform c in transform) if (c.name == "Tag" && Hide(c)) tags.Add(c);
                foreach (var tag in tags)
                {
                    var p = tag.localPosition;
                    var plate = InkArt.Add("TagArt", transform, priceTagSprite, p, -27);
                    plate.transform.localScale = Vector3.one * (1.0f / plate.sprite.bounds.size.x); // ~1 unit wide
                    // The tag's coin: an inked gold coin on the plate (the cylinder hides).
                    foreach (Transform c in transform)
                        if (c.name == "Coin" && Mathf.Abs(c.localPosition.y - p.y) < 0.1f && Mathf.Abs(c.localPosition.x - p.x) < 0.6f && Hide(c))
                            InkArt.Add("CoinArt", transform, InkArt.Blob(0.2f, 0.2f, Gold), c.localPosition + new Vector3(0f, 0f, -0.01f), -26);
                }
            }

            if (mortimerSprite != null && Mortimer != null && Mortimer.Find("Puppet") == null)
            {
                foreach (Transform c in Mortimer) Hide(c); // the box puppet and its two strings
                const float ppu = 545f; // like the judge and the coworkers: a 1536 px canvas -> 2.8 units
                float h = mortimerSprite.rect.height / ppu, w = mortimerSprite.rect.width / ppu;
                InkArt.Add("Puppet", Mortimer, mortimerSprite, new Vector3(0f, h * 0.5f, 0f), -15)
                    .transform.localScale = Vector3.one * (mortimerSprite.pixelsPerUnit / ppu);
                // His five drawn strings, carried on up into the dark from the top of the drawing.
                foreach (float px in MortimerStrings)
                    Prims.Box(Mortimer, "String", new Vector3((px / mortimerSprite.rect.width - 0.5f) * w, h + 2.5f, 0.02f),
                        new Vector3(0.012f, 5f, 0.012f), new Color(0.4f, 0.24f, 0.18f));
            }
        }

        // One drawn pair over a box pair: the box blades/rings hide (the snip still swings the "Blade"
        // children, and the drawing snaps open and shut with them via StringSnip).
        /// <summary>Hide a pair's box placeholder and draw the scissors drawing over it, tinted <paramref name="metal"/>.</summary>
        public static void DrawScissors(Transform s, Sprite grey, Color metal)
        {
            var art = s.Find("Art")?.GetComponent<SpriteRenderer>();
            if (art == null)
            {
                foreach (Transform c in s) Hide(c);
                art = InkArt.Add("Art", s, grey, new Vector3(0f, 0.02f, -0.02f), -26, metal);
                art.transform.localRotation = Quaternion.Euler(0f, 0f, ScissorsArtAngle);
                art.transform.localScale = Vector3.one * (0.85f / grey.bounds.size.x); // blade tip to ring ~0.85 (x0.8 pair scale)
            }
            MakePop(s, art);
        }

        /// <summary>
        /// Make a drawn pair read against busy, warm backgrounds without changing its metal: a thick ink
        /// outline (the same drawing, dark, nudged out in 8 directions behind it) and a soft warm glow.
        /// </summary>
        static void MakePop(Transform s, SpriteRenderer art)
        {
            if (s.Find("Pop") != null) return;
            var pop = new GameObject("Pop").transform;
            pop.SetParent(s, false);
            const float w = 0.022f; // outline thickness (pair space)
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                var o = InkArt.Add("Outline", pop, art.sprite, art.transform.localPosition + new Vector3(Mathf.Cos(ang) * w, Mathf.Sin(ang) * w, 0.004f),
                    art.sortingOrder - 1, InkArt.Ink);
                o.transform.localRotation = art.transform.localRotation;
                o.transform.localScale = art.transform.localScale;
            }
            var glow = InkArt.Add("Glow", pop, InkArt.Glow(), art.transform.localPosition + new Vector3(0f, 0f, 0.008f), art.sortingOrder - 2,
                new Color(1f, 0.95f, 0.8f, 0.9f));
            glow.transform.localScale = Vector3.one * 1.45f;
        }

        static bool Hide(Transform t)
        {
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SpriteRenderer) continue;
                any |= r.enabled;
                r.enabled = false;
            }
            return any;
        }

        // String columns at the top edge of Mortimer.png (px, 1024 wide).
        static readonly float[] MortimerStrings = { 191.5f, 335.5f, 514f, 695f, 834f };

        static readonly Dictionary<Sprite, Sprite> greys = new();

        /// <summary>A grey copy of a drawing (keeps the ink, loses the red handles) so a tint can make it any metal.</summary>
        public static Sprite Greyscale(Sprite sp)
        {
            if (sp.name.EndsWith("_Grey")) return sp; // already a grey drawing (Prop_Scissors_Grey)
            if (greys.TryGetValue(sp, out var g) && g != null) return g;
            var src = sp.texture;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = sp.name + " (grey)", wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float l = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
                byte v = (byte)(Mathf.Clamp01(Mathf.Pow(l, 0.75f) * 1.15f) * 255f); // lifted, so the tint reads as shiny metal
                px[i] = new Color32(v, v, v, c.a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var r = sp.rect;
            g = Sprite.Create(tex, r, new Vector2(sp.pivot.x / r.width, sp.pivot.y / r.height), sp.pixelsPerUnit);
            g.name = tex.name;
            greys[sp] = g;
            return g;
        }

        protected override void Build()
        {
            var r = transform;

            bool painted = PaintedBackdrop;
            if (painted) Backdrops(r);
            else
            {
                // Street + building fronts (the "wall" is the row of facades).
                Room(r, -14f, -5f, Cobble, ShopGreen);
                Room(r, -5f, 6f, Cobble, Brick);
                Room(r, 6f, 14f, Cobble, BrickDark);
                SideWall(r, -14f);
                SideWall(r, 14f);
            }
            // Pavement kerb along the walk line (the painting has its own kerb).
            if (!painted) Prims.Box(r, "Kerb", new Vector3(0f, 0.04f, -0.9f), new Vector3(28f, 0.08f, 0.25f), new Color(0.45f, 0.43f, 0.42f));
            // Brick courses on the facades.
            for (int i = 1; i < 7 && !painted; i++)
                Prims.Box(r, "Course", new Vector3(0.5f, i * 0.62f, 2.48f), new Vector3(11f, 0.03f, 0.02f), Prims.Shade(Brick, 0.75f));

            // ---- Old Mortimer's pawnshop: big shop window with the three scissors ----
            // Painted: the shop with the striped awning (far left of the painting) and the green door
            // next to it; the scissors and their tags sit in its painted window.
            float windowX = painted ? -13.0f : -10.4f, doorX = painted ? -10.4f : -6.6f;
            if (!painted)
            {
                Prims.Box(r, "ShopSign", new Vector3(-9.5f, 3.9f, 2.45f), new Vector3(4.2f, 0.6f, 0.08f), new Color(0.12f, 0.2f, 0.16f));
                Prims.Label(r, "MORTIMER'S", new Vector3(-9.5f, 3.92f, 2.38f), 0.03f, Gold);
                Prims.Box(r, "WindowFrame", new Vector3(-10.4f, 1.9f, 2.47f), new Vector3(3.4f, 2.2f, 0.06f), new Color(0.12f, 0.2f, 0.16f));
                Prims.GlowBox(r, "WindowGlow", new Vector3(-10.4f, 1.9f, 2.44f), new Vector3(3.2f, 2.0f, 0.03f), new Color(0.95f, 0.8f, 0.5f));
                Prims.Box(r, "Shelf", new Vector3(-10.4f, 1.35f, 2.3f), new Vector3(3.2f, 0.06f, 0.3f), new Color(0.35f, 0.22f, 0.14f));
                Prims.Box(r, "Velvet", new Vector3(-10.4f, 1.4f, 2.28f), new Vector3(3.0f, 0.04f, 0.26f), new Color(0.45f, 0.08f, 0.12f));
            }
            WindowScissors = new Transform[3];
            var colors = new[] { Bronze, Silver, Gold };
            var prices = new[] { "12", "999", "9999" };
            for (int i = 0; i < 3; i++)
            {
                float x = windowX - 1.05f + i * 1.05f;
                WindowScissors[i] = Scissors(r, $"Scissors {i}", new Vector3(x, 1.75f, 2.25f), colors[i]);
                // Price tag: a coin + the number (signs are the one place we use text).
                Prims.Box(r, "Tag", new Vector3(x, 1.05f, 2.2f), new Vector3(0.9f, 0.34f, 0.02f), new Color(0.95f, 0.9f, 0.78f));
                Prims.Box(r, "Coin", new Vector3(x - 0.3f, 1.05f, 2.18f), new Vector3(0.18f, 0.01f, 0.18f), Gold, PrimitiveType.Cylinder)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Label(r, prices[i], new Vector3(x + 0.08f, 1.05f, 2.17f), 0.024f, new Color(0.15f, 0.1f, 0.08f));
            }
            Prims.PointLight(r, new Vector3(windowX, 1.9f, 1.6f), new Color(1f, 0.8f, 0.5f), 4f, 1.4f);
            ShopDoor = Door(r, "ShopDoor", doorX, new Color(0.15f, 0.25f, 0.2f));
            if (painted) // the painted door is the door: keep only the glow (and Mortimer)
                foreach (var n in new[] { "DoorFrame", "Door", "Knob" }) ShopDoor.Find(n)?.gameObject.SetActive(false);
            Mortimer = NpcPuppet.Mortimer(ShopDoor, new Vector3(0f, 0f, 1.9f));

            // ---- Busking square: crate, hat for coins, a gas lamp on each side ----
            BuskingSpot = new GameObject("BuskingSpot").transform;
            BuskingSpot.SetParent(r, false);
            BuskingSpot.localPosition = new Vector3(0.5f, 0f, 0f);
            if (!painted) Prims.Box(r, "Crate", new Vector3(1.6f, 0.3f, 1.0f), new Vector3(0.7f, 0.6f, 0.6f), new Color(0.5f, 0.36f, 0.2f));
            if (hatSprite != null) Place(r, "Hat", hatSprite, -0.6f, 0f, 0.55f, -0.4f, 15); // coins land in it
            else
            {
                Prims.Box(r, "HatBrim", new Vector3(-0.6f, 0.03f, -0.4f), new Vector3(0.6f, 0.02f, 0.45f), new Color(0.12f, 0.1f, 0.1f), PrimitiveType.Cylinder);
                Prims.Box(r, "HatCrown", new Vector3(-0.6f, 0.09f, -0.4f), new Vector3(0.38f, 0.05f, 0.3f), new Color(0.15f, 0.12f, 0.12f), PrimitiveType.Cylinder);
            }
            // Gas lamps (painted ones are in the backdrops: just their light).
            foreach (float x in painted ? new[] { -10.7f, -0.7f, 3.0f, 13.5f } : new[] { -4f, 5f })
            {
                if (!painted)
                {
                    Prims.Box(r, "LampPost", new Vector3(x, 1.7f, 1.8f), new Vector3(0.1f, 3.4f, 0.1f), new Color(0.12f, 0.12f, 0.13f));
                    Prims.GlowBox(r, "LampHead", new Vector3(x, 3.5f, 1.8f), new Vector3(0.35f, 0.45f, 0.35f), LampGlow);
                }
                Prims.PointLight(r, new Vector3(x, 3.3f, 1.2f), LampGlow, 6f, 1.6f);
            }
            BuildPoster(r, 3.5f);
            BuildBooth(r, 8.6f);

            // Upstairs windows, a few lit.
            for (int i = 0; i < 6 && !painted; i++)
            {
                float x = -3.5f + i * 2f;
                bool lit = i % 3 != 1;
                if (lit) Prims.GlowBox(r, "UpWindow", new Vector3(x, 3.6f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(1f, 0.85f, 0.55f));
                else Prims.Box(r, "UpWindow", new Vector3(x, 3.6f, 2.47f), new Vector3(0.7f, 0.9f, 0.03f), new Color(0.12f, 0.13f, 0.2f));
            }

            // ---- Lane home (exit on the right) ----
            if (!painted) LaneArch(r);

            // ---- Close-up foreground ----
            Foreground(r);
        }

        void LaneArch(Transform r)
        {
            Prims.Box(r, "Arch", new Vector3(12.3f, 2.4f, 2.4f), new Vector3(2.4f, 0.4f, 0.4f), BrickDark);
            Prims.Box(r, "ArchPostL", new Vector3(11.2f, 1.1f, 2.4f), new Vector3(0.3f, 2.2f, 0.4f), BrickDark);
            Prims.Box(r, "ArchPostR", new Vector3(13.4f, 1.1f, 2.4f), new Vector3(0.3f, 2.2f, 0.4f), BrickDark);
            Prims.Box(r, "ArchDark", new Vector3(12.3f, 1.1f, 2.5f), new Vector3(1.9f, 2.2f, 0.05f), new Color(0.05f, 0.05f, 0.08f));
        }

        void Foreground(Transform r)
        {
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
            if (boothSprite != null) Place(b, "Booth", boothSprite, x + 0.75f, 0f, 4.4f, 2.2f, -30); // behind the judge and his table
            else BoothBoxes(b, x, red);
            BoothTable(b, red);
            b.gameObject.SetActive(false);
        }

        void BoothBoxes(Transform b, float x, Color red)
        {
            Prims.Box(b, "Carpet", new Vector3(x, 0.01f, 0.2f), new Vector3(2.2f, 0.02f, 1.6f), red);
            // Bunting arch over the carpet.
            Prims.Box(b, "ArchPostL", new Vector3(x - 1.2f, 1.6f, 1.4f), new Vector3(0.08f, 3.2f, 0.08f), new Color(0.35f, 0.24f, 0.14f));
            Prims.Box(b, "ArchPostR", new Vector3(x + 2.4f, 1.6f, 1.4f), new Vector3(0.08f, 3.2f, 0.08f), new Color(0.35f, 0.24f, 0.14f));
            Prims.Box(b, "ArchRope", new Vector3(x + 0.6f, 3.15f, 1.4f), new Vector3(3.6f, 0.03f, 0.03f), new Color(0.3f, 0.25f, 0.2f));
            var flagColors = new[] { red, Gold, new Color(0.2f, 0.35f, 0.6f) };
            for (int i = 0; i < 7; i++)
                Prims.Box(b, "Flag", new Vector3(x - 0.9f + i * 0.5f, 2.95f, 1.4f), new Vector3(0.22f, 0.25f, 0.02f), flagColors[i % 3])
                    .localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        void BoothTable(Transform b, Color red)
        {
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
            Judge = judgeSprite != null ? JudgeSprite(b, new Vector3(JudgeX, 0f, 1.75f)) : NpcPuppet.Judge(b, new Vector3(JudgeX, 0f, 1.75f));
        }

        // String columns at the top edge of the judge drawing (px, 1024 wide), carried on up into the dark.
        static readonly float[] JudgeStrings = { 290f, 394.5f, 585f, 665f, 746.5f };

        /// <summary>The judge from the drawing (same scale as Deniz's coworkers), behind his table.</summary>
        Transform JudgeSprite(Transform parent, Vector3 pos)
        {
            const float ppu = 545f; // like the office coworkers: a 1536 px canvas -> 2.8 units
            var root = new GameObject("The Judge").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            float h = judgeSprite.rect.height / ppu, w = judgeSprite.rect.width / ppu;
            InkArt.Add("Puppet", root, judgeSprite, new Vector3(0f, h * 0.5f, 0f), -15)
                .transform.localScale = Vector3.one * (judgeSprite.pixelsPerUnit / ppu);
            foreach (float px in JudgeStrings)
                Prims.Box(root, "String", new Vector3((px / judgeSprite.rect.width - 0.5f) * w, h + 2.5f, 0.02f), new Vector3(0.012f, 5f, 0.012f), new Color(0.4f, 0.24f, 0.18f));
            return root;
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
            if (posterSprite != null)
            {
                // The drawn poster (gold scissors on it); the words go on its blank banners.
                Place(p, "Poster", posterSprite, 0f, -0.875f, 1.75f, 0f, -28);
                Prims.Label(p, "GRAND CONTEST", new Vector3(0f, 0.56f, -0.03f), 0.01f, ink);
                Prims.Label(p, "WEDNESDAY", new Vector3(0f, -0.4f, -0.03f), 0.0085f, ink);
                Prims.Box(p, "FeeCoin", new Vector3(-0.2f, -0.56f, -0.03f), new Vector3(0.12f, 0.01f, 0.12f), Gold, PrimitiveType.Cylinder)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prims.Label(p, "25", new Vector3(0.08f, -0.56f, -0.03f), 0.011f, ink);
                p.gameObject.SetActive(false);
                return;
            }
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

        // ---------- Painted street ----------

        /// <summary>A drawing standing on y = bottom (local), scaled to the given height.</summary>
        static SpriteRenderer Place(Transform r, string name, Sprite sp, float x, float bottom, float height, float z, int order)
        {
            float k = height / (sp.rect.height / sp.pixelsPerUnit);
            var sr = InkArt.Add(name, r, sp, new Vector3(x, bottom + height * 0.5f, z), order);
            sr.transform.localScale = Vector3.one * k;
            return sr;
        }

        // The two street paintings side by side (-14.5..0..14.5); their pavement line (row 627 of 941)
        // sits on the floor, the road below it hides under the real cobbles.
        void Backdrops(Transform r)
        {
            const float w = 14.5f, pavementRow = 627f;
            foreach (var (sp, cx, name) in new[] { (streetSprite, -w * 0.5f, "StreetLeft"), (streetRightSprite, w * 0.5f, "StreetRight") })
            {
                float k = w / (sp.rect.width / sp.pixelsPerUnit);
                float h = sp.rect.height / sp.pixelsPerUnit * k;
                float bottom = -(sp.rect.height - pavementRow) / sp.rect.height * h;
                var sr = InkArt.Add(name, r, sp, new Vector3(cx, bottom + h * 0.5f, 2.56f), -40);
                sr.transform.localScale = Vector3.one * k;
            }
            BuildFloor(r);
            Wing(r, -14.5f);
            Wing(r, 14.5f);
        }

        /// <summary>The road: the painting's own hatched road, repeated (unlit, like the other painted sets).
        /// Flat colour when the texture is missing.</summary>
        public void BuildFloor(Transform r)
        {
            var old = r.Find("Floor");
            if (old != null) DestroyImmediate(old.gameObject);
            if (paintedFloor == null)
            {
                Prims.GlowBox(r, "Floor", new Vector3(0f, -0.05f, -1f), new Vector3(29f, 0.1f, 12f), RoadPainted); // unlit: the painted road's colour
                return;
            }
            const float w = 29f, d = 12f;
            var floor = Prims.Box(r, "Floor", new Vector3(0f, -0.05f, -1f), new Vector3(w, 0.1f, d), Color.white);
            var fr = floor.GetComponent<Renderer>();
            var fm = new Material(Prims.Glow(Color.white)) { name = "Painted Road" };
            fm.SetTexture("_BaseMap", paintedFloor);
            // Same pixel size as the backdrops (1672 px = 14.5 units); squashed in depth like the other floors.
            float ppu = 1672f / 14.5f;
            fm.SetTextureScale("_BaseMap", new Vector2(w / (paintedFloor.width / ppu), d / (paintedFloor.height / ppu) * 0.5f));
            fm.SetColor("_BaseColor", Color.white);
            fr.sharedMaterial = fm;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

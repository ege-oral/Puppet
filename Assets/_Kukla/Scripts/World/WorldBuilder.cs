using System.Collections.Generic;
using UnityEngine;

namespace Kukla
{
    public enum Location { Home, Office, StorageRoom, Street, Alley, ManagerRoom, EscapeRun, Outside }

    /// <summary>Kurulmuş bir mekân: noktalar, etkileşim objeleri, NPC'ler ve kamera ayarları.</summary>
    public class Set
    {
        public Location Loc;
        public Transform Root;
        public readonly Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
        public readonly Dictionary<string, Transform> Props = new Dictionary<string, Transform>();
        public readonly List<Transform> Workers = new List<Transform>();
        public readonly List<Vector3> Obstacles = new List<Vector3>(); // x, genişlik, yükseklik
        public Puppet Manager, Busker;
        public float CamMinX, CamMaxX, EndX, FloorY;
        public float CamHeight, CamLook, CamDistance = 15f;
        public Color Bg = Color.black, Ambient = new Color(0.6f, 0.6f, 0.62f), Sun = Color.white;
        public float SunIntensity = 1f;
        public Vector3 SunEuler = new Vector3(45f, -30f, 0f);

        public Vector3 P(string key) => Points.TryGetValue(key, out var v) ? v : Vector3.zero;
    }

    /// <summary>
    /// Mekânları arka plan görselleriyle kurar. Her mekân sabit kameralı tek bir ekran:
    /// noktalar arka plan görselinin piksel koordinatlarından (1672x941) hesaplanır.
    /// Görsel yoksa düz renk zemin kullanılır.
    /// </summary>
    public class WorldBuilder
    {
        /// <summary>Arka planın dünya yüksekliği. Edmund ~3.9 birim; görselde bir insan boyu ~350 px.</summary>
        public const float BH = 10.5f;
        const float RefW = 1672f, RefH = 941f;
        public const float BW = BH * RefW / RefH;
        const float BgZ = 0.6f, Overscan = 1.05f;

        /// <summary>Kameranın z=0 düzlemine uzaklığı (arka plan tam ekranı doldursun).</summary>
        public static float CamDistance => (BH / Overscan * 0.5f) / Mathf.Tan(19f * Mathf.Deg2Rad) - BgZ;

        Transform root;
        KuklaArt art;

        /// <summary>Arka plan pikselinden dünya koordinatı (ofsetX: döşenen koridor için).</summary>
        public static Vector3 W(float px, float py, float offsetX = 0f) =>
            new Vector3((px / RefW - 0.5f) * BW + offsetX, (0.5f - py / RefH) * BH, 0f);

        public void Clear()
        {
            if (root != null) Object.Destroy(root.gameObject);
            root = null;
        }

        public Set Build(Location loc, GameState st)
        {
            Clear();
            art = KuklaArt.I;
            root = new GameObject("Set_" + loc).transform;
            var s = new Set
            {
                Loc = loc,
                Root = root,
                CamDistance = CamDistance,
                CamMinX = -0.25f,
                CamMaxX = 0.25f,
            };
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

        // ---------------------------------------------------------------- Ortak

        void Background(Set s, Sprite bg, Color fallback, float offsetX = 0f, bool flip = false)
        {
            var pos = new Vector3(offsetX, 0f, BgZ);
            if (bg == null)
            {
                Prims.SpriteBox(s.Root, "BgFallback", pos, new Vector2(BW, BH), fallback, -100);
                return;
            }
            Prims.SpriteAt(s.Root, "Bg", bg, pos, BH, -100, new Vector2(0.5f, 0.5f), out var sr);
            // Görsel 1672x941 değilse genişliği yine BW'ye otur
            float aspect = bg.rect.width / bg.rect.height;
            var t = sr.transform;
            t.localScale = new Vector3(t.localScale.x * (RefW / RefH) / aspect, t.localScale.y, 1f);
            sr.flipX = flip;
        }

        /// <summary>Görseli olmayan karakterler için ölçekli kutu kukla.</summary>
        static Puppet BoxPuppet(Set s, string name, Vector3 feet, float heightPx, Color shirt, Color pants, Color accent, Color hair)
        {
            float worldH = heightPx / RefH * BH;
            var p = Puppet.Create(name, s.Root, shirt, pants, new Color(0.93f, 0.8f, 0.68f), false, accent, hair, worldH / 2.25f);
            p.transform.position = feet + new Vector3(0, 0, -0.05f);
            return p;
        }

        // Çalışan görselindeki ipler (görselin üst kenarında, x normalize)
        static readonly float[] CoworkerStrings = { 0.259f, 0.342f, 0.503f, 0.684f, 0.757f };
        const float CoworkerFeet = 1500f / 1536f, CoworkerCenter = 0.503f;

        /// <summary>Çalışan kukla. Gün 1'de ipleri tavana gider; Gün 2'de ucunda dev el görünür.</summary>
        void Worker(Set s, Vector3 feet, bool handVisible, float scale = 1f, float tint = 1f, int order = 5)
        {
            if (art.coworker == null)
            {
                var p = BoxPuppet(s, "Calisan", feet, 350f * scale, new Color(0.7f, 0.7f, 0.66f), new Color(0.3f, 0.25f, 0.2f),
                    new Color(0.3f, 0.4f, 0.3f), new Color(0.3f, 0.2f, 0.1f));
                s.Workers.Add(p.transform);
                return;
            }
            float bodyH = 3.9f * scale;
            float totalH = bodyH * 1536f / 1361f;
            var w = Prims.SpriteAt(s.Root, "Calisan", art.coworker, feet + new Vector3(0, 0, 0.05f), totalH, order,
                new Vector2(CoworkerCenter, 1f - CoworkerFeet), out var sr);
            sr.color = new Color(tint, tint, tint, 1f);
            w.gameObject.AddComponent<Sway>();
            s.Workers.Add(w);

            // İplerin üst ucu (görselin tepesi) ve tavana/ele uzanan devamı
            float topY = feet.y + totalH * CoworkerFeet;
            float imgW = totalH * 1024f / 1536f;
            var ropeColor = new Color(0.78f * tint, 0.6f * tint, 0.42f * tint);
            Vector3 handRing = new Vector3(feet.x, topY + 1.1f * scale, feet.z);
            foreach (float nx in CoworkerStrings)
            {
                var a = new Vector3(feet.x + (nx - CoworkerCenter) * imgW, topY - 0.05f, feet.z + 0.05f);
                var b = handVisible ? handRing + new Vector3((nx - 0.5f) * 0.25f * scale, 0, 0) : a + Vector3.up * 12f;
                var rope = Prims.RopeSprite(w, a, b, 0.045f * scale, art.rope, ropeColor, order - 1);
                rope.SetParent(w, true);
            }
            if (handVisible && art.giantHand != null)
            {
                float handH = 2.4f * scale;
                var hand = Prims.SpriteAt(w, "El", art.giantHand, handRing, handH, order + 1, new Vector2(0.494f, 1f - 0.95f), out var hsr);
                hsr.color = sr.color;
                // Kol görselin üstünde kesik: tepeye uzat
                float handW = handH * art.giantHand.rect.width / art.giantHand.rect.height;
                float sleeveX = ((0.449f + 0.827f) * 0.5f - 0.494f) * handW;
                Prims.SpriteBox(hand, "SleeveUp", new Vector3(sleeveX, handH * 0.95f + 4f, 0f), new Vector2(0.378f * handW, 8f),
                    new Color(0.257f * tint, 0.193f * tint, 0.158f * tint), order + 1);
                hand.gameObject.AddComponent<Sway>().Amount = 0.08f;
            }
        }

        // ---------------------------------------------------------------- Ev

        void Home(Set s, GameState st)
        {
            Background(s, art.bgHome, new Color(0.4f, 0.32f, 0.25f));
            s.Points["bed"] = W(345, 505);
            s.Points["wake"] = W(440, 760);
            s.Points["coffee"] = W(985, 760);
            s.Points["door"] = W(1420, 760);
            s.FloorY = W(0, 760).y;
        }

        // ---------------------------------------------------------------- Ofis

        void Office(Set s, GameState st)
        {
            Background(s, art.bgOffice, new Color(0.35f, 0.33f, 0.3f));
            bool day2 = st.Day == 2;
            foreach (float x in new[] { 330f, 590f, 1050f })
                Worker(s, W(x, 705), day2);

            s.Props["screen"] = Prims.Empty(s.Root, "Screen", W(765, 478) + new Vector3(0, 0, BgZ - 0.05f));

            // Yönetici: camlı odanın içinde, uzakta (küçük)
            var mgr = BoxPuppet(s, "Yonetici", W(1480, 388), 190f, new Color(0.12f, 0.14f, 0.25f), new Color(0.1f, 0.1f, 0.15f),
                new Color(0.8f, 0.1f, 0.1f), new Color(0.6f, 0.6f, 0.6f));
            s.Manager = mgr;

            s.Points["entrance"] = W(100, 705);
            s.Points["entranceIn"] = W(240, 705);
            s.Points["storage"] = W(1210, 705);
            s.Points["desk"] = W(765, 705);
            s.Points["deskL"] = W(460, 705);
            s.Points["stairs"] = W(1390, 705);
            s.Points["mgrDoor"] = W(1665, 388);
            s.FloorY = W(0, 705).y;
        }

        // ---------------------------------------------------------------- Yedek malzeme odası

        void Storage(Set s)
        {
            Background(s, art.bgStorage, new Color(0.35f, 0.33f, 0.28f));
            float[] drawerY = { 330f, 408f, 486f, 563f };
            for (int i = 0; i < 4; i++)
                s.Props["drawer" + (i + 1)] = Prims.Empty(s.Root, "Drawer" + (i + 1), W(857, drawerY[i]) + new Vector3(0, 0, -0.2f));
            s.Points["door"] = W(100, 720);
            s.Points["cabinet"] = W(650, 720);
            s.FloorY = W(0, 720).y;
        }

        // ---------------------------------------------------------------- Sokak

        void Street(Set s)
        {
            Background(s, art.bgStreet, new Color(0.2f, 0.15f, 0.2f));
            s.Busker = BoxPuppet(s, "Calgici", W(960, 665), 330f, new Color(0.25f, 0.45f, 0.3f), new Color(0.35f, 0.25f, 0.18f),
                new Color(0.9f, 0.7f, 0.2f), new Color(0.35f, 0.2f, 0.1f));
            var guitar = Prims.Empty(s.Busker.transform, "Guitar", new Vector3(0, 1.1f, -0.12f));
            guitar.localRotation = Quaternion.Euler(0, 0, -35f);
            Prims.Box(guitar, "GBody", Vector3.zero, new Vector3(0.5f, 0.6f, 0.1f), new Color(0.6f, 0.35f, 0.15f));
            Prims.Box(guitar, "GNeck", new Vector3(0, 0.6f, 0), new Vector3(0.08f, 0.7f, 0.05f), new Color(0.3f, 0.18f, 0.08f));

            s.Points["start"] = W(80, 665);
            s.Points["streetMid"] = W(450, 665);
            s.Points["busker"] = W(800, 665);
            s.Points["alley"] = W(1440, 665);
            s.FloorY = W(0, 665).y;
        }

        // ---------------------------------------------------------------- Ara sokak

        void Alley(Set s)
        {
            Background(s, art.bgAlley, new Color(0.2f, 0.15f, 0.15f));
            // Yerde düzleştirilmiş karton: altında makas var
            var card = Prims.SpriteAt(s.Root, "Cardboard", art.cardboard, W(1265, 690) + new Vector3(0, 0, -0.1f), 0.95f, 3,
                new Vector2(0.5f, 0.05f), out _);
            s.Props["cardboard"] = card;
            s.Points["entry"] = W(130, 672);
            s.Points["bin"] = W(560, 672);
            s.Points["cardboard"] = W(1110, 672);
            s.FloorY = W(0, 672).y;
        }

        // ---------------------------------------------------------------- Yönetici odası

        void ManagerRoom(Set s)
        {
            Background(s, art.bgManager, new Color(0.3f, 0.2f, 0.15f));
            s.Props["screen"] = Prims.Empty(s.Root, "Screen", W(690, 445) + new Vector3(0, 0, BgZ - 0.05f));
            s.Props["notebook"] = Prims.Empty(s.Root, "Notebook", W(920, 492));
            s.Props["safe"] = Prims.Empty(s.Root, "Safe", W(1405, 440) + new Vector3(0, 0, -0.2f));
            s.Points["door"] = W(95, 745);
            s.Points["inside"] = W(250, 745);
            s.Points["desk"] = W(470, 745);
            s.Points["safe"] = W(1215, 745);
            s.FloorY = W(0, 745).y;
        }

        // ---------------------------------------------------------------- Kaçış koridoru

        void Escape(Set s)
        {
            float len = Tuning.EscapeLength;
            // Görsel ayna çevrilerek döşenir: her ek yerinde kenarlar birebir aynı olur
            int tiles = Mathf.CeilToInt(len / BW) + 3;
            for (int i = -1; i < tiles; i++)
                Background(s, art.bgCorridor, new Color(0.25f, 0.08f, 0.08f), i * BW, i % 2 != 0);

            float floor = W(0, 720).y;
            s.FloorY = floor;

            // Arkada izleyen, elli çalışanlar (koyu ve küçük: uzakta duruyorlar)
            for (float x = 30f; x < len - 20f; x += 55f)
                Worker(s, new Vector3(x, floor + 0.9f, 0.3f), true, 0.75f, 0.55f, 2);

            var rng = new System.Random(5);
            var kinds = new[] { art.drawerOpen, art.safe, art.cardboard };
            float[] heights = { 1.5f, 1.6f, 0.75f };
            int k = 0;
            for (float x = 22f; x < len - 15f; x += 14f + (float)rng.NextDouble() * 9f)
            {
                int t = k++ % kinds.Length;
                var spr = kinds[t];
                float h = heights[t];
                float w = spr != null ? h * spr.rect.width / spr.rect.height : h;
                if (spr != null)
                    Prims.SpriteAt(s.Root, "Engel", spr, new Vector3(x, floor, -0.1f), h, 8, new Vector2(0.5f, 0.02f), out _);
                else
                    Prims.SpriteBox(s.Root, "Engel", new Vector3(x, floor + h * 0.5f, -0.1f), new Vector2(w, h), new Color(0.5f, 0.4f, 0.3f), 8);
                // Çarpışma kutusu görselden biraz dar: kenara değmek affedilsin
                s.Obstacles.Add(new Vector3(x, w * 0.75f, h * 0.9f));
            }

            // Çıkış kapısı
            var door = Prims.SpriteAt(s.Root, "Exit", art.doorOpen, new Vector3(len, floor, 0.2f), 4.8f, 6, new Vector2(0.5f, 0.02f), out _);
            var label = Prims.Label(door, "ÇIKIŞ", new Vector3(0, 5.3f, -0.1f), 0.07f, new Color(0.4f, 1f, 0.45f));
            label.GetComponent<MeshRenderer>().sortingOrder = 7;
            Prims.SpriteBox(door, "ExitGlow", new Vector3(0, 2.3f, 0.05f), new Vector2(2.2f, 4.4f), new Color(1f, 0.95f, 0.8f, 0.85f), 5);

            s.Points["start"] = new Vector3(3f, floor, 0f);
            s.EndX = len;
            s.CamMinX = 0f;
            s.CamMaxX = len - 2f;
        }

        // ---------------------------------------------------------------- Dışarısı

        void Outside(Set s)
        {
            Background(s, art.bgOutside, new Color(0.9f, 0.6f, 0.45f));
            s.Points["door"] = W(380, 662);
            s.Points["center"] = W(820, 662);
            s.FloorY = W(0, 662).y;
        }
    }

    /// <summary>Hafif salınım: arka plandaki kuklalar ve eller canlı dursun.</summary>
    public class Sway : MonoBehaviour
    {
        public float Amount = 0.04f;
        float seed;
        Vector3 basePos;

        void Start()
        {
            seed = Random.value * 10f;
            basePos = transform.localPosition;
        }

        void Update()
        {
            float t = Time.time + seed;
            transform.localPosition = basePos + new Vector3(Mathf.Sin(t * 0.9f) * Amount, Mathf.Sin(t * 1.7f) * Amount * 0.6f, 0f);
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.3f) * 1.2f);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using PuppetGame.Story;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace PuppetGame.EditorTools
{
    /// <summary>
    /// Menu: Puppet ▸ Build Story Scene. Hikâye sahnesini kurar/üzerine yazar:
    /// kameralar, canvas + StoryUI, sekiz mekân (arka plan, noktalar, objeler, karakterler), Edmund ve yönetmen.
    /// Noktalar arka plan görsellerinin piksel konumlarından (1672x941) yerleştirilir; sonra sahnede sürüklenebilir.
    /// </summary>
    public static class StorySceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Story.unity";
        const string Art = "Assets/_Game/Art/";
        const string FontPath = "Assets/_Game/Fonts/Story SDF.asset";

        const float ViewW = 19.2f, ViewH = 10.8f;      // ortografik 5.4, 16:9
        const float RefW = 1672f, RefH = 941f;          // arka plan görsellerinin boyutu

        /// <summary>Arka plan pikselinden dünya koordinatı.</summary>
        static Vector3 W(float px, float py, float offsetX = 0f) =>
            new Vector3(px / RefW * ViewW - ViewW * 0.5f + offsetX, ViewH * 0.5f - py / RefH * (ViewW * RefH / RefW), 0f);

        static Sprite S(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + path + ".png");

        [MenuItem("Puppet/Build Story Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildQuiet();
        }

        /// <summary>Kaydetme sorusu sormadan kurar (otomasyon/test için).</summary>
        public static void BuildQuiet()
        {
            Directory.CreateDirectory("Assets/_Game/Scenes");
            var font = LoadOrCreateFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------------------------------------------------------- Kameralar
            var bars = new GameObject("Letterbox Bars Camera", typeof(Camera)).GetComponent<Camera>();
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;
            bars.depth = -10;
            bars.orthographic = true;

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(LetterboxCamera), typeof(StoryCamera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = ViewH * 0.5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            var storyCam = cam.GetComponent<StoryCamera>();
            storyCam.cam = cam;
            storyCam.baseSize = ViewH * 0.5f;

            // ---------------------------------------------------------------- Canvas
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 100;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var uiGo = new GameObject("StoryUI", typeof(RectTransform), typeof(StoryUI));
            var uiRt = (RectTransform)uiGo.transform;
            uiRt.SetParent(canvas.transform, false);
            uiRt.anchorMin = Vector2.zero;
            uiRt.anchorMax = Vector2.one;
            uiRt.offsetMin = uiRt.offsetMax = Vector2.zero;
            var ui = uiGo.GetComponent<StoryUI>();
            ui.canvas = canvas;
            ui.font = font;
            ui.windowSprite = S("UI/UI_DialogWindow");
            ui.buttonSprite = S("UI/UI_Button");
            ui.buttonPressedSprite = S("UI/UI_ButtonPressed");
            ui.buttonLockedSprite = S("UI/UI_ButtonLocked");
            ui.endCard = S("UI/UI_DevamiGelecek");
            ui.notebook = S("Props/Prop_Notebook");
            ui.rhythmBackground = S("Minigames/MG_RhythmStreet");
            ui.desktopBackground = S("Minigames/MG_Desktop_Clean") ?? S("Minigames/MG_Desktop");
            ui.day1Card = S("UI/UI_Day1");
            ui.day2Card = S("UI/UI_Day2");

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // ---------------------------------------------------------------- Dünya
            var world = new GameObject("World").transform;
            var locations = new List<Location>
            {
                Home(world), Office(world), Storage(world), Street(world), Alley(world),
                ManagerRoom(world), Corridor(world), Outside(world),
            };

            var edmundGo = new GameObject("Edmund", typeof(EdmundPuppet));
            edmundGo.transform.SetParent(world, false);
            var edmund = edmundGo.GetComponent<EdmundPuppet>();
            edmund.art = new EdmundPuppet.Art
            {
                torso = S("Edmund/Edmund_Torso"),
                armLeft = S("Edmund/Edmund_ArmLeft"),
                armRight = S("Edmund/Edmund_ArmRight"),
                legLeft = S("Edmund/Edmund_LegLeft"),
                legRight = S("Edmund/Edmund_LegRight"),
                faceSad = S("Edmund/Faces/Face_Sad"),
                faceHappy = S("Edmund/Faces/Face_Happy"),
                faceSurprised = S("Edmund/Faces/Face_Surprised"),
                faceWorried = S("Edmund/Faces/Face_Worried"),
                faceDizzy = S("Edmund/Faces/Face_Dizzy"),
                faceAmazed = S("Edmund/Faces/Face_Amazed"),
                hand = S("Characters/GiantHand"),
                rope = S("Edmund/Rope"),
                sitting = S("Edmund/Edmund_Sitting"),
                shadow = S("FX/Shadow"),
                sleeve = S("Characters/GiantHand_Sleeve"),
            };
            edmundGo.transform.position = W(440, 760);

            // ---------------------------------------------------------------- Yönetmen
            var director = new GameObject("StoryDirector", typeof(StoryDirector), typeof(AudioSource)).GetComponent<StoryDirector>();
            var src = director.GetComponent<AudioSource>();
            src.playOnAwake = false;
            director.ui = ui;
            director.edmund = edmund;
            director.cam = storyCam;
            director.mainCamera = cam;
            director.eventSystem = eventSystem;
            director.world = world;
            director.locations = locations.ToArray();
            director.sfx = src;
            director.scissors = S("Props/Prop_Scissors");
            director.drawerOpen = S("Props/Prop_DrawerOpen");

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Build Settings: hikâye ilk sahne; silinmiş sahneleri temizle
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && File.Exists(s.path)).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log("[Puppet] Built " + ScenePath);
        }

        [MenuItem("Puppet/Play Story")]
        public static void Play()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            if (!File.Exists(ScenePath)) Build();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        // ================================================================ Font

        /// <summary>Türkçe harfler (ş ğ ı İ) için dinamik TMP fontu. Ekibin varsayılan TMP fontu bunları içermiyor.</summary>
        static TMP_FontAsset LoadOrCreateFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null) return existing;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            if (ttf == null) return TMP_Settings.defaultFontAsset;
            Directory.CreateDirectory(Path.GetDirectoryName(FontPath));
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "Story SDF";
            AssetDatabase.CreateAsset(fa, FontPath);
            fa.material.name = "Story SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.atlasTextures[0].name = "Story SDF Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        // ================================================================ Yapı taşları

        static Location NewLocation(Transform world, LocationId id, Sprite bg, bool active)
        {
            var go = new GameObject(id.ToString(), typeof(Location));
            go.transform.SetParent(world, false);
            var loc = go.GetComponent<Location>();
            loc.id = id;
            if (bg != null) Background(go.transform, bg, 0f, false);
            loc.points = Child(go.transform, "Points");
            loc.props = Child(go.transform, "Props");
            loc.npcs = Child(go.transform, "Npcs");
            // Ön plan: karakterlerin önünde duran nesneler (masalar). Kamera yaklaşınca daha hızlı büyür.
            var fg = Child(go.transform, "Foreground");
            fg.gameObject.AddComponent<ParallaxLayer>();
            go.SetActive(active);
            return loc;
        }

        static void Background(Transform parent, Sprite bg, float x, bool flip)
        {
            var sr = new GameObject("Background", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = new Vector3(x, 0f, 0f);
            sr.sprite = bg;
            sr.sortingOrder = -100;
            sr.flipX = flip;
            sr.transform.localScale = Vector3.one * (ViewW / (bg.rect.width / bg.pixelsPerUnit));
        }

        static Transform Child(Transform parent, string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void Point(Location loc, string n, Vector3 pos)
        {
            var t = Child(loc.points, n);
            t.position = pos;
            var icon = EditorGUIUtility.IconContent("sv_label_1").image as Texture2D;
            if (icon != null) EditorGUIUtility.SetIconForObject(t.gameObject, icon);
        }

        static Transform Empty(Transform parent, string n, Vector3 pos)
        {
            var t = Child(parent, n);
            t.position = pos;
            return t;
        }

        /// <summary>Sprite'ı, anchor noktası (0-1, sol alttan) pos'a gelecek ve yüksekliği height birim olacak şekilde koyar.</summary>
        static SpriteRenderer SpriteAt(Transform parent, string n, Sprite s, Vector3 pos, float height, int order, Vector2 anchor)
        {
            var root = Empty(parent, n, pos);
            var sr = new GameObject("Sprite", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.sprite = s;
            sr.sortingOrder = order;
            if (s == null) return sr;
            float scale = height / (s.rect.height / s.pixelsPerUnit);
            sr.transform.localScale = Vector3.one * scale;
            var anchorPx = new Vector2(anchor.x * s.rect.width, anchor.y * s.rect.height);
            sr.transform.localPosition = (Vector3)((s.pivot - anchorPx) / s.pixelsPerUnit * scale);
            return sr;
        }

        /// <summary>Ayakların altında yumuşak gölge: karakter zemine basar.</summary>
        static void Shadow(Transform parent, Vector3 feet, float width)
        {
            var sh = S("FX/Shadow");
            if (sh == null) return;
            var sr = new GameObject("Shadow", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.position = feet;
            sr.sprite = sh;
            sr.sortingOrder = -50;
            sr.transform.localScale = Vector3.one * (width / (sh.rect.width / sh.pixelsPerUnit));
        }

        static SpriteRenderer Rope(Transform parent, Vector3 a, Vector3 b, float width, Color c, int order)
        {
            var rope = S("Edmund/Rope");
            var sr = new GameObject("Rope", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            Vector3 d = b - a;
            sr.transform.position = (a + b) * 0.5f;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            sr.sortingOrder = order;
            sr.color = c;
            if (rope != null)
            {
                sr.sprite = rope;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                float natural = rope.rect.width / rope.pixelsPerUnit;
                float scale = width / natural;
                sr.transform.localScale = Vector3.one * scale;
                sr.size = new Vector2(natural, d.magnitude / scale);
            }
            return sr;
        }

        // Karakter çizimleri Edmund_Full ile aynı 1024x1536 tuvalde: Edmund 1457 px boyunda ve oyunda ~3.9 birim.
        // Bu yüzden tüm karakterler tuvale göre ölçeklenir (1536 px = 4.11 birim): çizildikleri boy oranı korunur.
        const float CanvasUnits = 1536f * 3.9f / 1457f;
        /// <summary>Çizimin üst kenarında ipin çıktığı yerler (0-1, soldan). Çizimde ip yoksa boş.</summary>
        static List<float> StringXs(Sprite s)
        {
            var xs = new List<float>();
            if (s == null) return xs;
            var tex = new Texture2D(2, 2);
            if (!tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(s)))) return xs;
            int y = tex.height - 3, start = -1;
            for (int x = 0; x <= tex.width; x++)
            {
                bool on = x < tex.width && tex.GetPixel(x, y).a > 0.5f;
                if (on && start < 0) start = x;
                if (!on && start >= 0) { xs.Add((start + x) * 0.5f / tex.width); start = -1; }
            }
            Object.DestroyImmediate(tex);
            return xs;
        }
        /// <summary>Çizimin en alttaki dolu satırı (0-1, alttan): ayaklar buraya oturur.</summary>
        static float FeetAnchor(Sprite s)
        {
            if (s == null) return 0.02f;
            var tex = new Texture2D(2, 2);
            if (!tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(s)))) return 0.02f;
            int bottom = 0;
            for (int y = 0; y < tex.height && bottom == 0; y++)
                for (int x = 0; x < tex.width; x += 2)
                    if (tex.GetPixel(x, y).a > 0.3f) { bottom = y; break; }
            float n = (float)bottom / tex.height;
            Object.DestroyImmediate(tex);
            return n;
        }

        static List<Sprite> Coworkers()
        {
            var list = new List<Sprite>();
            for (int i = 1; i <= 6; i++) { var s = S("Characters/Coworker" + i); if (s != null) list.Add(s); }
            if (list.Count == 0 && S("Characters/Coworker") != null) list.Add(S("Characters/Coworker"));
            return list;
        }

        /// <summary>Çalışan kukla: çizim, tavana giden ipler (Gün 1) ve tepesinde dev el (Gün 2).</summary>
        /// <summary>Dev el çizimleri: GiantHand.png, GiantHand2.png, GiantHand3.png ... (kol şeridi hariç).</summary>
        static List<Sprite> Hands()
        {
            var list = new List<Sprite>();
            if (S("Characters/GiantHand") != null) list.Add(S("Characters/GiantHand"));
            for (int i = 2; i <= 8; i++) { var h = S("Characters/GiantHand" + i); if (h != null) list.Add(h); }
            return list;
        }

        /// <summary>Çizimin üst kenarındaki dolu bölge: (merkez x, genişlik), 0-1. Elin kolu buradan yukarı uzatılır.</summary>
        static Vector2 TopSpan(Sprite s)
        {
            var tex = new Texture2D(2, 2);
            if (!tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(s)))) return new Vector2(0.64f, 0.38f);
            int y = tex.height - 3, min = -1, max = -1;
            for (int x = 0; x < tex.width; x++)
                if (tex.GetPixel(x, y).a > 0.5f) { if (min < 0) min = x; max = x; }
            float w = tex.width;
            Object.DestroyImmediate(tex);
            return min < 0 ? new Vector2(0.64f, 0.38f) : new Vector2((min + max) * 0.5f / w, (max - min) / w);
        }

        static void Worker(Transform parent, string n, Sprite s, Vector3 feet, float scale, float tint, int order, int handVariant = 0)
        {
            var root = Empty(parent, n, feet);
            var npc = root.gameObject.AddComponent<WorkerNpc>();
            Shadow(root, feet, 1.7f * scale);
            var visual = Child(root, "Visual");
            npc.visual = visual;
            float totalH = CanvasUnits * scale;
            float feetN = FeetAnchor(s);
            var sr = SpriteAt(visual, "Body", s, feet, totalH, order, new Vector2(0.5f, feetN));
            sr.color = new Color(tint, tint, tint, 1f);

            float topY = feet.y + totalH * (1f - feetN);
            float imgW = s != null ? totalH * s.rect.width / s.rect.height : 2.9f * scale;
            var ropeColor = new Color(0.8f * tint, 0.65f * tint, 0.45f * tint);

            var ceiling = Child(visual, "CeilingStrings");
            npc.ceilingStrings = ceiling.gameObject;
            var handGo = Child(visual, "Hand");
            npc.hand = handGo.gameObject;
            Vector3 ring = new Vector3(feet.x, topY + 1.2f * scale, feet.z);
            // İpler çizimin üst kenarından devam eder (ipsiz çizimlere kod ip eklemez)
            foreach (float nx in StringXs(s))
            {
                var a = new Vector3(feet.x + (nx - 0.5f) * imgW, topY - 0.05f, feet.z);
                Rope(ceiling, a, a + Vector3.up * 12f, 0.05f * scale, ropeColor, order - 1);
                Rope(handGo, a, ring + new Vector3((nx - 0.5f) * 0.3f * scale, 0, 0), 0.05f * scale, ropeColor, order - 1);
            }
            var hands = Hands();
            var hand = hands.Count > 0 ? hands[handVariant % hands.Count] : null;
            if (hand != null)
            {
                float handH = 2.5f * scale;
                // El, iplerin toplandığı noktaya alt kenarının ortasından oturur
                var hsr = SpriteAt(handGo, "GiantHand", hand, ring, handH, order + 1, new Vector2(0.5f, FeetAnchor(hand)));
                hsr.color = sr.color;
                float handW = handH * hand.rect.width / hand.rect.height;
                var span = TopSpan(hand);
                var bottomOfSleeve = new Vector3((span.x - 0.5f) * handW, handH * (1f - FeetAnchor(hand)) - 0.02f, 0f);
                EdmundPuppet.AddSleeve(hsr.transform.parent, S("Characters/GiantHand_Sleeve"), bottomOfSleeve, span.y * handW, order + 1);
                foreach (var srr in hsr.transform.parent.GetComponentsInChildren<SpriteRenderer>()) if (srr.name == "SleeveUp") srr.color = sr.color;
            }
            handGo.gameObject.SetActive(false);
        }

        /// <summary>İpsiz karakter (patron, çalgıcı). Çizim yoksa çalışan çiziminin koyu silueti yer tutar.</summary>
        static void Free(Transform parent, string n, string artName, Vector3 feet, float scale, int order)
        {
            var s = S("Characters/" + artName);
            bool placeholder = s == null;
            if (placeholder) s = Coworkers().FirstOrDefault();
            var root = Empty(parent, n, feet);
            Shadow(root, feet, 1.8f * scale);
            var sr = SpriteAt(root, "Body", s, feet, CanvasUnits * scale, order, new Vector2(0.5f, FeetAnchor(s)));
            if (placeholder) sr.color = new Color(0.12f, 0.1f, 0.12f, 1f);
        }

        // ================================================================ Mekânlar

        static Location Home(Transform world)
        {
            var l = NewLocation(world, LocationId.Home, S("Backgrounds/BG_Home"), true);
            // Edmund yatakta uyurken: Edmund_InBed çizimi arka plandaki yatağın üstüne oturur
            var inBed = S("Edmund/Edmund_InBed");
            if (inBed != null)
            {
                float bedW = 360f / RefW * ViewW;
                var bedArt = SpriteAt(l.props, "InBed", inBed, W(165, 688), bedW * inBed.rect.height / inBed.rect.width, 9, new Vector2(0.5f, FeetAnchor(inBed)));
                bedArt.transform.parent.gameObject.SetActive(false);
            }
            Point(l, "bedSide", W(380, 760));
            Point(l, "bed", W(345, 505));
            Point(l, "wake", W(440, 760));
            Point(l, "coffee", W(985, 760));
            Point(l, "door", W(1420, 760));
            return l;
        }

        static Location Office(Transform world)
        {
            if (S("Backgrounds/BG_Office_Empty") != null && S("Props/Prop_OfficeDesk") != null) return OfficeLayered(world);
            var l = NewLocation(world, LocationId.Office, S("Backgrounds/BG_Office"), false);
            var workers = Coworkers();
            // İki çalışan ilk masa grubunda, biri üçüncüde; ortadaki grup Edmund'un masası
            float[] xs = { 310f, 460f, 1040f };
            for (int i = 0; i < xs.Length; i++)
                Worker(l.npcs, "Worker" + (i + 1), workers.Count > 0 ? workers[i % workers.Count] : null, W(xs[i], 705), 1f, 1f, 5);
            // Patron camlı odasında, uzakta (küçük)
            Free(l.npcs, "Boss", "Boss", W(1480, 388), 0.55f, 4);
            Empty(l.props, "Screen", W(765, 478));
            Point(l, "entrance", W(100, 705));
            Point(l, "entranceIn", W(175, 705));
            Point(l, "storage", W(1210, 705));
            Point(l, "desk", W(765, 705));
            Point(l, "deskL", W(560, 705));
            Point(l, "stairs", W(1390, 705));
            Point(l, "bossExit", W(1665, 388));
            return l;
        }

        /// <summary>
        /// Katmanlı ofis (2.5D): masasız oda arkada, çalışanlar ve Edmund ortada, masalar önde.
        /// Masalar gövdeleri örter; kişiler masa başında oturuyor gibi görünür. Kamera yaklaşınca masalar daha hızlı büyür.
        /// </summary>
        static Location OfficeLayered(Transform world)
        {
            var l = NewLocation(world, LocationId.Office, S("Backgrounds/BG_Office_Empty"), false);
            const float S8 = 0.8f;                       // derin oda: karakterler küçük
            l.characterScale = S8;
            var desk = S("Props/Prop_OfficeDesk");
            float deskW = 470f, deskBottom = 800f, seatY = 765f;
            float deskWU = deskW / RefW * ViewW;
            float deskHpx = deskW * desk.rect.height / desk.rect.width;
            float[] groups = { 470f, 1120f };
            // Masa görselinde iki monitör %28.9 ve %70.8'de; kişiler monitörlerin arkasına oturur
            float Seat(int g, int side) => groups[g] + ((side == 0 ? 0.289f : 0.708f) - 0.5f) * deskW;

            var fg = l.transform.Find("Foreground");
            for (int g = 0; g < groups.Length; g++)
                SpriteAt(fg, "Desk" + (g + 1), desk, W(groups[g], deskBottom), deskWU * desk.rect.height / desk.rect.width, 20, new Vector2(0.5f, FeetAnchor(desk)));

            var workers = Coworkers();
            var seats = new[] { Seat(0, 0), Seat(0, 1), Seat(1, 0) };
            for (int i = 0; i < seats.Length; i++)
                Worker(l.npcs, "Worker" + (i + 1), workers.Count > 0 ? workers[i % workers.Count] : null, W(seats[i], seatY), S8, 1f, 5, i);
            // Patron sağdaki camlı odada
            Free(l.npcs, "Boss", "Boss", W(1440, 680), 0.62f, 4);

            float edSeat = Seat(1, 1);
            Empty(l.props, "Screen", W(edSeat, deskBottom - deskHpx + deskHpx * 0.11f));
            Point(l, "entrance", W(860, 560));
            Point(l, "entranceIn", W(800, 690));
            Point(l, "desk", W(edSeat, seatY));
            Point(l, "storage", W(330, 600));
            Point(l, "deskL", W(800, 700));
            Point(l, "stairs", W(1300, 700));
            Point(l, "bossExit", W(1585, 680));
            return l;
        }

        static Location Storage(Transform world)
        {
            var l = NewLocation(world, LocationId.StorageRoom, S("Backgrounds/BG_StorageRoom"), false);
            float[] drawerY = { 330f, 408f, 486f, 563f };
            for (int i = 0; i < 4; i++) Empty(l.props, "Drawer" + (i + 1), W(857, drawerY[i]));
            Point(l, "door", W(100, 720));
            Point(l, "cabinet", W(650, 720));
            return l;
        }

        static Location Street(Transform world)
        {
            var l = NewLocation(world, LocationId.Street, S("Backgrounds/BG_Street"), false);
            Free(l.npcs, "Busker", "Busker", W(960, 665), 0.95f, 5);
            Point(l, "start", W(80, 665));
            Point(l, "streetMid", W(450, 665));
            Point(l, "busker", W(800, 665));
            Point(l, "alley", W(1440, 665));
            return l;
        }

        static Location Alley(Transform world)
        {
            var l = NewLocation(world, LocationId.Alley, S("Backgrounds/BG_Alley"), false);
            SpriteAt(l.props, "Cardboard", S("Props/Prop_Cardboard"), W(1265, 690), 0.95f, 3, new Vector2(0.5f, 0.05f));
            Point(l, "entry", W(130, 672));
            Point(l, "bin", W(560, 672));
            Point(l, "cardboard", W(1110, 672));
            return l;
        }

        static Location ManagerRoom(Transform world)
        {
            var l = NewLocation(world, LocationId.ManagerRoom, S("Backgrounds/BG_ManagerRoom"), false);
            Empty(l.props, "Screen", W(690, 445));
            Empty(l.props, "Notebook", W(920, 492));
            Empty(l.props, "Safe", W(1405, 440));
            Point(l, "door", W(95, 745));
            Point(l, "inside", W(250, 745));
            Point(l, "desk", W(470, 745));
            Point(l, "safe", W(1215, 745));
            return l;
        }

        static Location Corridor(Transform world)
        {
            float len = StoryTuning.EscapeLength;
            var l = NewLocation(world, LocationId.Corridor, null, false);
            // Görsel ayna çevrilerek döşenir: her ek yerinde kenarlar birebir aynı
            var bg = S("Backgrounds/BG_EscapeCorridor");
            if (bg != null)
                for (int i = -1; i < Mathf.CeilToInt(len / ViewW) + 3; i++) Background(l.transform, bg, i * ViewW, i % 2 != 0);
            float floor = W(0, 720).y;

            // Arkada izleyen elli çalışanlar (koyu, küçük: uzakta)
            var workers = Coworkers();
            int w = 0;
            for (float x = 30f; x < len - 20f; x += 55f, w++)
                if (workers.Count > 0)
                {
                    Worker(l.npcs, "Watcher" + w, workers[w % workers.Count], new Vector3(x, floor + 0.9f, 0f), 0.75f, 0.55f, 2);
                    l.npcs.Find("Watcher" + w).Find("Visual/Hand").gameObject.SetActive(true);
                    l.npcs.Find("Watcher" + w).Find("Visual/CeilingStrings").gameObject.SetActive(false);
                }

            var obstacles = Child(l.props, "Obstacles");
            var kinds = new[] { S("Props/Prop_DrawerOpen"), S("Props/Prop_Safe"), S("Props/Prop_Cardboard") };
            float[] heights = { 1.5f, 1.6f, 0.75f };
            var rng = new System.Random(5);
            int k = 0;
            for (float x = 22f; x < len - 15f; x += 14f + (float)rng.NextDouble() * 9f, k++)
                SpriteAt(obstacles, "Obstacle" + k, kinds[k % 3], new Vector3(x, floor, 0f), heights[k % 3], 8, new Vector2(0.5f, 0.02f));

            var door = SpriteAt(l.props, "Exit", S("Props/Prop_DoorOpen"), new Vector3(len, floor, 0f), 4.8f, 6, new Vector2(0.5f, 0.02f));
            var glow = new GameObject("ExitGlow", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            glow.transform.SetParent(door.transform.parent, false);
            glow.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            glow.transform.localScale = new Vector3(2.2f, 4.4f, 1f);
            glow.sprite = EdmundPuppet.WhiteSprite;
            glow.color = new Color(1f, 0.95f, 0.8f, 0.85f);
            glow.sortingOrder = 5;
            var label = new GameObject("ExitLabel", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(door.transform.parent, false);
            label.transform.localPosition = new Vector3(0f, 5.4f, 0f);
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            label.text = "ÇIKIŞ";
            label.fontSize = 8;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.45f, 1f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(6f, 2f);
            label.sortingOrder = 7;

            Point(l, "start", new Vector3(3f, floor, 0f));
            Point(l, "exit", new Vector3(len, floor, 0f));
            l.cameraMinX = 0f;
            l.cameraMaxX = len - 2f;
            return l;
        }

        static Location Outside(Transform world)
        {
            var l = NewLocation(world, LocationId.Outside, S("Backgrounds/BG_Outside"), false);
            Point(l, "door", W(380, 662));
            Point(l, "center", W(820, 662));
            return l;
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PuppetGame.Story
{
    /// <summary>
    /// Hikâyenin yönetmeni: mekân geçişleri, bölümler ve senaryonun tamamı (tek coroutine).
    /// Metinleri ve sırayı buradan düzenle. Sahne: Puppet ▸ Build Story Scene.
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        [Header("Sahne")]
        public StoryUI ui;
        public EdmundPuppet edmund;
        public StoryCamera cam;
        public Camera mainCamera;
        public GameObject eventSystem;
        public Transform world;
        public Location[] locations;
        public AudioSource sfx;

        [Header("Görseller")]
        public Sprite scissors;
        public Sprite drawerOpen;

        public StoryState State { get; private set; }
        public Location Here { get; private set; }
        int pick;
        Transform openDrawer;

        void Start()
        {
            StorySfx.Init(sfx);
            ui.Rejected = () => { edmund.Jerk(); cam.Shake(0.2f, 0.08f); };
            StartChapter(Chapter.Day1);
        }

        void Update()
        {
            StoryInput.Hook();
            if (StoryInput.Pressed(Key.F5)) StartChapter(Chapter.Day1);
            else if (StoryInput.Pressed(Key.F6)) StartChapter(Chapter.Day1Street);
            else if (StoryInput.Pressed(Key.F7)) StartChapter(Chapter.Day2);
            else if (StoryInput.Pressed(Key.F8)) StartChapter(Chapter.Final);
            if (State != null && State.Ended && StoryInput.Pressed(Key.R)) StartChapter(Chapter.Day1);
        }

        void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void StartChapter(Chapter c)
        {
            StopAllCoroutines();
            BalloonBridge.Cleanup();
            SetStoryVisible(true);
            ui.ResetAll();
            edmund.ResetState();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            openDrawer = null;

            State = StoryState.New(c);
#if UNITY_EDITOR
            Debug.Log("[Story] " + c + " · çekmece " + State.DrawerNo + " · şifre " + State.Password + " · kasa " + State.SafeCode);
#endif
            edmund.SetCuts(State.ArmsCut, State.HeadCut, State.LegsCut);
            StartCoroutine(Run(c));
        }

        /// <summary>Balon oyunu gibi ek sahneler sırasında hikâyeyi tamamen gizle.</summary>
        public void SetStoryVisible(bool v)
        {
            if (mainCamera != null)
            {
                mainCamera.enabled = v;
                var l = mainCamera.GetComponent<AudioListener>();
                if (l != null) l.enabled = v;
            }
            if (ui != null && ui.canvas != null) ui.canvas.enabled = v;
            if (eventSystem != null) eventSystem.SetActive(v);
            if (world != null) world.gameObject.SetActive(v);
        }

        /// <summary>Mekânı aç, Edmund'u noktaya koy, kamerayı ayarla.</summary>
        public Location Goto(LocationId id, string point)
        {
            Location target = null;
            foreach (var l in locations)
            {
                bool on = l.id == id;
                l.gameObject.SetActive(on);
                if (on) target = l;
            }
            Here = target;
            target.SetDay(State.Day);

            edmund.StopAllCoroutines();
            edmund.Walking = false;
            edmund.SetSitInstant(false);
            edmund.transform.rotation = Quaternion.identity;
            edmund.SetBaseScale(target.characterScale);
            var p = target.Point(point);
            edmund.transform.position = new Vector3(p.x, p.y, edmund.transform.position.z);
            edmund.SetVisible(true);
            edmund.SnapHand();

            bool scrolling = target.cameraMaxX > target.cameraMinX;
            cam.Frame(scrolling ? edmund.transform : null, target.cameraMinX, target.cameraMaxX, true);
            return target;
        }

        // ================================================================ Kısayollar

        static Option O(string label, string locked = null) => new Option(label, locked);
        IEnumerator Choose(string title, params Option[] opts) => ui.Choose(title, opts, i => pick = i);
        IEnumerator Say(string who, string text) => ui.Say(who, text);
        IEnumerator Walk(string point, float speed = StoryTuning.WalkSpeed) => edmund.WalkTo(Here.Point(point), speed);
        static IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }
        EdmundPuppet.Art Faces => edmund.art;

        // ---------------------------------------------------------------- Yatak
        // Home mekânında "InBed" objesi (Edmund_InBed çizimi) varsa yatakta o görünür; yoksa Edmund döndürülüp yatırılır.

        GameObject InBedArt => Here != null && Here.Prop("InBed") != null ? Here.Prop("InBed").gameObject : null;

        void LieInBedInstant()
        {
            var art = InBedArt;
            if (art != null) { edmund.SetVisible(false); art.SetActive(true); }
            else edmund.LieInstant(Here.Point("bed"));
        }

        IEnumerator LieInBed()
        {
            var art = InBedArt;
            if (art == null) { yield return edmund.LieDown(Here.Point("bed")); yield break; }
            yield return edmund.WalkTo(Here.Point("bedSide"));
            yield return ui.Fade(1f, 0.25f);
            edmund.SetVisible(false);
            art.SetActive(true);
            yield return ui.Fade(0f, 0.3f);
        }

        IEnumerator GetUp()
        {
            var art = InBedArt;
            if (art == null || !art.activeSelf) { yield return edmund.WakeUp(Here.Point("wake")); yield break; }
            // El ipleri çeker: yatak çizimi kaybolur, Edmund yanında dikilir
            cam.Shake(0.2f, 0.08f);
            art.SetActive(false);
            edmund.transform.position = Here.Point("wake");
            edmund.transform.rotation = Quaternion.identity;
            edmund.SetBaseScale(Here.characterScale);
            edmund.SetVisible(true);
            edmund.SnapHand();
            edmund.Jerk();
            yield return Wait(0.5f);
        }

        IEnumerator Go(LocationId id, string point)
        {
            yield return ui.Fade(1f, 0.4f);
            Goto(id, point);
            yield return null;
            yield return ui.Fade(0f, 0.5f);
        }

        // ================================================================ Akış

        IEnumerator Run(Chapter c)
        {
            if (c <= Chapter.Day1) yield return Day1Morning();
            if (c <= Chapter.Day1Street) yield return Day1Evening();
            if (c <= Chapter.Day2) yield return Day2();
            yield return Final();
        }

        // ---------------------------------------------------------------- GÜN 1

        IEnumerator Day1Morning()
        {
            Goto(LocationId.Home, "wake");
            LieInBedInstant();
            ui.SetFade(0f);
            yield return ui.DayCard(1, "Pazartesi", 1.6f);

            StorySfx.Play("alarm");
            yield return Say("", "Alarm çalıyor. Yine aynı sabah.");
            yield return GetUp();
            yield return Say("Edmund", "Kalkmak istemiyorum... ama ipler çoktan gerildi.");

            yield return Choose("Ne yapacaksın?",
                O("İşe git"),
                O("Kahve yap", "El kahveye izin vermiyor."),
                O("Yatağa geri dön", "El seni yatağa bırakmıyor."));

            yield return Walk("door");
            yield return Go(LocationId.Office, "entrance");
            yield return Walk("entranceIn");
            yield return Say("", "Ofis. Herkes yerinde. Herkes aynı.");

            yield return Choose("Ne yapacaksın?",
                O("Masana otur"),
                O("Ofisi gez", "Gezmek mi? El seni masana yönlendiriyor."),
                O("Dışarı çık", "Mesai daha yeni başladı."));

            yield return Walk("desk");
            yield return edmund.SitDown();

            StoryScreen screen = null;
            yield return EnterMonitor(ScreenStyle.Terminal, s => screen = s);
            yield return ui.ForcedYes(screen.Area, "İpleri ellerine geri almak ister misin?", "Artık zorundasın.");

            bool balloon = false;
            yield return BalloonBridge.Run(this, r => balloon = r);
            yield return ui.Fade(0f, 0.4f);

            StoryUI.Clear(screen.Area);
            ui.Txt(screen.Area, "> YEDEK MALZEME ODASI\n> ÇEKMECE " + State.DrawerNo, 64, new Color(0.45f, 1f, 0.55f), new Vector2(1400, 300), Vector2.zero);
            yield return Say("Ekran", "Ofisteki yedek malzeme odasına git. " + State.DrawerNo + ". çekmeceyi aç.");
            yield return ExitMonitor(screen);
            yield return edmund.StandUp();

            yield return Choose("Ne yapacaksın?",
                O("Yedek malzeme odasına git"),
                O("Ofisi gez", "Önce ipucunu takip et."),
                O("Dışarı çık", "Mesai bitmedi."));

            yield return Walk("storage");
            yield return Go(LocationId.StorageRoom, "door");
            yield return Walk("cabinet");

            string[] junk =
            {
                "Ataşlar, eski raporlar ve bir kurumuş kalem.",
                "Toner kartuşları. Hepsi boş.",
                "Yüzlerce aynı form. \"Mesai onay belgesi.\"",
                "Kırık bir zımba. İçinde bir not: \"Burada değil.\"",
            };
            while (true)
            {
                yield return Choose("Hangi çekmece?", O("1. çekmece"), O("2. çekmece"), O("3. çekmece"), O("4. çekmece"));
                yield return OpenDrawer(pick + 1);
                if (pick + 1 == State.DrawerNo) break;
                yield return Say("", junk[pick]);
                yield return CloseDrawer();
            }
            yield return FindScissors(openDrawer.position + new Vector3(0, 0.9f, 0), StringGroup.Arms, 1);
            yield return CloseDrawer();
            yield return Say("Edmund", "Kollarım... kollarım artık bana ait.");
            yield return Say("", "Saat 18:00. Mesai bitti.");

            yield return Go(LocationId.Office, "storage");
            yield return Choose("Ne yapacaksın?",
                O("Masana otur", "Bugünlük yeter."),
                O("Ofisi gez", "Herkes çıkıyor."),
                O("Dışarı çık"));
            yield return Walk("entrance");
        }

        IEnumerator Day1Evening()
        {
            yield return Go(LocationId.Street, "start");
            yield return Say("", "Eve dönüş yolu. Her akşamki gibi.");
            yield return Walk("streetMid");
            StorySfx.Note(0);
            yield return Wait(0.3f);
            StorySfx.Note(2);
            yield return Say("", "Köşede bir sokak çalgıcısı çalıyor. Tepesinde... hiç ip yok.");
            yield return Walk("busker");
            yield return Say("Çalgıcı", "Hey, sen! İplerin biraz gevşemiş gibi.");

            var screen = ui.CreateScreen(ScreenStyle.Street);
            ui.SetFade(1f);
            yield return ui.Fade(0f, 0.4f);
            yield return ui.ForcedYes(screen.Area, "Sana bir nota vermemi ister misin?", "Dinlemek zorundasın.");
            yield return RhythmMinigame.Run(ui, screen);
            yield return ui.Fade(1f, 0.35f);
            ui.DestroyScreen(screen);
            yield return ui.Fade(0f, 0.4f);

            yield return Say("Çalgıcı", "Fena çalmadın. Şu ara sokağa gir, kartonun altına bak.");
            yield return Walk("alley");
            yield return Go(LocationId.Alley, "entry");

            while (true)
            {
                yield return Choose("Ne yapacaksın?", O("Kartonu kaldır"), O("Çöp kutusuna bak"), O("Geri dön", "Çalgıcı kartonu söyledi."));
                if (pick == 0) break;
                yield return Walk("bin");
                yield return Say("", "Sadece çöp. Ve bir sürü kopmuş ip.");
            }
            yield return Walk("cardboard");
            var box = Here.Prop("Cardboard");
            Vector3 under = box != null ? box.position : edmund.transform.position + Vector3.right * 1.5f;
            if (box != null) yield return Lift(box);
            yield return FindScissors(under + new Vector3(0, 0.6f, 0), StringGroup.Head, 2);
            yield return Say("Edmund", "Başım hafifledi. Artık istediğim yere bakabiliyorum.");
            yield return Say("", "Eve nasıl vardığını hatırlamıyorsun bile.");
            yield return ui.Fade(1f, 1f);
        }

        // ---------------------------------------------------------------- GÜN 2

        IEnumerator Day2()
        {
            State.Day = 2;
            ui.SetFade(1f);
            Goto(LocationId.Home, "wake");
            LieInBedInstant();
            ui.SetFade(0f);
            yield return ui.DayCard(2, "Salı", 1.6f);

            StorySfx.Play("alarm");
            yield return Say("", "Yine sabah. Ama bu sefer ipler biraz daha gevşek.");
            yield return GetUp();

            bool coffee = false, bed = false;
            while (!(coffee && bed))
            {
                yield return Choose("Ne yapacaksın?",
                    O("İşe git"),
                    O("Kahve yap", coffee ? "Zaten bir kahve içtin." : null),
                    O("Yatağa geri dön", bed ? "Denedin. Bırakmadı." : null));
                if (pick == 0) break;
                if (pick == 1)
                {
                    yield return Walk("coffee");
                    yield return Wait(0.6f);
                    edmund.SetFace(Faces.faceWorried);
                    yield return Say("Edmund", "Kahvenin tadı bile dünküyle aynı.");
                    edmund.SetFace(null);
                    edmund.Jerk();
                    yield return Say("", "İpler seni yine kapıya doğru çekiyor.");
                    coffee = true;
                }
                else
                {
                    yield return Walk("wake");
                    yield return LieInBed();
                    yield return Say("Edmund", "Biraz daha... sadece beş dakika.");
                    yield return GetUp();
                    yield return Say("", "El buna izin vermiyor.");
                    bed = true;
                }
            }
            if (coffee && bed)
            {
                yield return Say("", "Başka seçenek kalmadı.");
                edmund.Jerk();
            }
            yield return Walk("door", StoryTuning.WalkSpeed * 1.3f);

            yield return Go(LocationId.Office, "entrance");
            yield return Walk("entranceIn");
            yield return Say("", "Ofis. Ama bugün bir şeyler farklı görünüyor.");
            yield return Choose("Ne yapacaksın?", O("Masana otur", "Önce etrafına bir bak."), O("Ofisi gez"));

            yield return Walk("deskL");
            edmund.SetFace(Faces.faceSurprised);
            yield return Say("Edmund", "Herkesin tepesinde... bir el var.");
            edmund.SetFace(Faces.faceWorried);
            yield return Say("Edmund", "Hepimiz aynı iplere bağlıyız.");
            yield return Walk("stairs");
            yield return Wait(0.4f);
            edmund.SetFace(Faces.faceAmazed);
            yield return Say("Edmund", "Ama patronun tepesinde el yok! O... kendi kendini yönetiyor.");
            edmund.SetFace(null);

            yield return Choose("Ne yapacaksın?", O("Masana otur"), O("Ofisi gez", "Gördüğünü gördün."));
            yield return Walk("desk");
            yield return edmund.SitDown();
            yield return Say("", "Masanda oturup patronu izliyorsun.");
            yield return Wait(0.8f);
            var boss = Here.npcs != null ? Here.npcs.Find("Boss") : null;
            if (boss != null)
            {
                var exit = Here.Point("bossExit");
                while (Mathf.Abs(boss.position.x - exit.x) > 0.02f)
                {
                    boss.position = Vector3.MoveTowards(boss.position, new Vector3(exit.x, boss.position.y, boss.position.z), 2.2f * Time.deltaTime);
                    yield return null;
                }
                boss.gameObject.SetActive(false);
            }
            StorySfx.Play("thud", 0.4f);
            yield return Say("", "Patron odasından çıktı. Kapı aralık kaldı.");

            yield return Choose("Ne yapacaksın?", O("Odasını gez"), O("Masanda kal", "Bu fırsat bir daha gelmez."));
            yield return edmund.StandUp();
            yield return Walk("stairs");
            yield return Go(LocationId.ManagerRoom, "door");
            yield return Walk("inside");
            yield return Say("", "Patronun odası. Masada açık bir defter duruyor.");

            while (!State.LegsCut)
            {
                yield return Choose("Ne yapacaksın?",
                    O(State.NotebookRead ? "Defteri tekrar oku" : "Defteri incele"),
                    O(State.FileOpened ? "Bilgisayar (dosya açık)" : "Bilgisayara otur", State.FileOpened ? "Dosyayı zaten açtın." : null),
                    O("Kasaya bak"));

                if (pick == 0)
                {
                    yield return Walk("desk");
                    yield return ui.ShowNote("Yapılacaklar",
                        "- Pazartesi toplantısı\n- Çalışanların iplerini kontrol et\n- Kasayı kilitle!\n\nBilgisayar şifresi: " + State.Password);
                    State.NotebookRead = true;
                }
                else if (pick == 1)
                {
                    yield return Walk("desk");
                    if (!State.NotebookRead)
                    {
                        yield return Say("Edmund", "Şifre istiyor. Bir yere not etmiş olmalı.");
                        continue;
                    }
                    yield return edmund.SitDown();
                    StoryScreen screen = null;
                    yield return EnterMonitor(ScreenStyle.Desktop, s => screen = s);
                    bool ok = false;
                    yield return ui.CodeEntry(screen.Area, "PATRON GİRİŞİ\nŞifre:", State.Password, false, r => ok = r);
                    if (ok)
                    {
                        StoryUI.Clear(screen.Area);
                        yield return CursorMinigame.Run(ui, screen, State.SafeCode);
                        State.FileOpened = true;
                    }
                    yield return ExitMonitor(screen);
                    yield return edmund.StandUp();
                }
                else
                {
                    yield return Walk("safe");
                    if (!State.FileOpened)
                    {
                        yield return Say("Edmund", "Dört haneli bir şifre istiyor. Bilmiyorum.");
                        continue;
                    }
                    bool ok = false;
                    yield return ui.CodeEntry(null, "KASA", State.SafeCode, true, r => ok = r);
                    if (!ok) continue;
                    var safe = Here.Prop("Safe");
                    yield return OpenSafe(safe);
                    yield return FindScissors(safe.position + new Vector3(0, -0.3f, 0), StringGroup.Legs, 3);
                    yield return Say("Edmund", "Bacaklarım... Artık kendi adımlarımı atabilirim.");
                }
            }
        }

        // ---------------------------------------------------------------- FİNAL

        IEnumerator Final()
        {
            if (Here == null || Here.id != LocationId.ManagerRoom)
            {
                ui.SetFade(1f);
                Goto(LocationId.ManagerRoom, "safe");
                yield return ui.Fade(0f, 0.5f);
            }

            edmund.HandShake = 0.1f;
            edmund.SetFace(Faces.faceSurprised);
            cam.Shake(2.5f, 0.15f);
            StorySfx.Play("alarm");
            yield return Say("", "Yukarıdaki el bir anda boşluğu hissediyor. Sarsılıyor.");
            edmund.HandShake = 0.25f;
            cam.Shake(1.5f, 0.3f);
            StorySfx.Play("alarm");
            yield return ui.Banner("BU OFİSTEN KAÇ!", "", new Color(1f, 0.3f, 0.25f), 1.0f, false);

            yield return EscapeRun.Run(this);

            yield return Go(LocationId.Outside, "door");
            edmund.SetHandVisible(false);
            edmund.HandShake = 0f;
            yield return Walk("center", StoryTuning.WalkSpeed * 0.7f);
            yield return Wait(0.5f);
            for (float t = 0; t < 1f; t += Time.deltaTime) { edmund.HeadLook = Mathf.Lerp(0f, 30f, t); yield return null; }
            yield return Wait(0.6f);
            edmund.SetFace(Faces.faceHappy);
            yield return Say("Edmund", "Sonunda...");
            edmund.SetFace(Faces.faceDizzy);
            yield return edmund.Faint();
            yield return Wait(1f);
            yield return ui.Fade(1f, 1.5f);
            yield return Wait(1f);

            // Karanlıkta bir ip sesi ve yeni bir elin gölgesi
            StorySfx.Play("twang");
            var shadow = StoryUI.Rect(ui.FadeLayer, "NewHand", new Vector2(700, 760), new Vector2(0, 260));
            var shade = shadow.gameObject.AddComponent<UnityEngine.UI.Image>();
            shade.sprite = edmund.art.hand;
            shade.preserveAspect = true;
            shade.color = new Color(0.18f, 0.18f, 0.2f, 0f);
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                shade.color = new Color(0.18f, 0.18f, 0.2f, Mathf.Sin(t / 1.6f * Mathf.PI) * 0.6f);
                yield return null;
            }
            Destroy(shadow.gameObject);
            yield return Wait(0.8f);

            ui.SetFade(0f);
            yield return ui.ShowCard(2.5f);
            State.Ended = true;
        }

        // ================================================================ Sahne parçaları

        /// <summary>Kamera Edmund'a, sonra monitöre yaklaşır; beyaz flaşla 2D minigame ekranına geçilir.</summary>
        IEnumerator EnterMonitor(ScreenStyle style, System.Action<StoryScreen> onReady)
        {
            // Masalar kameraya dönük (monitörlerin arkası görünüyor): kamera Edmund'un yüzüne yaklaşır, ekrana bakıyor
            float sc = Here != null ? Here.characterScale : 1f;
            Vector3 face = edmund.transform.position + Vector3.up * (edmund.Sitting ? 2.9f : 3.2f) * sc;
            cam.ZoomTo(face, 3.4f);
            yield return Wait(0.5f);
            cam.ZoomTo(face, 1.4f);
            yield return Wait(0.9f);

            yield return ui.Fade(1f, 0.25f, Color.white);
            var screen = ui.CreateScreen(style);
            cam.ReleaseZoom();
            cam.Snap();
            yield return ui.Fade(0f, 0.3f);
            ui.SetFadeColor(Color.black);
            onReady(screen);
        }

        IEnumerator ExitMonitor(StoryScreen screen)
        {
            yield return ui.Fade(1f, 0.3f);
            ui.DestroyScreen(screen);
            edmund.SetVisible(true);
            cam.ReleaseZoom();
            cam.Snap();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return ui.Fade(0f, 0.4f);
        }

        IEnumerator OpenDrawer(int no)
        {
            yield return CloseDrawer();
            var anchor = Here.Prop("Drawer" + no);
            if (anchor == null) yield break;
            var go = new GameObject("OpenDrawer");
            go.transform.SetParent(Here.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = drawerOpen;
            sr.sortingOrder = 9;
            if (drawerOpen != null) go.transform.localScale = Vector3.one * (2.1f / (drawerOpen.rect.width / drawerOpen.pixelsPerUnit));
            openDrawer = go.transform;
            StorySfx.Play("thud", 0.4f);
            Vector3 from = anchor.position, to = anchor.position + new Vector3(0.15f, -0.35f, 0f);
            Vector3 s0 = go.transform.localScale * 0.85f, s1 = go.transform.localScale * 1.05f;
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                float e = t / 0.3f;
                openDrawer.position = Vector3.Lerp(from, to, e);
                openDrawer.localScale = Vector3.Lerp(s0, s1, e);
                yield return null;
            }
        }

        IEnumerator CloseDrawer()
        {
            if (openDrawer == null) yield break;
            var d = openDrawer;
            openDrawer = null;
            Vector3 from = d.position, s0 = d.localScale;
            for (float t = 0; t < 0.2f; t += Time.deltaTime)
            {
                if (d == null) yield break;
                float e = t / 0.2f;
                d.position = Vector3.Lerp(from, from + new Vector3(-0.15f, 0.35f, 0f), e);
                d.localScale = Vector3.Lerp(s0, s0 * 0.8f, e);
                yield return null;
            }
            if (d != null) Destroy(d.gameObject);
        }

        IEnumerator Lift(Transform box)
        {
            Vector3 from = box.position, to = from + new Vector3(1.4f, 1.6f, 0f);
            Quaternion r0 = box.rotation, r1 = Quaternion.Euler(0, 0, -35f);
            StorySfx.Play("thud", 0.4f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = t / 0.5f;
                box.position = Vector3.Lerp(from, to, k);
                box.rotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
        }

        IEnumerator OpenSafe(Transform safe)
        {
            StorySfx.Play("thud");
            cam.Shake(0.3f, 0.08f);
            yield return Wait(0.3f);
            StorySfx.Play("win");
            if (safe == null) yield break;
            var glow = new GameObject("SafeGlow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(Here.transform, false);
            glow.transform.position = safe.position;
            glow.transform.localScale = new Vector3(2.4f, 4f, 1f);
            glow.sprite = EdmundPuppet.WhiteSprite;
            glow.sortingOrder = 7;
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                glow.color = new Color(1f, 0.9f, 0.6f, Mathf.Sin(t / 0.6f * Mathf.PI) * 0.7f);
                yield return null;
            }
            Destroy(glow.gameObject);
        }

        /// <summary>Makas çıkar, ipe uçar ve keser. İlgili uzuv sarkar.</summary>
        IEnumerator FindScissors(Vector3 at, StringGroup group, int no)
        {
            var go = new GameObject("Makas");
            go.transform.SetParent(Here.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = scissors;
            sr.sortingOrder = 20;
            float size = scissors != null ? 1.3f / (scissors.rect.height / scissors.pixelsPerUnit) : 1f;
            var sc = go.transform;
            sc.position = at;
            sc.localScale = Vector3.zero;
            StorySfx.Play("win");
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                sc.localScale = Vector3.one * Mathf.SmoothStep(0f, 1.2f, k) * size;
                sc.position = at + Vector3.up * k * 1.2f;
                sc.rotation = Quaternion.Euler(0, 0, k * 360f);
                yield return null;
            }
            edmund.SetFace(Faces.faceAmazed);

            string part = group == StringGroup.Arms ? "kollardaki" : group == StringGroup.Head ? "kafadaki" : "bacaklardaki";
            yield return ui.Banner(no + ". MAKAS", "Bu makas " + part + " ipi kesecek.", new Color(1f, 0.85f, 0.4f), 0.8f, false);

            Vector3 start = sc.position;
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                sc.position = Vector3.Lerp(start, edmund.StringMid(group), k);
                sc.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, 30f, k));
                yield return null;
            }
            for (int snip = 0; snip < 2; snip++)
                for (float t = 0; t < 0.12f; t += Time.deltaTime)
                {
                    sc.localScale = Vector3.one * size * Mathf.Lerp(1.2f, 0.95f, t / 0.12f);
                    yield return null;
                }
            StorySfx.Play("snip");
            edmund.Cut(group);
            State.SetCut(group);
            cam.Shake(0.3f, 0.12f);
            yield return Wait(0.3f);
            Destroy(go);

            string done = group == StringGroup.Arms ? "KOLLARDAKİ İP KESİLDİ" : group == StringGroup.Head ? "KAFADAKİ İP KESİLDİ" : "BACAKLARDAKİ İP KESİLDİ";
            yield return ui.Banner(done, "", Color.white, 1.0f, false);
            edmund.SetFace(null);
        }
    }
}

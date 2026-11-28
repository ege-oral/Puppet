using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Kukla
{
    /// <summary>
    /// Oyunun senaryosu. Baştan sona tek bir coroutine akışı; metinleri ve sırayı buradan düzenle.
    /// </summary>
    public class Story
    {
        readonly Game g;
        readonly GameUi ui;
        int pick;

        public Story(Game game)
        {
            g = game;
            ui = game.Ui;
        }

        Puppet P => g.Player;
        GameState S => g.State;
        Set Here => g.Set;

        static Option O(string label, string locked = null) => new Option(label, locked);

        IEnumerator Choose(string title, params Option[] opts)
        {
            yield return ui.Choose(title, opts, i => pick = i);
        }

        IEnumerator Say(string who, string text) => ui.Say(who, text);

        IEnumerator Go(Location loc, string point)
        {
            yield return ui.Fade(1f, 0.4f);
            g.Goto(loc, point);
            yield return null;
            yield return ui.Fade(0f, 0.5f);
        }

        IEnumerator Walk(string point, float speed = 2.4f) => P.WalkTo(Here.P(point), speed);

        static KuklaArt Art => KuklaArt.I;

        IEnumerator Wait(float s)
        {
            yield return new WaitForSeconds(s);
        }

        // ---------------------------------------------------------------- Akış

        public IEnumerator Run(Chapter c)
        {
            if (c <= Chapter.Day1) yield return Day1Morning();
            if (c <= Chapter.Day1Street) yield return Day1Evening();
            if (c <= Chapter.Day2) yield return Day2();
            yield return Final();
        }

        // ---------------------------------------------------------------- GÜN 1

        IEnumerator Day1Morning()
        {
            g.Goto(Location.Home, "wake");
            P.LieInstant(Here.P("bed"));
            ui.SetFade(0f);
            yield return ui.Banner("GÜN 1", "Pazartesi", Color.white, 1.4f, true);

            Sfx.Play("alarm");
            yield return Say("", "Alarm çalıyor. Yine aynı sabah.");
            yield return P.WakeUp(Here.P("wake"));
            yield return Say("Sen", "Kalkmak istemiyorum... ama ipler çoktan gerildi.");

            yield return Choose("Ne yapacaksın?",
                O("İşe git"),
                O("Kahve yap", "El kahveye izin vermiyor."),
                O("Yatağa geri dön", "El seni yatağa bırakmıyor."));

            yield return Walk("door", 2.8f);
            yield return Go(Location.Office, "entrance");
            yield return Walk("entranceIn");
            yield return Say("", "Ofis. Herkes yerinde. Herkes aynı.");

            yield return Choose("Ne yapacaksın?",
                O("Masana otur"),
                O("Ofisi gez", "Gezmek mi? El seni masana yönlendiriyor."),
                O("Dışarı çık", "Mesai daha yeni başladı."));

            yield return Walk("desk");
            yield return P.SitDown();

            UiScreen screen = null;
            yield return EnterMonitor(ScreenStyle.Terminal, sc => screen = sc);
            yield return ui.ForcedYes(screen.Area, "İpleri ellerine geri almak ister misin?", "Artık zorundasın.");

            // Minigame 1: Efe'nin balon oyunu. Sahnesi yoksa yedek olarak TypingGame.
            bool balloon = false;
            yield return BalloonBridge.Run(g, r => balloon = r);
            if (balloon) yield return ui.Fade(0f, 0.4f);
            else yield return TypingGame.Run(screen);

            UiKit.Clear(screen.Area);
            UiKit.Txt(screen.Area, "> YEDEK MALZEME ODASI\n> ÇEKMECE " + S.DrawerNo, 64, new Color(0.45f, 1f, 0.55f),
                new Vector2(1400, 300), Vector2.zero, TextAnchor.MiddleCenter, UiKit.Mono);
            yield return Say("Ekran", "Ofisteki yedek malzeme odasına git. " + S.DrawerNo + ". çekmeceyi aç.");
            yield return ExitMonitor(screen);
            yield return P.StandUp();

            yield return Choose("Ne yapacaksın?",
                O("Yedek malzeme odasına git"),
                O("Ofisi gez", "Önce ipucunu takip et."),
                O("Dışarı çık", "Mesai bitmedi."));

            yield return Walk("storage", 2.8f);
            yield return Go(Location.StorageRoom, "door");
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
                if (pick + 1 == S.DrawerNo) break;
                yield return Say("", junk[pick]);
                yield return CloseDrawer();
            }
            yield return FindScissors(openDrawer.position + new Vector3(0, 0.9f, -0.1f), StringGroup.Arms, 1);
            yield return CloseDrawer();
            yield return Say("Sen", "Kollarım... kollarım artık bana ait.");
            yield return Say("", "Saat 18:00. Mesai bitti.");

            yield return Go(Location.Office, "storage");
            yield return Choose("Ne yapacaksın?",
                O("Masana otur", "Bugünlük yeter."),
                O("Ofisi gez", "Herkes çıkıyor."),
                O("Dışarı çık"));
            yield return Walk("entrance", 2.8f);
        }

        IEnumerator Day1Evening()
        {
            yield return Go(Location.Street, "start");
            yield return Say("", "Eve dönüş yolu. Her akşamki gibi.");
            yield return Walk("streetMid");
            Sfx.Note(0);
            yield return Wait(0.3f);
            Sfx.Note(2);
            yield return Say("", "Köşede bir sokak çalgıcısı çalıyor. Tepesinde... hiç ip yok.");
            yield return Walk("busker");
            yield return Say("Çalgıcı", "Hey, sen! İplerin biraz gevşemiş gibi.");

            var screen = ui.CreateScreen(ScreenStyle.Street);
            ui.SetFade(1f);
            yield return ui.Fade(0f, 0.4f);
            yield return ui.ForcedYes(screen.Area, "Sana bir nota vermemi ister misin?", "Dinlemek zorundasın.");
            yield return RhythmGame.Run(g, screen);
            yield return ui.Fade(1f, 0.35f);
            ui.DestroyScreen(screen);
            yield return ui.Fade(0f, 0.4f);

            yield return Say("Çalgıcı", "Fena çalmadın. Şu ara sokağa gir, kartonun altına bak.");
            yield return Walk("alley", 2.8f);
            yield return Go(Location.Alley, "entry");

            while (true)
            {
                yield return Choose("Ne yapacaksın?", O("Kartonu kaldır"), O("Çöp kutusuna bak"), O("Geri dön", "Çalgıcı kartonu söyledi."));
                if (pick == 0) break;
                yield return Walk("bin");
                yield return Say("", "Sadece çöp. Ve bir sürü kopmuş ip.");
            }
            yield return Walk("cardboard");
            var box = Here.Props["cardboard"];
            yield return Lift(box);
            yield return FindScissors(Here.P("cardboard") + new Vector3(1.5f, 0.6f, -0.2f), StringGroup.Head, 2);
            yield return Say("Sen", "Başım hafifledi. Artık istediğim yere bakabiliyorum.");
            yield return Say("", "Eve nasıl vardığını hatırlamıyorsun bile.");
            yield return ui.Fade(1f, 1f);
        }

        // ---------------------------------------------------------------- GÜN 2

        IEnumerator Day2()
        {
            S.Day = 2;
            ui.SetFade(1f);
            g.Goto(Location.Home, "wake");
            P.LieInstant(Here.P("bed"));
            ui.SetFade(0f);
            yield return ui.Banner("GÜN 2", "Salı", Color.white, 1.4f, true);

            Sfx.Play("alarm");
            yield return Say("", "Yine sabah. Ama bu sefer ipler biraz daha gevşek.");
            yield return P.WakeUp(Here.P("wake"));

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
                    Sfx.Play("crunch", 0.5f);
                    yield return Wait(0.6f);
                    P.SetFace(Art.faceWorried);
                    yield return Say("Sen", "Kahvenin tadı bile dünküyle aynı.");
                    P.SetFace(null);
                    P.Jerk();
                    yield return Say("", "İpler seni yine kapıya doğru çekiyor.");
                    coffee = true;
                }
                else
                {
                    yield return Walk("wake");
                    yield return P.LieDown(Here.P("bed"));
                    yield return Say("Sen", "Biraz daha... sadece beş dakika.");
                    yield return P.WakeUp(Here.P("wake"));
                    yield return Say("", "El buna izin vermiyor.");
                    bed = true;
                }
            }
            if (coffee && bed)
            {
                yield return Say("", "Başka seçenek kalmadı.");
                P.Jerk();
            }
            yield return Walk("door", 3.2f);

            yield return Go(Location.Office, "entrance");
            yield return Walk("entranceIn");
            yield return Say("", "Ofis. Ama bugün bir şeyler farklı görünüyor.");
            yield return Choose("Ne yapacaksın?",
                O("Masana otur", "Önce etrafına bir bak."),
                O("Ofisi gez"));

            yield return Walk("deskL");
            P.SetFace(Art.faceSurprised);
            yield return Say("Sen", "Herkesin tepesinde... bir el var.");
            P.SetFace(Art.faceWorried);
            yield return Say("Sen", "Hepimiz aynı iplere bağlıyız.");
            yield return Walk("stairs");
            yield return Wait(0.4f);
            P.SetFace(Art.faceAmazed);
            yield return Say("Sen", "Ama yöneticinin tepesinde el yok! O... kendi kendini yönetiyor.");
            P.SetFace(null);

            yield return Choose("Ne yapacaksın?", O("Masana otur"), O("Ofisi gez", "Gördüğünü gördün."));
            yield return Walk("desk");
            yield return P.SitDown();
            yield return Say("", "Masanda oturup yöneticiyi izliyorsun.");
            yield return Wait(0.8f);
            var mgr = Here.Manager;
            yield return mgr.WalkTo(Here.P("mgrDoor").x, 1.6f);
            mgr.gameObject.SetActive(false);
            Sfx.Play("thud", 0.4f);
            yield return Say("", "Yönetici odasından çıktı. Kapı aralık kaldı.");

            yield return Choose("Ne yapacaksın?", O("Odasını gez"), O("Masanda kal", "Bu fırsat bir daha gelmez."));
            yield return P.StandUp();
            yield return Walk("stairs", 2.8f);
            yield return Go(Location.ManagerRoom, "door");
            yield return Walk("inside");
            yield return Say("", "Yöneticinin odası. Masada açık bir defter duruyor.");

            while (!S.LegsCut)
            {
                yield return Choose("Ne yapacaksın?",
                    O(S.NotebookRead ? "Defteri tekrar oku" : "Defteri incele"),
                    O(S.FileOpened ? "Bilgisayar (dosya açık)" : "Bilgisayara otur", S.FileOpened ? "Dosyayı zaten açtın." : null),
                    O("Kasaya bak"));

                if (pick == 0)
                {
                    yield return Walk("desk");
                    yield return ui.ShowNote("Yapılacaklar",
                        "- Pazartesi toplantısı\n- Çalışanların iplerini kontrol et\n- Kasayı kilitle!\n\nBilgisayar şifresi: " + S.Password);
                    S.NotebookRead = true;
                }
                else if (pick == 1)
                {
                    yield return Walk("desk");
                    if (!S.NotebookRead)
                    {
                        yield return Say("Sen", "Şifre istiyor. Bir yere not etmiş olmalı.");
                        continue;
                    }
                    yield return P.SitDown();
                    UiScreen screen = null;
                    yield return EnterMonitor(ScreenStyle.Desktop, sc => screen = sc);
                    bool ok = false;
                    yield return ui.CodeEntry(screen.Area, "YÖNETİCİ GİRİŞİ\nŞifre:", S.Password, false, r => ok = r);
                    if (ok)
                    {
                        UiKit.Clear(screen.Area);
                        yield return CursorGame.Run(g, screen, S.SafeCode);
                        S.FileOpened = true;
                    }
                    yield return ExitMonitor(screen);
                    yield return P.StandUp();
                }
                else
                {
                    yield return Walk("safe");
                    if (!S.FileOpened)
                    {
                        yield return Say("Sen", "Dört haneli bir şifre istiyor. Bilmiyorum.");
                        continue;
                    }
                    bool ok = false;
                    yield return ui.CodeEntry(null, "KASA", S.SafeCode, true, r => ok = r);
                    if (!ok) continue;
                    yield return OpenSafe(Here.Props["safe"]);
                    yield return FindScissors(Here.Props["safe"].position + new Vector3(0, -0.3f, -0.1f), StringGroup.Legs, 3);
                    yield return Say("Sen", "Bacaklarım... Artık kendi adımlarımı atabilirim.");
                }
            }
        }

        // ---------------------------------------------------------------- FİNAL

        IEnumerator Final()
        {
            if (g.Set == null || g.Set.Loc != Location.ManagerRoom)
            {
                // F8 ile doğrudan buraya atlandıysa
                ui.SetFade(1f);
                g.Goto(Location.ManagerRoom, "safe");
                yield return ui.Fade(0f, 0.5f);
            }

            P.HandShake = 0.06f;
            P.SetFace(Art.faceSurprised);
            g.Cam.Shake(2.5f, 0.2f);
            Sfx.Play("alarm");
            yield return Say("", "Yukarıdaki el bir anda boşluğu hissediyor. Sarsılıyor.");
            P.HandShake = 0.15f;
            g.Cam.Shake(1.5f, 0.35f);
            Sfx.Play("alarm");
            yield return ui.Banner("BU OFİSTEN KAÇ!", "", new Color(1f, 0.25f, 0.2f), 1.0f, false);

            yield return EscapeRun.Run(g);

            yield return Go(Location.Outside, "door");
            P.SetHandVisible(false);
            P.HandShake = 0f;
            yield return Walk("center", 1.6f);
            yield return Wait(0.5f);
            for (float t = 0; t < 1f; t += Time.deltaTime) { P.HeadLook = Mathf.Lerp(0f, 30f, t); yield return null; }
            yield return Wait(0.6f);
            P.SetFace(Art.faceHappy);
            yield return Say("Sen", "Sonunda...");
            P.SetFace(Art.faceDizzy);
            yield return P.Faint();
            yield return Wait(1f);
            yield return ui.Fade(1f, 1.5f);
            yield return Wait(1f);

            // Karanlıkta bir ip sesi ve yeni bir elin gölgesi
            Sfx.Play("twang");
            var shadow = UiKit.Rect(ui.FadeLayer, "NewHand", new Vector2(10, 10), new Vector2(0, 300));
            var dark = new Color(0.25f, 0.25f, 0.27f, 1f);
            UiKit.Img(shadow, "Palm", dark, new Vector2(260, 130), Vector2.zero);
            for (int i = 0; i < 4; i++) UiKit.Img(shadow, "Finger", dark, new Vector2(46, 150), new Vector2(-90 + i * 60, -120));
            UiKit.Img(shadow, "Sleeve", dark, new Vector2(220, 500), new Vector2(0, 300));
            UiKit.Img(shadow, "String", new Color(0.6f, 0.6f, 0.6f, 1f), new Vector2(3, 500), new Vector2(0, -420));
            var group = shadow.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                group.alpha = Mathf.Sin(t / 1.6f * Mathf.PI) * 0.5f;
                yield return null;
            }
            Object.Destroy(shadow.gameObject);
            yield return Wait(0.8f);

            ui.SetFade(0f);
            if (Art.uiDevamiGelecek != null) yield return ui.ShowCard(Art.uiDevamiGelecek, 2.5f);
            else yield return ui.Banner("DEVAMI GELECEK", "", Color.white, 2.5f, true, stay: true);
            UiKit.Txt(ui.BannerLayer, "R: baştan oyna", 28, new Color(1, 1, 1, 0.5f), new Vector2(600, 40), new Vector2(0, -420));
            S.Ended = true;
        }

        // ---------------------------------------------------------------- Ortak sahne parçaları

        /// <summary>Kamera monitöre yaklaşır, sonra tam ekran 2D minigame'e geçilir.</summary>
        IEnumerator EnterMonitor(ScreenStyle style, System.Action<UiScreen> onReady)
        {
            var scr = Here.Props["screen"];
            Vector3 head = P.transform.position + Vector3.up * 2.6f;
            yield return g.Cam.MoveTo(head + new Vector3(0, 0, -8f), head, 0.6f);
            yield return ui.Fade(1f, 0.3f);

            // Birinci şahıs: kuklanın gözünden monitöre yaklaş
            P.SetVisible(false);
            g.Cam.SetOverride(scr.position + new Vector3(0, 0, -7f), scr.position);
            g.Cam.Snap();
            g.Cam.SetOverride(scr.position + new Vector3(0, 0, -1.6f), scr.position, 2.5f);
            yield return ui.Fade(0f, 0.3f);
            yield return Wait(1.0f);

            // Beyaz flaş ve 2D'ye geçiş
            yield return ui.Fade(1f, 0.25f, Color.white);
            var screen = ui.CreateScreen(style);
            yield return ui.Fade(0f, 0.3f);
            ui.SetFadeColor(Color.black);
            onReady(screen);
        }

        IEnumerator ExitMonitor(UiScreen screen)
        {
            yield return ui.Fade(1f, 0.3f);
            ui.DestroyScreen(screen);
            P.SetVisible(true);
            g.Cam.Release();
            g.Cam.Snap();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return ui.Fade(0f, 0.4f);
        }

        Transform openDrawer;

        /// <summary>Dolaptaki çekmece görseli öne doğru açılır.</summary>
        IEnumerator OpenDrawer(int no)
        {
            yield return CloseDrawer();
            var anchor = Here.Props["drawer" + no];
            openDrawer = Prims.SpriteAt(Here.Root, "AcikCekmece", Art.drawerOpen, anchor.position, 1.5f, 9, new Vector2(0.55f, 0.35f), out var sr);
            if (Art.drawerOpen == null) Prims.SpriteBox(openDrawer, "Cekmece", Vector3.zero, new Vector2(2f, 0.9f), new Color(0.45f, 0.45f, 0.42f), 9);
            Sfx.Play("thud", 0.4f);
            Vector3 from = anchor.position, to = anchor.position + new Vector3(0.15f, -0.35f, -0.2f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                float e = t / 0.3f;
                openDrawer.position = Vector3.Lerp(from, to, e);
                openDrawer.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.05f, e);
                yield return null;
            }
        }

        IEnumerator CloseDrawer()
        {
            if (openDrawer == null) yield break;
            var d = openDrawer;
            openDrawer = null;
            Vector3 from = d.position;
            for (float t = 0; t < 0.2f; t += Time.deltaTime)
            {
                if (d == null) yield break;
                float e = t / 0.2f;
                d.position = Vector3.Lerp(from, from + new Vector3(-0.15f, 0.35f, 0.2f), e);
                d.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.8f, e);
                yield return null;
            }
            if (d != null) Object.Destroy(d.gameObject);
        }

        IEnumerator Lift(Transform box)
        {
            Vector3 from = box.position;
            Vector3 to = from + new Vector3(1.4f, 1.6f, -0.2f);
            Quaternion r0 = box.rotation, r1 = Quaternion.Euler(0, 0, -35f);
            Sfx.Play("thud", 0.4f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = t / 0.5f;
                box.position = Vector3.Lerp(from, to, k);
                box.rotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
        }

        /// <summary>Kasa açılır: kilit sesi, sarsıntı ve kapağın arkasından bir parıltı.</summary>
        IEnumerator OpenSafe(Transform safe)
        {
            Sfx.Play("thud");
            g.Cam.Shake(0.3f, 0.08f);
            yield return Wait(0.3f);
            Sfx.Play("win");
            var glow = Prims.SpriteBox(Here.Root, "SafeGlow", safe.position + new Vector3(0, 0, -0.3f), new Vector2(2.2f, 3.8f),
                new Color(1f, 0.9f, 0.6f, 0f), 7);
            var sr = glow.GetComponent<SpriteRenderer>();
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                sr.color = new Color(1f, 0.9f, 0.6f, Mathf.Sin(t / 0.6f * Mathf.PI) * 0.7f);
                yield return null;
            }
            Object.Destroy(glow.gameObject);
        }

        /// <summary>Makas çıkar, ipe uçar ve keser. İlgili uzuv sarkar.</summary>
        IEnumerator FindScissors(Vector3 at, StringGroup group, int no)
        {
            Transform sc;
            bool sprite = Art.scissors != null;
            if (sprite) sc = Prims.SpriteAt(Here.Root, "Makas", Art.scissors, at, 1.1f, 20, new Vector2(0.5f, 0.5f), out _);
            else sc = Prims.Scissors(Here.Root, at);
            float size = sprite ? 1f : 1.8f;
            sc.localScale = Vector3.zero;
            Sfx.Play("win");
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                sc.localScale = Vector3.one * Mathf.SmoothStep(0f, 1.2f, k) * size;
                sc.position = at + Vector3.up * k * 1.2f;
                sc.rotation = Quaternion.Euler(0, 0, k * 360f);
                yield return null;
            }
            P.SetFace(Art.faceAmazed);

            string part = group == StringGroup.Arms ? "kollardaki" : group == StringGroup.Head ? "kafadaki" : "bacaklardaki";
            yield return ui.Banner(no + ". MAKAS", "Bu makas " + part + " ipi kesecek.", new Color(1f, 0.85f, 0.4f), 0.8f, false);

            Vector3 start = sc.position;
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                sc.position = Vector3.Lerp(start, P.StringMid(group) + new Vector3(0, 0, -0.3f), k);
                sc.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, sprite ? 30f : 90f, k));
                yield return null;
            }

            var a = sc.Find("BladeA");
            var b = sc.Find("BladeB");
            for (int snip = 0; snip < 2; snip++)
            {
                for (float t = 0; t < 0.12f; t += Time.deltaTime)
                {
                    float open = Mathf.Lerp(30f, 0f, t / 0.12f);
                    if (a != null && b != null)
                    {
                        a.localRotation = Quaternion.Euler(0, 0, open);
                        b.localRotation = Quaternion.Euler(0, 0, -open);
                    }
                    else sc.localScale = Vector3.one * size * Mathf.Lerp(1.2f, 0.95f, t / 0.12f);
                    yield return null;
                }
            }
            Sfx.Play("snip");
            P.Cut(group);
            S.SetCut(group);
            g.Cam.Shake(0.3f, 0.1f);
            yield return Wait(0.3f);
            Object.Destroy(sc.gameObject);

            string done = group == StringGroup.Arms ? "KOLLARDAKİ İP KESİLDİ" : group == StringGroup.Head ? "KAFADAKİ İP KESİLDİ" : "BACAKLARDAKİ İP KESİLDİ";
            yield return ui.Banner(done, "", Color.white, 1.0f, false);
            P.SetFace(null);
        }
    }
}

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame.Story
{
    public class Option
    {
        public readonly string Label;
        public readonly string Locked;   // null = seçilebilir; değilse elin reddetme mesajı
        public bool IsLocked => Locked != null;
        public Option(string label, string locked = null) { Label = label; Locked = locked; }
    }

    public enum ScreenStyle { Terminal, Street, Desktop }

    /// <summary>Minigame'lerin çizildiği tam ekran 2D "monitör". Area 1600x900 sabit koordinatlı.</summary>
    public class StoryScreen
    {
        public RectTransform Root, Inner, Area;
        public Image Background;
    }

    /// <summary>
    /// Hikâye arayüzü: diyalog, seçim menüsü (kilitli seçenekte el karışır), zorla Evet, banner,
    /// karartma, şifre girişi, defter, kart ve minigame ekranları. Katmanlar Awake'te kurulur.
    /// </summary>
    public class StoryUI : MonoBehaviour
    {
        [Header("Sahne")]
        public Canvas canvas;
        public TMP_FontAsset font;

        [Header("Görseller")]
        public Sprite windowSprite;
        public Sprite buttonSprite, buttonPressedSprite, buttonLockedSprite;
        public Sprite endCard, notebook, rhythmBackground, desktopBackground;
        [Tooltip("Gün kapakları (1672x941, siyah zemin). Yoksa yazılı banner gösterilir.")]
        public Sprite day1Card, day2Card;

        public RectTransform ScreenLayer { get; private set; }
        public RectTransform ChoiceLayer { get; private set; }
        public RectTransform DialogLayer { get; private set; }
        public RectTransform BannerLayer { get; private set; }
        public RectTransform FadeLayer { get; private set; }
        public float ScaleFactor => canvas != null ? canvas.scaleFactor : 1f;

        /// <summary>Kilitli seçeneğe basılınca (Edmund'u sarsmak için).</summary>
        public System.Action Rejected;

        Image fade;
        RectTransform dialogBox;
        TextMeshProUGUI dialogSpeaker, dialogText, dialogHint, toast;
        float toastT;

        public static readonly Color Ink = new Color(0.26f, 0.15f, 0.09f);
        public static readonly Color Cream = new Color(0.97f, 0.9f, 0.78f);
        static readonly Color Danger = new Color(0.85f, 0.2f, 0.15f);
        const float TitleBar = 67f;   // pencere görselinin başlık çubuğu (135 px, ppu çarpanı 2)

        void Awake()
        {
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            ScreenLayer = Layer("Screens");
            ChoiceLayer = Layer("Choices");
            DialogLayer = Layer("Dialog");
            BannerLayer = Layer("Banner");
            FadeLayer = Layer("Fade");

            fade = Img(FadeLayer, "Fade", Color.black, Vector2.zero, Vector2.zero);
            Stretch(fade.rectTransform);

            // Diyalog: ekranın altında, sahneyi kapatmayacak kadar alçak (1180x220)
            const float dw = 1180f, dh = 220f;
            var box = Window(DialogLayer, "DialogBox", new Vector2(dw, dh), new Vector2(0, 24));
            dialogBox = box.rectTransform;
            dialogBox.anchorMin = dialogBox.anchorMax = new Vector2(0.5f, 0f);
            dialogBox.pivot = new Vector2(0.5f, 0f);
            // Konuşan: başlık çubuğunda, üç noktanın sağında
            dialogSpeaker = Txt(dialogBox, "", 28, Cream, new Vector2(700, TitleBar), new Vector2(-dw * 0.5f + 210f + 350f, dh * 0.5f - TitleBar * 0.5f - 2f), TextAlignmentOptions.Left);
            dialogSpeaker.fontStyle = FontStyles.Bold;
            dialogText = Txt(dialogBox, "", 38, Ink, new Vector2(dw - 110f, dh - TitleBar - 30f), new Vector2(0, -TitleBar * 0.5f - 4f), TextAlignmentOptions.TopLeft);
            dialogText.textWrappingMode = TextWrappingModes.Normal;
            dialogText.lineSpacing = -8f;
            dialogHint = Txt(dialogBox, "▼", 28, new Color(0.45f, 0.22f, 0.12f, 0.8f), new Vector2(60, 40), new Vector2(dw * 0.5f - 60f, -dh * 0.5f + 34f));
            dialogBox.gameObject.SetActive(false);

            toast = Txt(BannerLayer, "", 42, new Color(1f, 0.78f, 0.6f), new Vector2(1400, 70), new Vector2(0, 400));
            toast.fontStyle = FontStyles.Bold;
            toast.outlineWidth = 0.3f;
            toast.outlineColor = new Color(0.25f, 0.03f, 0.02f);
            if (Debug.isDebugBuild)
                Txt(BannerLayer, "Test: Tab minigame geç · F5 Gün 1 · F6 Sokak · F7 Gün 2 · F8 Final", 18, new Color(1, 1, 1, 0.35f),
                    new Vector2(900, 30), new Vector2(-490, 520), TextAlignmentOptions.Left).name = "DevHint";
        }

        void Update()
        {
            if (toastT > 0f)
            {
                toastT -= Time.deltaTime;
                var c = toast.color;
                c.a = Mathf.Clamp01(toastT * 2f);
                toast.color = c;
            }
        }

        /// <summary>Bölüm atlarken her şeyi temizle.</summary>
        public void ResetAll()
        {
            StopAllCoroutines();
            Clear(ScreenLayer);
            Clear(ChoiceLayer);
            dialogBox.gameObject.SetActive(false);
            for (int i = BannerLayer.childCount - 1; i >= 0; i--)
            {
                var ch = BannerLayer.GetChild(i);
                if (ch != toast.transform && ch.name != "DevHint") Destroy(ch.gameObject);
            }
            for (int i = FadeLayer.childCount - 1; i >= 0; i--)
                if (FadeLayer.GetChild(i) != fade.transform) Destroy(FadeLayer.GetChild(i).gameObject);
            toastT = 0f;
            SetFadeColor(Color.black);
            SetFade(1f);
        }

        // ================================================================ Yapı taşları

        RectTransform Layer(string n) => Stretch(Rect(transform, n, Vector2.zero, Vector2.zero));

        public static RectTransform Rect(Transform parent, string n, Vector2 size, Vector2 pos)
        {
            var rt = (RectTransform)new GameObject(n, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Img(Transform parent, string n, Color c, Vector2 size, Vector2 pos, bool raycast = false)
        {
            var img = Rect(parent, n, size, pos).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            return img;
        }

        public TextMeshProUGUI Txt(Transform parent, string s, float size, Color c, Vector2 box, Vector2 pos,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = Rect(parent, "Text", box, pos).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>9-slice görsel giydir.</summary>
        public static void Skin(Image img, Sprite s, float ppuMultiplier = 2f)
        {
            if (img == null || s == null) return;
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.color = Color.white;
        }

        /// <summary>Kâğıt pencere: kırmızı başlık çubuğu.</summary>
        public Image Window(Transform parent, string n, Vector2 size, Vector2 pos)
        {
            var win = Img(parent, n, new Color(0.95f, 0.87f, 0.72f), size, pos, true);
            Skin(win, windowSprite);
            return win;
        }

        public Image Button(Transform parent, string label, Vector2 size, Vector2 pos, float fontSize, Color textColor, out TextMeshProUGUI text)
        {
            var img = Img(parent, "Btn_" + label, new Color(0.95f, 0.75f, 0.4f), size, pos, true);
            Skin(img, buttonSprite, 2.5f);
            text = Txt(img.transform, label, fontSize, textColor, size - new Vector2(30, 0), Vector2.zero);
            return img;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        // ================================================================ Karartma, toast, banner, kart

        public void SetFade(float a)
        {
            var c = fade.color;
            c.a = a;
            fade.color = c;
            fade.raycastTarget = a > 0.5f;
        }

        public void SetFadeColor(Color c)
        {
            c.a = fade.color.a;
            fade.color = c;
        }

        public IEnumerator Fade(float to, float dur, Color? color = null)
        {
            if (color.HasValue) SetFadeColor(color.Value);
            float from = fade.color.a;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / dur));
                yield return null;
            }
            SetFade(to);
        }

        public void Toast(string msg, float dur = 1.8f)
        {
            toast.text = msg;
            toastT = dur;
        }

        /// <summary>Büyük orta yazı. blackBg: siyah zemin hemen gelir, sonunda yazıyla birlikte kaybolur.</summary>
        public IEnumerator Banner(string title, string sub, Color color, float hold, bool blackBg)
        {
            var root = Stretch(Rect(BannerLayer, "Banner", Vector2.zero, Vector2.zero));
            Image bg = null;
            if (blackBg) Stretch((bg = Img(root, "Bg", Color.black, Vector2.zero, Vector2.zero)).rectTransform);
            var content = Stretch(Rect(root, "Content", Vector2.zero, Vector2.zero));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
            var t = Txt(content, title, 110, color, new Vector2(1800, 160), new Vector2(0, 30));
            t.fontStyle = FontStyles.Bold;
            t.outlineWidth = 0.15f;
            t.outlineColor = new Color(0, 0, 0, 0.8f);
            if (!string.IsNullOrEmpty(sub)) Txt(content, sub, 40, new Color(1, 1, 1, 0.8f), new Vector2(1600, 60), new Vector2(0, -70));

            for (float a = 0; a < 0.4f; a += Time.deltaTime) { group.alpha = a / 0.4f; yield return null; }
            group.alpha = 1f;
            yield return new WaitForSeconds(hold);
            for (float a = 0; a < 0.5f; a += Time.deltaTime)
            {
                float k = 1f - a / 0.5f;
                group.alpha = k;
                if (bg != null) bg.color = new Color(0, 0, 0, k);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Gün kapağı: siyah ekranda kart belirir, bekler, kaybolur. Kart görseli yoksa yazılı banner.</summary>
        public IEnumerator DayCard(int day, string sub, float hold)
        {
            var card = day == 1 ? day1Card : day2Card;
            if (card == null)
            {
                yield return Banner("GÜN " + day, sub, Color.white, hold, true);
                yield break;
            }
            var root = Stretch(Rect(BannerLayer, "DayCard", Vector2.zero, Vector2.zero));
            var bg = Img(root, "Black", Color.black, Vector2.zero, Vector2.zero);
            Stretch(bg.rectTransform);
            var img = Img(root, "Art", new Color(1, 1, 1, 0), Vector2.zero, Vector2.zero);
            Stretch(img.rectTransform);
            img.sprite = card;
            img.preserveAspect = true;
            for (float t = 0; t < 0.5f; t += Time.deltaTime) { img.color = new Color(1, 1, 1, t / 0.5f); yield return null; }
            img.color = Color.white;
            yield return new WaitForSeconds(hold);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.6f;
                img.color = new Color(1, 1, 1, k);
                bg.color = new Color(0, 0, 0, k);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Tam ekran görsel kart ("Devamı Gelecek"). Ekranda kalır.</summary>
        public IEnumerator ShowCard(float fadeIn)
        {
            var root = Stretch(Rect(BannerLayer, "Card", Vector2.zero, Vector2.zero));
            Stretch(Img(root, "Black", Color.black, Vector2.zero, Vector2.zero).rectTransform);
            if (endCard != null)
            {
                var img = Img(root, "Art", new Color(1, 1, 1, 0), Vector2.zero, Vector2.zero);
                Stretch(img.rectTransform);
                img.sprite = endCard;
                img.preserveAspect = true;
                for (float t = 0; t < fadeIn; t += Time.deltaTime) { img.color = new Color(1, 1, 1, t / fadeIn); yield return null; }
                img.color = Color.white;
            }
            else Txt(root, "DEVAMI GELECEK", 110, Cream, new Vector2(1800, 160), Vector2.zero).fontStyle = FontStyles.Bold;
            Txt(root, "R: baştan oyna", 28, new Color(1, 1, 1, 0.5f), new Vector2(600, 40), new Vector2(0, -470));
        }

        // ================================================================ Diyalog

        public IEnumerator Say(string speaker, string text)
        {
            dialogBox.gameObject.SetActive(true);
            dialogSpeaker.text = speaker ?? "";
            dialogText.text = text;
            dialogText.maxVisibleCharacters = 0;
            dialogHint.enabled = false;
            yield return null;

            float shown = 0f;
            int lastBlip = 0;
            while (true)
            {
                shown += Time.deltaTime * 55f;
                int n = Mathf.Min(text.Length, (int)shown);
                dialogText.maxVisibleCharacters = n;
                if (n - lastBlip >= 3) { StorySfx.Play("blip", 0.35f); lastBlip = n; }
                if (n >= text.Length) break;
                if (StoryInput.Advance) { yield return null; break; }
                yield return null;
            }
            dialogText.maxVisibleCharacters = 99999;

            float blink = 0f;
            while (!StoryInput.Advance)
            {
                blink += Time.deltaTime;
                dialogHint.enabled = (blink % 0.8f) < 0.5f;
                yield return null;
            }
            yield return null;
            dialogBox.gameObject.SetActive(false);
        }

        // ================================================================ Seçim menüsü

        /// <summary>
        /// Seçenek listesi. Kilitli seçeneğe gelince buton kaçar; tıklanınca el reddeder: buton kilitli görsele döner,
        /// imleç zorunlu seçeneğe çekilir ve Edmund sarsılır. 1-9 tuşları da çalışır.
        /// </summary>
        public IEnumerator Choose(string title, Option[] opts, System.Action<int> onPick)
        {
            const float pw = 540f, step = 82f;
            var panel = Window(ChoiceLayer, "Choice", new Vector2(pw, TitleBar + 60f + opts.Length * step), new Vector2(-50, 110));
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            float top = prt.sizeDelta.y / 2f;
            Txt(prt, title, 28, Cream, new Vector2(300, TitleBar), new Vector2(-pw * 0.5f + 190f + 150f, top - TitleBar * 0.5f - 2f), TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;

            int result = -1;
            var buttons = new ChoiceButton[opts.Length];
            RectTransform forced = null;
            int unlocked = 0;
            foreach (var o in opts) if (!o.IsLocked) unlocked++;

            for (int i = 0; i < opts.Length; i++)
            {
                int idx = i;
                var pos = new Vector2(0, top - TitleBar - 30f - step * 0.5f - i * step);
                var img = Button(prt, (i + 1) + ".  " + opts[i].Label, new Vector2(pw - 60f, 68f), pos, 30, Ink, out var label);
                label.alignment = TextAlignmentOptions.Left;
                var b = img.gameObject.AddComponent<ChoiceButton>();
                b.Init(this, pos, opts[i].IsLocked, buttonSprite, buttonPressedSprite);
                b.OnPick = () =>
                {
                    if (result >= 0) return;
                    if (opts[idx].IsLocked) Reject(buttons[idx], opts[idx].Locked, forced);
                    else { result = idx; StorySfx.Play("blip"); }
                };
                buttons[i] = b;
                if (!opts[i].IsLocked && unlocked == 1) forced = img.rectTransform;
            }
            if (forced != null) StartCoroutine(Pulse(forced.GetComponent<Image>()));

            while (result < 0)
            {
                for (int i = 0; i < opts.Length && i < 9; i++)
                {
                    if (!StoryInput.Pressed(Key.Digit1 + i) && !StoryInput.Pressed(Key.Numpad1 + i)) continue;
                    if (opts[i].IsLocked) Reject(buttons[i], opts[i].Locked, forced);
                    else { result = i; StorySfx.Play("blip"); }
                }
                yield return null;
            }
            Destroy(panel.gameObject);
            yield return null;
            onPick?.Invoke(result);
        }

        void Reject(ChoiceButton b, string reason, RectTransform forced)
        {
            StorySfx.Play("deny");
            Toast(string.IsNullOrEmpty(reason) ? "El izin vermiyor." : reason);
            b.ShowLocked(buttonLockedSprite);
            StartCoroutine(Shake((RectTransform)b.transform, 0.4f, 16f, b.Home));
            Rejected?.Invoke();
            if (forced != null) StartCoroutine(PullCursor(forced));
        }

        IEnumerator PullCursor(RectTransform target)
        {
            if (Mouse.current == null) yield break;
            Vector2 start = Mouse.current.position.ReadValue();
            Vector2 end = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, target.position);
            end = Vector2.Lerp(start, end, 0.75f);
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                if (target == null) yield break;
                Mouse.current.WarpCursorPosition(Vector2.Lerp(start, end, Mathf.SmoothStep(0, 1, t / 0.35f)));
                yield return null;
            }
        }

        public IEnumerator Shake(RectTransform rt, float dur, float mag, Vector2 home)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = 1f - t / dur;
                rt.anchoredPosition = home + new Vector2(Random.Range(-mag, mag), Random.Range(-mag, mag) * 0.4f) * k;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = home;
        }

        IEnumerator Pulse(Image img)
        {
            var glow = new Color(1f, 0.82f, 0.55f, 1f);
            while (img != null)
            {
                img.color = Color.Lerp(Color.white, glow, (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f);
                yield return null;
            }
        }

        // ================================================================ Zorla Evet

        /// <summary>
        /// Evet/Hayır. Hayır'a basılırsa Hayır düşüp kaybolur, metin "zorundasın" olur, geriye sadece Evet kalır.
        /// </summary>
        public IEnumerator ForcedYes(Transform parent, string question, string forcedText)
        {
            if (parent == null) parent = ChoiceLayer;
            var win = Window(parent, "ForcedYes", new Vector2(900, 400), Vector2.zero);
            var q = Txt(win.transform, question, 44, Ink, new Vector2(800, 140), new Vector2(0, 30));

            bool yes = false, noPressed = false;
            var yesBtn = Button(win.transform, "Evet", new Vector2(240, 84), new Vector2(-150, -110), 40, new Color(0.15f, 0.4f, 0.15f), out _);
            var noBtn = Button(win.transform, "Hayır", new Vector2(240, 84), new Vector2(150, -110), 40, new Color(0.6f, 0.15f, 0.1f), out _);
            yesBtn.gameObject.AddComponent<ChoiceButton>().Init(this, yesBtn.rectTransform.anchoredPosition, false, buttonSprite, buttonPressedSprite);
            yesBtn.GetComponent<ChoiceButton>().OnPick = () => { yes = true; StorySfx.Play("blip"); };
            noBtn.gameObject.AddComponent<ChoiceButton>().Init(this, noBtn.rectTransform.anchoredPosition, false, buttonSprite, buttonPressedSprite);
            noBtn.GetComponent<ChoiceButton>().OnPick = () =>
            {
                if (noPressed) return;
                noPressed = true;
                StartCoroutine(DropNo(noBtn.rectTransform, q, forcedText));
            };

            while (!yes)
            {
                if (StoryInput.Pressed(Key.Enter)) { yes = true; StorySfx.Play("blip"); }
                yield return null;
            }
            Destroy(win.gameObject);
            yield return null;
        }

        IEnumerator DropNo(RectTransform no, TextMeshProUGUI q, string forcedText)
        {
            StorySfx.Play("thud");
            Rejected?.Invoke();
            Destroy(no.GetComponent<ChoiceButton>());
            var graphics = no.GetComponentsInChildren<Graphic>();
            float vy = 0f;
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                // Oyuncu düşüş bitmeden Evet'e basarsa pencere kapanmış olabilir
                if (no == null) yield break;
                vy -= 2600f * Time.deltaTime;
                no.anchoredPosition += new Vector2(40f * Time.deltaTime, vy * Time.deltaTime);
                no.localRotation = Quaternion.Euler(0, 0, -t * 70f);
                foreach (var g in graphics) { if (g == null) continue; var c = g.color; c.a = Mathf.Clamp01(1.1f - t); g.color = c; }
                yield return null;
            }
            if (no == null || q == null) yield break;
            Destroy(no.gameObject);
            q.text = forcedText;
            q.color = Danger;
            q.fontStyle = FontStyles.Bold;
            StartCoroutine(Shake(q.rectTransform, 0.4f, 10f, q.rectTransform.anchoredPosition));
        }

        // ================================================================ Defter

        public IEnumerator ShowNote(string title, string body)
        {
            var book = Img(ChoiceLayer, "Notebook", notebook != null ? Color.white : new Color(0.96f, 0.93f, 0.82f), new Vector2(1300, 811), new Vector2(0, 30), true);
            book.sprite = notebook;
            book.preserveAspect = true;
            var page = Rect(book.transform, "RightPage", new Vector2(500, 560), new Vector2(255, -30));
            page.localRotation = Quaternion.Euler(0, 0, -3f);
            Img(page, "Paper", new Color(0.96f, 0.9f, 0.76f, 0.95f), new Vector2(500, 560), Vector2.zero);
            Txt(page, title, 46, new Color(0.35f, 0.12f, 0.08f), new Vector2(460, 70), new Vector2(0, 230)).fontStyle = FontStyles.Bold;
            var b = Txt(page, body, 36, new Color(0.12f, 0.15f, 0.4f), new Vector2(450, 440), new Vector2(0, -40), TextAlignmentOptions.TopLeft);
            b.fontStyle = FontStyles.Italic;
            Txt(book.transform, "(kapatmak için tıkla)", 24, new Color(1, 1, 1, 0.75f), new Vector2(600, 30), new Vector2(0, -430));
            StorySfx.Play("blip");
            yield return null;
            while (!StoryInput.Advance) yield return null;
            Destroy(book.gameObject);
            yield return null;
        }

        // ================================================================ Şifre girişi

        /// <summary>Klavyeyle (sayısal modda tuş takımıyla da) şifre girişi. Esc vazgeçer.</summary>
        public IEnumerator CodeEntry(Transform parent, string title, string expected, bool digits, System.Action<bool> done)
        {
            if (parent == null) parent = ChoiceLayer;
            var win = Window(parent, "CodeEntry", new Vector2(680, digits ? 760 : 420), Vector2.zero);
            float top = win.rectTransform.sizeDelta.y / 2f;
            Txt(win.transform, title, 36, Ink, new Vector2(660, 90), new Vector2(0, top - 120));
            top -= 50f;
            var field = Img(win.transform, "Field", new Color(0.12f, 0.08f, 0.06f), new Vector2(560, 90), new Vector2(0, top - 170));
            var shown = Txt(field.transform, "", 52, new Color(0.5f, 1f, 0.6f), new Vector2(540, 90), Vector2.zero);
            var info = Txt(win.transform, "Enter: onayla   ·   Esc: vazgeç", 24, new Color(0.3f, 0.2f, 0.12f, 0.8f),
                new Vector2(660, 40), new Vector2(0, -win.rectTransform.sizeDelta.y / 2f + 45));

            string typed = "";
            int maxLen = Mathf.Max(expected.Length + 4, 8);
            bool submit = false, cancel = false;

            if (digits)
            {
                for (int i = 0; i < 12; i++)
                {
                    int r = i / 3, c = i % 3;
                    string lbl = i < 9 ? (i + 1).ToString() : i == 9 ? "Sil" : i == 10 ? "0" : "OK";
                    var key = Button(win.transform, lbl, new Vector2(150, 80), new Vector2(-170 + c * 170, top - 290 - r * 95), 36, Ink, out _);
                    var cb = key.gameObject.AddComponent<ChoiceButton>();
                    cb.Init(this, key.rectTransform.anchoredPosition, false, buttonSprite, buttonPressedSprite);
                    string captured = lbl;
                    cb.OnPick = () =>
                    {
                        StorySfx.Play("key");
                        if (captured == "Sil") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
                        else if (captured == "OK") submit = true;
                        else if (typed.Length < maxLen) typed += captured;
                    };
                }
            }

            StoryInput.ClearText();
            yield return null;
            while (true)
            {
                while (StoryInput.TryTake(out char ch))
                {
                    if (char.IsControl(ch) || (digits && !char.IsDigit(ch))) continue;
                    if (typed.Length < maxLen) { typed += ch; StorySfx.Play("key"); }
                }
                if (StoryInput.Pressed(Key.Backspace) && typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
                if (StoryInput.Pressed(Key.Enter) || StoryInput.Pressed(Key.NumpadEnter)) submit = true;
                if (StoryInput.Pressed(Key.Escape)) cancel = true;
                shown.text = typed + ((Time.time % 1f) < 0.5f ? "_" : " ");

                if (cancel) { Destroy(win.gameObject); yield return null; done?.Invoke(false); yield break; }
                if (submit)
                {
                    submit = false;
                    if (StoryInput.Fold(typed.Trim()) == StoryInput.Fold(expected))
                    {
                        StorySfx.Play("win");
                        shown.text = typed;
                        info.text = "Erişim onaylandı.";
                        yield return new WaitForSeconds(0.6f);
                        Destroy(win.gameObject);
                        yield return null;
                        done?.Invoke(true);
                        yield break;
                    }
                    StorySfx.Play("error");
                    info.text = "<color=#b02818>Yanlış şifre.</color>   Enter: onayla · Esc: vazgeç";
                    typed = "";
                    StartCoroutine(Shake(win.rectTransform, 0.35f, 14f, Vector2.zero));
                }
                yield return null;
            }
        }

        // ================================================================ Monitör ekranları

        public StoryScreen CreateScreen(ScreenStyle style)
        {
            var s = new StoryScreen();
            s.Root = Stretch(Rect(ScreenLayer, "Screen_" + style, Vector2.zero, Vector2.zero));
            var bezel = s.Root.gameObject.AddComponent<Image>();
            bezel.color = new Color(0.06f, 0.05f, 0.05f);
            bezel.raycastTarget = true;

            s.Inner = Stretch(Rect(s.Root, "Inner", Vector2.zero, Vector2.zero), style == ScreenStyle.Terminal ? 34f : 0f);
            s.Background = s.Inner.gameObject.AddComponent<Image>();
            s.Background.raycastTarget = false;
            s.Background.color = style == ScreenStyle.Terminal ? new Color(0.02f, 0.07f, 0.04f) : new Color(0.05f, 0.04f, 0.06f);

            if (style == ScreenStyle.Terminal)
            {
                for (int i = 0; i < 70; i++)
                {
                    var line = Img(s.Inner, "Scan", new Color(0f, 0f, 0f, 0.18f), new Vector2(0, 3), Vector2.zero).rectTransform;
                    line.anchorMin = new Vector2(0, i / 70f);
                    line.anchorMax = new Vector2(1, i / 70f);
                    line.sizeDelta = new Vector2(0, 3);
                }
            }
            // Arka plan görseli Area ile birebir aynı koordinatlarda (1600x900): minigame'ler görseldeki öğelere hizalanır
            var art = style == ScreenStyle.Street ? rhythmBackground : style == ScreenStyle.Desktop ? desktopBackground : null;
            if (art != null)
            {
                var full = Img(s.Inner, "Art", Color.white, Vector2.zero, Vector2.zero);
                Stretch(full.rectTransform);
                full.sprite = art;
                full.preserveAspect = true;
            }

            s.Area = Rect(s.Inner, "Area", new Vector2(1600, 900), Vector2.zero);
            return s;
        }

        public void DestroyScreen(StoryScreen s)
        {
            if (s != null && s.Root != null) Destroy(s.Root.gameObject);
        }
    }

    /// <summary>Seçim butonu: hover'da basılı görsel; kilitliyse kaçar; tıklamada OnPick.</summary>
    public class ChoiceButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public System.Action OnPick;
        public Vector2 Home { get; private set; }
        StoryUI ui;
        bool locked;
        Sprite normal, hover;
        Image img;
        float lastDodge;

        public void Init(StoryUI owner, Vector2 home, bool isLocked, Sprite normalSprite, Sprite hoverSprite)
        {
            ui = owner;
            Home = home;
            locked = isLocked;
            normal = normalSprite;
            hover = hoverSprite;
            img = GetComponent<Image>();
        }

        public void ShowLocked(Sprite lockedSprite)
        {
            if (lockedSprite == null) return;
            normal = hover = lockedSprite;
            img.sprite = lockedSprite;
            var label = GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.alpha = 0.55f;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (hover != null) img.sprite = hover;
            if (!locked || Time.time - lastDodge < 0.6f) return;
            lastDodge = Time.time;
            var off = new Vector2(Random.Range(-40f, 40f), Random.Range(-10f, 10f));
            ui.StartCoroutine(Dodge(off));
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (normal != null) img.sprite = normal;
        }

        public void OnPointerClick(PointerEventData e) => OnPick?.Invoke();

        IEnumerator Dodge(Vector2 off)
        {
            var rt = (RectTransform)transform;
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                rt.anchoredPosition = Home + off * Mathf.Sin(t / 0.5f * Mathf.PI);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = Home;
        }
    }
}

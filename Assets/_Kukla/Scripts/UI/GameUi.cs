using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Kukla
{
    public class Option
    {
        public readonly string Label;
        public readonly string Locked;   // null = seçilebilir; değilse elin reddetme mesajı
        public bool IsLocked => Locked != null;
        public Option(string label, string locked = null) { Label = label; Locked = locked; }
    }

    public enum ScreenStyle { Terminal, Street, Desktop }

    /// <summary>Minigame'lerin çizildiği tam ekran 2D "monitör". Area 1600x900 sabit koordinatlıdır.</summary>
    public class UiScreen
    {
        public RectTransform Root, Inner, Area;
        public Image Background;
    }

    /// <summary>Tüm arayüz: seçim menüsü, zorla Evet, diyalog, banner, karartma, şifre girişi.</summary>
    public class GameUi : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public RectTransform ScreenLayer, ChoiceLayer, DialogLayer, BannerLayer, FadeLayer;
        public float ScaleFactor => Canvas != null ? Canvas.scaleFactor : 1f;

        Image fade;
        RectTransform dialogBox;
        Text dialogSpeaker, dialogText, dialogHint;
        Text toast;
        float toastT;
        Text devHint;

        static readonly Color Ink = new Color(0.95f, 0.93f, 0.88f);
        static readonly Color Panel = new Color(0.07f, 0.06f, 0.08f, 0.92f);
        static readonly Color BtnCol = new Color(0.2f, 0.18f, 0.22f, 1f);
        static readonly Color Danger = new Color(0.9f, 0.2f, 0.2f);
        static readonly Color InkDark = new Color(0.26f, 0.15f, 0.09f);

        static KuklaArt Art => KuklaArt.I;
        static bool Skinned => Art.uiDialog != null && Art.uiButton != null;
        static Color BtnTint => Art.uiButton != null ? Color.white : BtnCol;
        /// <summary>Kutu/buton yazı rengi: görsel varsa koyu mürekkep, yoksa açık.</summary>
        static Color TextOnBox => Skinned ? InkDark : Ink;

        /// <summary>Görseli 9-slice olarak giydirir (görsel yoksa dokunmaz).</summary>
        public static void Skin(Image img, Sprite s, float ppuMultiplier = 2f)
        {
            if (img == null || s == null) return;
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.color = Color.white;
            var o = img.GetComponent<UnityEngine.UI.Outline>();
            if (o != null) Destroy(o);
        }

        /// <summary>Görsel varsa pencere: kırmızı başlık çubuğu ve kâğıt gövde.</summary>
        static Image Window(Transform parent, string name, Vector2 size, Vector2 pos, Color fallback)
        {
            var win = UiKit.Img(parent, name, fallback, size, pos, true);
            if (Skinned) Skin(win, Art.uiDialog);
            else UiKit.Outline(win, new Color(1, 1, 1, 0.35f), 3f);
            return win;
        }

        /// <summary>Başlık çubuğunun yüksekliği (pencere görseli 135 px, ppu çarpanı 2).</summary>
        const float TitleBar = 67f;

        public static GameUi Create(Transform parent)
        {
            var go = new GameObject("UI", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(parent, false);
                var module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }

            var ui = go.AddComponent<GameUi>();
            ui.Canvas = canvas;
            ui.Build();
            return ui;
        }

        RectTransform Layer(string name)
        {
            return UiKit.Stretch(UiKit.Rect(transform, name, Vector2.zero, Vector2.zero));
        }

        void Build()
        {
            ScreenLayer = Layer("Screens");
            ChoiceLayer = Layer("Choices");
            DialogLayer = Layer("Dialog");
            BannerLayer = Layer("Banner");
            FadeLayer = Layer("Fade");

            fade = UiKit.Img(FadeLayer, "Fade", Color.black, Vector2.zero, Vector2.zero);
            UiKit.Stretch(fade.rectTransform);

            // Diyalog kutusu (alt orta)
            bool skin = Skinned;
            var box = UiKit.Img(DialogLayer, "DialogBox", Panel, new Vector2(1400, skin ? 260 : 210), new Vector2(0, 30));
            dialogBox = box.rectTransform;
            dialogBox.anchorMin = dialogBox.anchorMax = new Vector2(0.5f, 0f);
            dialogBox.pivot = new Vector2(0.5f, 0f);
            if (skin) Skin(box, Art.uiDialog);
            else UiKit.Outline(box, new Color(1f, 1f, 1f, 0.25f), 2f);
            float h = dialogBox.sizeDelta.y * 0.5f;
            dialogSpeaker = UiKit.Txt(dialogBox, "", 30, new Color(1f, 0.85f, 0.55f), new Vector2(1100, 40),
                skin ? new Vector2(-40, h - TitleBar * 0.5f - 2f) : new Vector2(0, 70), TextAnchor.MiddleLeft);
            dialogSpeaker.fontStyle = FontStyle.Bold;
            if (skin) dialogSpeaker.rectTransform.anchoredPosition += new Vector2(160, 0);
            dialogText = UiKit.Txt(dialogBox, "", 36, skin ? InkDark : Ink, new Vector2(1300, 140),
                skin ? new Vector2(0, -TitleBar * 0.5f - 10f) : new Vector2(0, -10), TextAnchor.UpperLeft);
            dialogHint = UiKit.Txt(dialogBox, "▼", 26, skin ? new Color(0.4f, 0.2f, 0.1f, 0.7f) : new Color(1, 1, 1, 0.6f),
                new Vector2(60, 40), new Vector2(640, -h + 40));
            dialogBox.gameObject.SetActive(false);

            toast = UiKit.Txt(BannerLayer, "", 34, Danger, new Vector2(1400, 60), new Vector2(0, 430));
            toast.fontStyle = FontStyle.Bold;
            UiKit.Outline(toast, Color.black, 2f);

            devHint = UiKit.Txt(BannerLayer, "", 18, new Color(1, 1, 1, 0.35f), new Vector2(900, 30), new Vector2(-490, 520), TextAnchor.MiddleLeft);
            if (Debug.isDebugBuild)
                devHint.text = "Test: Tab minigame atla · F5 Gün 1 · F6 Sokak · F7 Gün 2 · F8 Final";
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
            UiKit.Clear(ScreenLayer);
            UiKit.Clear(ChoiceLayer);
            dialogBox.gameObject.SetActive(false);
            for (int i = BannerLayer.childCount - 1; i >= 0; i--)
            {
                var ch = BannerLayer.GetChild(i);
                if (ch != toast.transform && ch != devHint.transform) Destroy(ch.gameObject);
            }
            for (int i = FadeLayer.childCount - 1; i >= 0; i--)
            {
                var ch = FadeLayer.GetChild(i);
                if (ch != fade.transform) Destroy(ch.gameObject);
            }
            toastT = 0f;
            SetFadeColor(Color.black);
            SetFade(1f);
        }

        // ---------------------------------------------------------------- Karartma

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
            if (color.HasValue)
            {
                var cc = color.Value;
                cc.a = fade.color.a;
                fade.color = cc;
            }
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

        // ---------------------------------------------------------------- Diyalog

        public IEnumerator Say(string speaker, string text)
        {
            dialogBox.gameObject.SetActive(true);
            dialogBox.SetAsLastSibling();
            dialogSpeaker.text = speaker ?? "";
            dialogText.text = "";
            dialogHint.enabled = false;
            yield return null;

            float shown = 0f;
            int lastBlip = 0;
            while (true)
            {
                shown += Time.deltaTime * 55f;
                int n = Mathf.Min(text.Length, (int)shown);
                dialogText.text = text.Substring(0, n);
                if (n - lastBlip >= 3) { Sfx.Play("blip", 0.35f); lastBlip = n; }
                if (n >= text.Length) break;
                if (Inputs.Advance) { dialogText.text = text; yield return null; break; }
                yield return null;
            }

            dialogHint.enabled = true;
            float blink = 0f;
            while (!Inputs.Advance)
            {
                blink += Time.deltaTime;
                dialogHint.enabled = (blink % 0.8f) < 0.5f;
                yield return null;
            }
            yield return null;
            dialogBox.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Banner

        /// <summary>
        /// Büyük orta yazı. blackBg ise siyah zemin hemen tam opak gelir (karartmanın yerine geçer),
        /// sonunda yazıyla birlikte kaybolur. stay = ekranda kalır.
        /// </summary>
        public IEnumerator Banner(string title, string sub, Color color, float hold, bool blackBg, bool stay = false)
        {
            var root = UiKit.Stretch(UiKit.Rect(BannerLayer, "Banner", Vector2.zero, Vector2.zero));
            Image bg = null;
            if (blackBg)
            {
                bg = UiKit.Img(root, "Bg", Color.black, Vector2.zero, Vector2.zero);
                UiKit.Stretch(bg.rectTransform);
            }
            var content = UiKit.Stretch(UiKit.Rect(root, "Content", Vector2.zero, Vector2.zero));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
            var t = UiKit.Txt(content, title, 110, color, new Vector2(1800, 160), new Vector2(0, 30));
            t.fontStyle = FontStyle.Bold;
            UiKit.Outline(t, new Color(0, 0, 0, 0.8f), 3f);
            if (!string.IsNullOrEmpty(sub))
                UiKit.Txt(content, sub, 38, new Color(1, 1, 1, 0.75f), new Vector2(1600, 60), new Vector2(0, -70));

            for (float a = 0; a < 0.4f; a += Time.deltaTime) { group.alpha = a / 0.4f; yield return null; }
            group.alpha = 1f;
            yield return new WaitForSeconds(hold);
            if (stay) yield break;
            for (float a = 0; a < 0.5f; a += Time.deltaTime)
            {
                float k = 1f - a / 0.5f;
                group.alpha = k;
                if (bg != null) bg.color = new Color(0, 0, 0, k);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        // ---------------------------------------------------------------- Seçim menüsü

        /// <summary>
        /// Seçenek listesi. Kilitli seçeneklere gelince buton kaçar; tıklanınca el reddeder,
        /// imleci zorunlu seçeneğe çeker ve kuklayı sarsar. 1-9 tuşları da çalışır.
        /// </summary>
        public IEnumerator Choose(string title, Option[] opts, System.Action<int> onPick)
        {
            bool skin = Skinned;
            var panel = UiKit.Img(ChoiceLayer, "Choice", new Color(0, 0, 0, 0.55f), new Vector2(640, 150 + opts.Length * 100), new Vector2(-60, 90));
            if (skin) Skin(panel, Art.uiDialog);
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            float top = prt.sizeDelta.y / 2f;
            var titleText = UiKit.Txt(prt, title, 32, new Color(1f, 0.85f, 0.55f), new Vector2(skin ? 400 : 560, 50),
                skin ? new Vector2(30, top - TitleBar * 0.5f - 2f) : new Vector2(0, top - 50));
            titleText.fontStyle = FontStyle.Bold;

            int result = -1;
            var rects = new RectTransform[opts.Length];
            RectTransform forced = null;
            int unlockedCount = 0;
            foreach (var o in opts) if (!o.IsLocked) unlockedCount++;

            for (int i = 0; i < opts.Length; i++)
            {
                int idx = i;
                var pos = new Vector2(0, top - 130 - i * 100);
                var img = UiKit.Box(prt, (i + 1) + ".  " + opts[i].Label, new Vector2(560, 84), pos, BtnCol, TextOnBox, 32, out var label);
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.sizeDelta = new Vector2(500, 84);
                if (skin) Skin(img, Art.uiButton, 2.5f);
                rects[i] = img.rectTransform;
                var fx = img.gameObject.AddComponent<ChoiceButtonFx>();
                fx.Ui = this;
                fx.Locked = opts[i].IsLocked;
                fx.Home = pos;
                fx.Normal = Art.uiButton;
                fx.Hover = Art.uiButtonPressed;
                fx.OnPick = () =>
                {
                    if (result >= 0) return;
                    if (opts[idx].IsLocked) Reject(rects[idx], opts[idx].Locked, forced);
                    else { result = idx; Sfx.Play("blip"); }
                };
                if (!opts[i].IsLocked && unlockedCount == 1) forced = img.rectTransform;
            }
            if (forced != null) StartCoroutine(Pulse(forced));

            while (result < 0)
            {
                for (int i = 0; i < opts.Length && i < 9; i++)
                {
                    if (Inputs.Pressed(Key.Digit1 + i) || Inputs.Pressed(Key.Numpad1 + i))
                    {
                        if (opts[i].IsLocked) Reject(rects[i], opts[i].Locked, forced);
                        else { result = i; Sfx.Play("blip"); }
                    }
                }
                yield return null;
            }
            Destroy(panel.gameObject);
            yield return null;
            onPick?.Invoke(result);
        }

        void Reject(RectTransform btn, string reason, RectTransform forced)
        {
            Sfx.Play("deny");
            Toast(string.IsNullOrEmpty(reason) ? "El izin vermiyor." : reason);
            StartCoroutine(Shake(btn, 0.4f, 16f));
            var btnImg = btn.GetComponent<Image>();
            StartCoroutine(FlashRed(btnImg));
            var fxLocked = btn.GetComponent<ChoiceButtonFx>();
            if (Art.uiButtonLocked != null && fxLocked != null)
            {
                fxLocked.Normal = fxLocked.Hover = Art.uiButtonLocked;
                btnImg.sprite = Art.uiButtonLocked;
                var lbl = btn.GetComponentInChildren<Text>();
                if (lbl != null) lbl.color = new Color(lbl.color.r, lbl.color.g, lbl.color.b, 0.55f);
            }
            if (Game.I != null && Game.I.Player != null) Game.I.Player.Jerk();
            if (Game.I != null && Game.I.Cam != null) Game.I.Cam.Shake(0.2f, 0.05f);
            if (forced != null && Tuning.PullCursorToForcedChoice) StartCoroutine(PullCursor(forced));
        }

        IEnumerator PullCursor(RectTransform target)
        {
            if (Mouse.current == null) yield break;
            Vector2 start = Mouse.current.position.ReadValue();
            Vector2 end = RectTransformUtility.WorldToScreenPoint(null, target.position);
            end = Vector2.Lerp(start, end, 0.75f);
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                if (target == null) yield break;
                float k = Mathf.SmoothStep(0, 1, t / 0.35f);
                Mouse.current.WarpCursorPosition(Vector2.Lerp(start, end, k));
                yield return null;
            }
        }

        public IEnumerator Shake(RectTransform rt, float dur, float mag)
        {
            if (rt == null) yield break;
            Vector2 basePos = HomeOf(rt, rt.anchoredPosition);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = 1f - t / dur;
                rt.anchoredPosition = basePos + new Vector2(Random.Range(-mag, mag), Random.Range(-mag, mag) * 0.4f) * k;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = HomeOf(rt, basePos);
        }

        static Vector2 HomeOf(RectTransform rt, Vector2 fallback)
        {
            var fx = rt.GetComponent<ChoiceButtonFx>();
            return fx != null ? fx.Home : fallback;
        }

        IEnumerator FlashRed(Image img)
        {
            if (img == null) yield break;
            for (float t = 0; t < 0.4f; t += Time.deltaTime)
            {
                if (img == null) yield break;
                img.color = Color.Lerp(Danger, BtnTint, t / 0.4f);
                yield return null;
            }
            if (img != null) img.color = BtnTint;
        }

        IEnumerator Pulse(RectTransform rt)
        {
            var img = rt.GetComponent<Image>();
            var glow = Art.uiButton != null ? new Color(1f, 0.82f, 0.55f, 1f) : new Color(0.35f, 0.3f, 0.18f, 1f);
            while (rt != null)
            {
                float k = (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f;
                img.color = Color.Lerp(BtnTint, glow, k);
                yield return null;
            }
        }

        /// <summary>Kilitli butonu imleçten kaçırır (hover).</summary>
        public void Dodge(RectTransform rt)
        {
            StartCoroutine(DodgeRoutine(rt));
        }

        IEnumerator DodgeRoutine(RectTransform rt)
        {
            Vector2 basePos = HomeOf(rt, rt.anchoredPosition);
            Vector2 off = new Vector2(Random.Range(-40f, 40f), Random.Range(-10f, 10f));
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = Mathf.Sin(t / 0.5f * Mathf.PI);
                rt.anchoredPosition = basePos + off * k;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = HomeOf(rt, basePos);
        }

        // ---------------------------------------------------------------- Zorla Evet

        /// <summary>
        /// Evet/Hayır sorusu. Hayır'a basılırsa Hayır düşüp kaybolur, metin "zorundasın" olur, geriye sadece Evet kalır.
        /// Minigame 1 ve 2'de kullanılan ortak bileşen.
        /// </summary>
        public IEnumerator ForcedYes(Transform parent, string question, string forcedText)
        {
            if (parent == null) parent = ChoiceLayer;
            var win = Window(parent, "ForcedYes", new Vector2(1000, 460), Vector2.zero, new Color(0.1f, 0.1f, 0.12f, 0.96f));
            var q = UiKit.Txt(win.transform, question, 48, TextOnBox, new Vector2(880, 160), new Vector2(0, Skinned ? 45 : 90));

            bool yes = false;
            var yesBtn = UiKit.Button(win.transform, "Evet", new Vector2(280, 100), new Vector2(-180, -125), new Color(0.2f, 0.45f, 0.25f),
                Skinned ? new Color(0.15f, 0.4f, 0.15f) : Color.white, 42, out _);
            var noBtn = UiKit.Button(win.transform, "Hayır", new Vector2(280, 100), new Vector2(180, -125), new Color(0.5f, 0.2f, 0.2f),
                Skinned ? new Color(0.6f, 0.15f, 0.1f) : Color.white, 42, out _);
            if (Skinned)
            {
                Skin(yesBtn.GetComponent<Image>(), Art.uiButton, 2.5f);
                Skin(noBtn.GetComponent<Image>(), Art.uiButton, 2.5f);
            }
            yesBtn.onClick.AddListener(() => { yes = true; Sfx.Play("blip"); });
            bool noPressed = false;
            noBtn.onClick.AddListener(() => { if (!noPressed) { noPressed = true; StartCoroutine(DropNo(noBtn.GetComponent<RectTransform>(), q, forcedText)); } });

            while (!yes)
            {
                if (Inputs.Pressed(Key.Enter)) { yes = true; Sfx.Play("blip"); }
                yield return null;
            }
            Destroy(win.gameObject);
            yield return null;
        }

        IEnumerator DropNo(RectTransform no, Text q, string forcedText)
        {
            Sfx.Play("thud");
            var btn = no.GetComponent<Button>();
            btn.interactable = false;
            if (Game.I != null && Game.I.Player != null) Game.I.Player.Jerk();
            var graphics = no.GetComponentsInChildren<Graphic>();
            Vector2 start = no.anchoredPosition;
            float vy = 0f;
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                vy -= 2600f * Time.deltaTime;
                no.anchoredPosition += new Vector2(40f * Time.deltaTime, vy * Time.deltaTime);
                no.localRotation = Quaternion.Euler(0, 0, -t * 70f);
                foreach (var g in graphics) { var c = g.color; c.a = Mathf.Clamp01(1.1f - t); g.color = c; }
                yield return null;
            }
            Destroy(no.gameObject);
            q.text = forcedText;
            q.color = Danger;
            q.fontStyle = FontStyle.Bold;
            StartCoroutine(Shake(q.rectTransform, 0.4f, 10f));
        }

        // ---------------------------------------------------------------- Not / defter

        public IEnumerator ShowNote(string title, string body)
        {
            if (Art.notebook != null)
            {
                // Açık defter görseli: yazı sağ sayfada
                var book = UiKit.Img(ChoiceLayer, "Notebook", Color.white, new Vector2(1300, 811), new Vector2(0, 30), true);
                book.sprite = Art.notebook;
                book.preserveAspect = true;
                var page = UiKit.Rect(book.transform, "RightPage", new Vector2(470, 520), new Vector2(255, -30));
                page.localRotation = Quaternion.Euler(0, 0, -3f);
                UiKit.Img(page, "Paper", new Color(0.96f, 0.9f, 0.76f, 0.92f), new Vector2(470, 520), Vector2.zero);
                UiKit.Txt(page, title, 40, new Color(0.35f, 0.12f, 0.08f), new Vector2(440, 60), new Vector2(0, 220)).fontStyle = FontStyle.Bold;
                UiKit.Txt(page, body, 31, new Color(0.12f, 0.15f, 0.4f), new Vector2(430, 400), new Vector2(0, -30), TextAnchor.UpperLeft).fontStyle = FontStyle.Italic;
                UiKit.Txt(book.transform, "(kapatmak için tıkla)", 24, new Color(1, 1, 1, 0.7f), new Vector2(600, 30), new Vector2(0, -430));
                Sfx.Play("blip");
                yield return null;
                while (!Inputs.Advance) yield return null;
                Destroy(book.gameObject);
                yield return null;
                yield break;
            }
            var paper = UiKit.Img(ChoiceLayer, "Note", new Color(0.96f, 0.93f, 0.82f), new Vector2(760, 640), Vector2.zero, true);
            paper.rectTransform.localRotation = Quaternion.Euler(0, 0, 2f);
            for (int i = 0; i < 12; i++)
                UiKit.Img(paper.transform, "Line", new Color(0.55f, 0.65f, 0.85f, 0.35f), new Vector2(680, 2), new Vector2(0, 180 - i * 42));
            UiKit.Txt(paper.transform, title, 44, new Color(0.3f, 0.12f, 0.1f), new Vector2(680, 60), new Vector2(0, 260)).fontStyle = FontStyle.Bold;
            UiKit.Txt(paper.transform, body, 34, new Color(0.12f, 0.15f, 0.4f), new Vector2(660, 440), new Vector2(0, -20), TextAnchor.UpperLeft).fontStyle = FontStyle.Italic;
            UiKit.Txt(paper.transform, "(kapatmak için tıkla)", 22, new Color(0, 0, 0, 0.4f), new Vector2(600, 30), new Vector2(0, -290));
            Sfx.Play("blip");
            yield return null;
            while (!Inputs.Advance) yield return null;
            Destroy(paper.gameObject);
            yield return null;
        }

        // ---------------------------------------------------------------- Şifre girişi

        /// <summary>Klavyeyle (ve sayısal modda tuş takımıyla) şifre girişi. Esc vazgeçer.</summary>
        public IEnumerator CodeEntry(Transform parent, string title, string expected, bool digits, System.Action<bool> done)
        {
            if (parent == null) parent = ChoiceLayer;
            var win = Window(parent, "CodeEntry", new Vector2(740, digits ? 780 : 440), Vector2.zero, new Color(0.12f, 0.13f, 0.15f, 0.97f));
            float top = win.rectTransform.sizeDelta.y / 2f;
            UiKit.Txt(win.transform, title, 36, TextOnBox, new Vector2(660, 90), new Vector2(0, top - (Skinned ? 120 : 70)));
            if (Skinned) top -= 50f;
            var field = UiKit.Img(win.transform, "Field", new Color(0.03f, 0.03f, 0.04f), new Vector2(560, 90), new Vector2(0, top - 170));
            var shown = UiKit.Txt(field.transform, "", 52, new Color(0.5f, 1f, 0.6f), new Vector2(540, 90), Vector2.zero, TextAnchor.MiddleCenter, UiKit.Mono);
            var info = UiKit.Txt(win.transform, "Enter: onayla   ·   Esc: vazgeç", 24, Skinned ? new Color(0.3f, 0.2f, 0.12f, 0.8f) : new Color(1, 1, 1, 0.5f),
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
                    var b = UiKit.Button(win.transform, lbl, new Vector2(150, 80), new Vector2(-170 + c * 170, top - 290 - r * 95),
                        new Color(0.25f, 0.27f, 0.3f), TextOnBox, 36, out _);
                    if (Skinned) Skin(b.GetComponent<Image>(), Art.uiButton, 3f);
                    string captured = lbl;
                    b.onClick.AddListener(() =>
                    {
                        Sfx.Play("key");
                        if (captured == "Sil") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
                        else if (captured == "OK") submit = true;
                        else if (typed.Length < maxLen) typed += captured;
                    });
                }
            }

            Inputs.ClearText();
            yield return null;
            while (true)
            {
                while (Inputs.TryTake(out char ch))
                {
                    if (char.IsControl(ch)) continue;
                    if (digits && !char.IsDigit(ch)) continue;
                    if (typed.Length < maxLen) { typed += ch; Sfx.Play("key"); }
                }
                if (Inputs.Pressed(Key.Backspace) && typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
                if (Inputs.Pressed(Key.Enter) || Inputs.Pressed(Key.NumpadEnter)) submit = true;
                if (Inputs.Pressed(Key.Escape)) cancel = true;
                shown.text = typed + ((Time.time % 1f) < 0.5f ? "_" : " ");

                if (cancel) { Destroy(win.gameObject); yield return null; done?.Invoke(false); yield break; }
                if (submit)
                {
                    submit = false;
                    if (Inputs.Fold(typed.Trim()) == Inputs.Fold(expected))
                    {
                        Sfx.Play("win");
                        shown.text = typed;
                        shown.color = Color.white;
                        info.text = "Erişim onaylandı.";
                        yield return new WaitForSeconds(0.6f);
                        Destroy(win.gameObject);
                        yield return null;
                        done?.Invoke(true);
                        yield break;
                    }
                    Sfx.Play("error");
                    info.text = "<color=#ff5555>Yanlış şifre.</color>   Enter: onayla · Esc: vazgeç";
                    typed = "";
                    StartCoroutine(Shake(win.rectTransform, 0.35f, 14f));
                }
                yield return null;
            }
        }

        // ---------------------------------------------------------------- Monitör ekranları

        public UiScreen CreateScreen(ScreenStyle style)
        {
            var s = new UiScreen();
            s.Root = UiKit.Stretch(UiKit.Rect(ScreenLayer, "Screen_" + style, Vector2.zero, Vector2.zero));
            var bezel = s.Root.gameObject.AddComponent<Image>();
            bezel.color = style == ScreenStyle.Street ? new Color(0.08f, 0.05f, 0.04f) : new Color(0.09f, 0.09f, 0.1f);
            bezel.raycastTarget = true;

            s.Inner = UiKit.Stretch(UiKit.Rect(s.Root, "Inner", Vector2.zero, Vector2.zero), style == ScreenStyle.Street ? 0f : 34f);
            s.Background = s.Inner.gameObject.AddComponent<Image>();
            s.Background.raycastTarget = false;
            switch (style)
            {
                case ScreenStyle.Terminal: s.Background.color = new Color(0.02f, 0.07f, 0.04f); break;
                case ScreenStyle.Street: s.Background.color = new Color(0.13f, 0.07f, 0.16f); break;
                default: s.Background.color = new Color(0.1f, 0.32f, 0.62f); break;
            }
            if (style == ScreenStyle.Street && Art.mgRhythm != null)
            {
                s.Background.sprite = Art.mgRhythm;
                s.Background.color = Color.white;
            }
            if (style == ScreenStyle.Desktop && Art.mgDesktop != null)
            {
                // Area ile birebir aynı koordinatlar: imleç oyunu görseldeki klasöre hizalanır
                s.Background.color = new Color(0.02f, 0.02f, 0.04f);
                var desk = UiKit.Img(s.Inner, "Desktop", Color.white, new Vector2(1600, 900), Vector2.zero);
                desk.sprite = Art.mgDesktop;
            }

            if (style == ScreenStyle.Terminal)
            {
                for (int i = 0; i < 70; i++)
                {
                    var line = UiKit.Img(s.Inner, "Scan", new Color(0f, 0f, 0f, 0.18f), new Vector2(0, 3), Vector2.zero);
                    var rt = line.rectTransform;
                    rt.anchorMin = new Vector2(0, i / 70f);
                    rt.anchorMax = new Vector2(1, i / 70f);
                    rt.sizeDelta = new Vector2(0, 3);
                }
            }
            else if (style == ScreenStyle.Street && Art.mgRhythm == null)
            {
                // Sokak lambası halkaları: sıcak, elle çizilmiş his
                UiKit.Img(s.Inner, "Glow1", new Color(1f, 0.7f, 0.3f, 0.06f), new Vector2(900, 900), new Vector2(-600, 300));
                UiKit.Img(s.Inner, "Glow2", new Color(1f, 0.5f, 0.6f, 0.05f), new Vector2(700, 700), new Vector2(650, -200));
                for (int i = 0; i < 30; i++)
                    UiKit.Img(s.Inner, "Star", new Color(1, 1, 1, Random.Range(0.1f, 0.4f)), Vector2.one * Random.Range(2f, 5f),
                        new Vector2(Random.Range(-900f, 900f), Random.Range(-500f, 500f)));
            }

            s.Area = UiKit.Rect(s.Inner, "Area", new Vector2(1600, 900), Vector2.zero);
            return s;
        }

        /// <summary>Tam ekran görsel kart (ör. "Devamı Gelecek"). Ekranda kalır.</summary>
        public IEnumerator ShowCard(Sprite card, float fadeIn)
        {
            var root = UiKit.Stretch(UiKit.Rect(BannerLayer, "Card", Vector2.zero, Vector2.zero));
            UiKit.Stretch(UiKit.Img(root, "Black", Color.black, Vector2.zero, Vector2.zero).rectTransform);
            var img = UiKit.Img(root, "Art", new Color(1, 1, 1, 0), Vector2.zero, Vector2.zero);
            UiKit.Stretch(img.rectTransform);
            img.sprite = card;
            img.preserveAspect = true;
            for (float t = 0; t < fadeIn; t += Time.deltaTime)
            {
                img.color = new Color(1, 1, 1, t / fadeIn);
                yield return null;
            }
            img.color = Color.white;
        }

        public void DestroyScreen(UiScreen s)
        {
            if (s != null && s.Root != null) Destroy(s.Root.gameObject);
        }
    }

    /// <summary>Seçim butonu: hover'da kilitliyse kaçar, tıklamada OnPick.</summary>
    public class ChoiceButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public GameUi Ui;
        public bool Locked;
        public System.Action OnPick;
        public Vector2 Home;
        public Sprite Normal, Hover;
        float lastDodge;

        void SetSprite(Sprite s)
        {
            if (s == null) return;
            var img = GetComponent<Image>();
            if (img != null) img.sprite = s;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            SetSprite(Hover);
            if (!Locked || Time.time - lastDodge < 0.6f) return;
            lastDodge = Time.time;
            Ui.Dodge((RectTransform)transform);
        }

        public void OnPointerExit(PointerEventData e) => SetSprite(Normal);

        public void OnPointerClick(PointerEventData e) => OnPick?.Invoke();
    }
}

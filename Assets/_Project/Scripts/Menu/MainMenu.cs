using System.Collections;
using Puppet.Apartment;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Puppet.Menu
{
    /// <summary>
    /// The title screen (its own scene, build index 0): the title hangs on its strings over a
    /// spotlit black stage, with a Start button and a music on/off switch.
    /// Start fades to black and loads the stage, which opens on Day 1's card (also on black).
    /// Builds its UI at runtime. Every art slot is optional: empty = an ink-style placeholder,
    /// so drawn art can be dropped in through the Inspector later without touching code.
    /// Keys: Enter/Space = Start, M = music on/off.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Header("Game")]
        [Tooltip("Scene loaded by Start (must be in Build Settings).")]
        public string gameScene = "Gameplay";

        [Header("Art (all optional; empty = placeholder)")]
        [Tooltip("Full-screen backdrop, 1920x1080. Empty = black stage with a spotlight.")]
        public Sprite backdrop;
        [Tooltip("Title logo sign, transparent PNG. Empty = the title in Pirata One.")]
        public Sprite titleLogo;
        [Tooltip("Tagline banner hanging under the title sign (UI_MenuTagline), transparent PNG. Empty = the tagline text in Pirata One.")]
        public Sprite taglineBanner;
        [Tooltip("Button frame (Assets/_Game/Art/UI/UI_Button).")]
        public Sprite buttonSprite;
        [Tooltip("Button frame while pressed (UI_ButtonPressed).")]
        public Sprite buttonPressedSprite;
        [Tooltip("Icon on the music button when music is on. Empty = text only.")]
        public Sprite musicOnIcon;
        [Tooltip("Icon on the music button when music is off.")]
        public Sprite musicOffIcon;
        [Tooltip("Curtain that closes over the menu and opens onto the game. Empty = placeholder velvet.")]
        public Sprite curtainLeft;
        [Tooltip("Right curtain. Empty = the left one mirrored.")]
        public Sprite curtainRight;
        [Tooltip("Empty = Resources/Fonts/PirataOne-Regular.")]
        public Font font;

        [Header("Edmund peeking from behind the right curtain")]
        [Tooltip("Edmund's head (Assets/_Game/Art/Edmund/Edmund_Head). Empty, or no backdrop = no peeking.")]
        public Sprite peekHead;
        [Tooltip("Head width in canvas px (1920x1080).")]
        public float peekHeadWidth = 210f;
        [Tooltip("Head centre height, as a fraction of the screen from the bottom. 0.56 = just above the curtain's " +
                 "tie-back knot, about where Edmund's head would be if he stood behind it.")]
        [Range(0f, 1f)] public float peekHeight = 0.56f;
        [Tooltip("Upward tilt of the head (degrees; + = crown leaning out towards the stage, chin up).")]
        public float peekTilt = 14f;
        [Tooltip("How far past the curtain edge the head pokes out, in canvas px (0 = hidden right at the edge). ~100 shows one eye.")]
        public float peekOut = 100f;
        [Tooltip("How much further he slides out on a curious lean (canvas px).")]
        public float peekLeanOut = 40f;
        [Tooltip("Inner edge of the right curtain painted on the backdrop: (x, y) as fractions of the backdrop, " +
                 "y from the bottom, listed top to bottom. Edmund is hidden to the right of this line.")]
        public Vector2[] curtainEdge =
        {
            new(0.752f, 0.851f), new(0.761f, 0.745f), new(0.791f, 0.639f), new(0.821f, 0.575f),
            new(0.859f, 0.511f), new(0.865f, 0.458f), new(0.858f, 0.373f), new(0.844f, 0.299f), new(0.830f, 0.214f),
        };

        [Header("Words")]
        public string title = "Unstrung";
        public string tagline = "Do you believe you ever had a choice?";
        public string startLabel = "Start";
        public string musicOnLabel = "Music: On";
        public string musicOffLabel = "Music: Off";

        [Header("Music")]
        [Tooltip("Plays under the menu (respects the music switch). Empty = silent menu.")]
        public AudioClip menuMusic;
        [Range(0f, 1f)] public float menuMusicVolume = 0.5f;

        [Header("Feel")]
        public float fadeInSeconds = 0.8f;
        public float fadeOutSeconds = 0.7f;
        [Tooltip("Start closes the curtains over the menu and opens them onto the game. Off = fade to black.")]
        public bool curtainOpening = true;
        [Tooltip("How far the title sways on its strings (degrees).")]
        public float titleSway = 1.5f;
        [Header("Buttons: hover")]
        [Tooltip("Tint of a hovered / selected button (and the music icon on it).")]
        public Color hoverTint = new(1f, 0.84f, 0.55f);
        [Tooltip("A hovered button looks half-pressed: this much smaller...")]
        public float hoverScale = 0.96f;
        [Tooltip("...and sunk this far (canvas px).")]
        public float hoverSink = 6f;

        const float TitleTop = 470f; // canvas px above centre

        Canvas canvas;
        RectTransform titleRt, taglineRt, startRt, musicRt;
        Image fade, musicIcon;
        Text musicText;
        Button startButton, musicButton;
        AudioSource music;
        bool starting;
        float shown;
        RectTransform peekRt;
        float peekEdgeX, peekHiddenX; // curtain edge at the head's height / furthest right across it (fractions)
        float peekAmount, peekLean, nextPeekMood, peekMoodUntil;
        int peekMood; // 0 = idle, 1 = curious lean out, 2 = shy duck back

        static Color Ink => InkArt.Ink;
        static Color Cream => InkArt.Cream;

        void Awake()
        {
            if (font == null)
                font = GameFont.Font;
            Time.timeScale = 1f;
            Build();
            MusicSettings.Changed += OnMusicChanged;
            RefreshMusic();
        }

        void OnDestroy() => MusicSettings.Changed -= OnMusicChanged;

        void Start()
        {
            if (menuMusic != null)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.clip = menuMusic;
                music.loop = true;
                music.playOnAwake = false;
                music.spatialBlend = 0f;
                music.volume = 0f;
                music.mute = MusicSettings.Muted;
                music.Play();
            }
            EventSystem.current?.SetSelectedGameObject(startButton.gameObject);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            // Fade in from black (the same black the day cards hang on).
            if (!starting)
            {
                shown = Mathf.MoveTowards(shown, 1f, dt / Mathf.Max(0.05f, fadeInSeconds));
                SetFade(1f - shown);
                if (music != null) music.volume = menuMusicVolume * shown;
            }

            // The title hangs on strings: a slow sway, and a little bob.
            if (titleRt != null)
            {
                titleRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.9f) * titleSway);
                titleRt.anchoredPosition = new Vector2(0f, TitleTop + Mathf.Sin(now * 1.3f) * 6f);
            }
            // The tagline hangs from the sign and swings a beat behind it.
            if (taglineRt != null)
                taglineRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.9f - 0.7f) * titleSway * 0.8f);

            UpdatePeek(dt, now);

            // Only a hovered button looks different (warm, half-pressed); the rest are back to normal.
            Pop(startRt, startButton, dt, Hovered(startRt), null, StartPos);
            Pop(musicRt, musicButton, dt, Hovered(musicRt), musicIcon, MusicPos);

            var kb = Keyboard.current;
            if (kb == null || starting) return;
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                StartGame();
            else if (kb.mKey.wasPressedThisFrame)
                ToggleMusic();
        }

        // ---------- Actions ----------

        public void StartGame()
        {
            if (starting) return;
            starting = true;
            startButton.interactable = false;
            musicButton.interactable = false;
            if (curtainOpening) StartCoroutine(CurtainsAndLoad());
            else StartCoroutine(FadeAndLoad());
        }

        IEnumerator CurtainsAndLoad()
        {
            bool closed = false;
            CurtainTransition.Play(gameScene, curtainLeft, curtainRight, () => closed = true);
            // The menu music bows out while the curtains swing shut; the stage's theme takes over.
            float vol = music != null ? music.volume : 0f;
            for (float t = 0f; !closed; t += Time.unscaledDeltaTime / 0.9f)
            {
                if (music != null) music.volume = vol * (1f - Mathf.Clamp01(t));
                yield return null;
            }
            if (music != null) music.Stop();
        }

        public void ToggleMusic() => MusicSettings.Toggle();

        IEnumerator FadeAndLoad()
        {
            float from = 1f - shown;
            float vol = music != null ? music.volume : 0f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeOutSeconds))
            {
                SetFade(Mathf.Lerp(from, 1f, t));
                if (music != null) music.volume = vol * (1f - t);
                yield return null;
            }
            SetFade(1f);
            if (music != null) music.Stop();
            SceneManager.LoadScene(gameScene);
        }

        void OnMusicChanged(bool muted) => RefreshMusic();

        void RefreshMusic()
        {
            bool muted = MusicSettings.Muted;
            if (music != null) music.mute = muted;
            if (musicText != null) musicText.text = muted ? musicOffLabel : musicOnLabel;
            if (musicIcon != null)
            {
                var icon = muted ? musicOffIcon : musicOnIcon;
                musicIcon.sprite = icon;
                musicIcon.enabled = icon != null;
                // Text sits beside the icon when there is one, centred otherwise.
                var trt = musicText.rectTransform;
                trt.offsetMin = new Vector2(icon != null ? 95f : 20f, trt.offsetMin.y);
            }
        }

        // ---------- UI ----------

        void Build()
        {
            var go = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)go.transform;

            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // Backdrop.
            var back = NewImage("Backdrop", root, backdrop, Color.black);
            Stretch(back.rectTransform);
            if (backdrop != null) { back.color = Color.white; back.preserveAspect = false; }
            else
            {
                // Placeholder: a warm spotlight on the black stage, and a strip of stage floor.
                var spot = NewImage("Spotlight", root, InkArt.Glow(), new Color(InkArt.Brass.r, InkArt.Brass.g, InkArt.Brass.b, 0.35f));
                spot.rectTransform.sizeDelta = new Vector2(1500f, 1100f);
                spot.rectTransform.anchoredPosition = new Vector2(0f, 60f);
                var floor = NewImage("Stage Floor", root, InkArt.Box(19.6f, 1.6f, InkArt.DarkWood, hatch: 0.6f, radius: 0.02f), Color.white);
                var frt = floor.rectTransform;
                frt.anchorMin = new Vector2(0.5f, 0f); frt.anchorMax = new Vector2(0.5f, 0f);
                frt.pivot = new Vector2(0.5f, 0f);
                frt.sizeDelta = new Vector2(1960f, 160f);
                frt.anchoredPosition = new Vector2(0f, -20f);
            }

            // Edmund, peeking out from behind the right curtain (only the painted backdrop has one).
            if (backdrop != null && peekHead != null && curtainEdge != null && curtainEdge.Length >= 2)
                BuildPeek(root);

            // Title: a sign hanging on two strings from the fly space.
            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleRt = (RectTransform)titleGo.transform;
            titleRt.SetParent(root, false);
            titleRt.pivot = new Vector2(0.5f, 1f); // swings from the top, where the strings are tied
            titleRt.sizeDelta = new Vector2(950f, 380f);
            titleRt.anchoredPosition = new Vector2(0f, TitleTop);

            // Tagline: a paper banner hanging from the bottom of the sign on its own two strings
            // (built first, so its strings tuck in behind the sign).
            taglineRt = new GameObject("Tagline", typeof(RectTransform)).GetComponent<RectTransform>();
            taglineRt.SetParent(titleRt, false);
            taglineRt.anchorMin = taglineRt.anchorMax = new Vector2(0.5f, 0f);
            taglineRt.pivot = new Vector2(0.5f, 1f); // swings from where its strings tie on
            taglineRt.sizeDelta = new Vector2(760f, 253f);
            taglineRt.anchoredPosition = new Vector2(0f, 50f);
            if (taglineBanner != null)
            {
                var img = NewImage("Banner", taglineRt, taglineBanner, Color.white);
                Stretch(img.rectTransform);
                img.preserveAspect = true;
            }
            else if (!string.IsNullOrEmpty(tagline))
            {
                var line = NewText("Tagline Text", taglineRt, tagline, 46, Cream);
                Stretch(line.rectTransform);
                line.fontStyle = FontStyle.Italic;
            }

            if (titleLogo != null)
            {
                var img = NewImage("Logo", titleRt, titleLogo, Color.white);
                Stretch(img.rectTransform);
                img.preserveAspect = true;
            }
            else
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    var str = NewImage("String", titleRt, InkArt.Pixel(), Ink);
                    var srt = str.rectTransform;
                    srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
                    srt.pivot = new Vector2(0.5f, 0f);
                    srt.sizeDelta = new Vector2(4f, 600f);
                    srt.anchoredPosition = new Vector2(i * 300f, -60f);
                }
                var sign = NewImage("Sign", titleRt, InkArt.Box(9.4f, 3.2f, InkArt.Paper, hatch: 0.22f, radius: 0.3f, ink: 0.09f), Color.white);
                sign.rectTransform.sizeDelta = new Vector2(940f, 320f);
                var label = NewText("Title Text", sign.rectTransform, title, 210, Ink);
                Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(0f, 20f);
            }

            // Buttons, stacked under the title.
            startButton = NewButton("Start Button", root, startLabel, StartPos, new Vector2(440f, 165f), 92, out startRt, out _);
            startButton.onClick.AddListener(StartGame);
            musicButton = NewButton("Music Button", root, musicOnLabel, MusicPos, new Vector2(380f, 142f), 64, out musicRt, out musicText);
            musicButton.onClick.AddListener(ToggleMusic);
            musicIcon = NewImage("Music Icon", musicRt, null, Color.white);
            var irt = musicIcon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.sizeDelta = new Vector2(78f, 78f);
            irt.anchoredPosition = new Vector2(80f, 4f);
            musicIcon.preserveAspect = true;
            musicIcon.raycastTarget = false;

            var nav = startButton.navigation; nav.mode = Navigation.Mode.Vertical; startButton.navigation = nav;
            nav = musicButton.navigation; nav.mode = Navigation.Mode.Vertical; musicButton.navigation = nav;

            // Black on top, for fading in and out.
            fade = NewImage("Fade", root, null, Color.black);
            Stretch(fade.rectTransform);
            fade.raycastTarget = false;
            SetFade(1f);
        }

        // ---------- Edmund peeking ----------

        // The curtain is painted into the backdrop, so "behind" it means clipped along its edge:
        // a full-screen mask (stretched exactly like the backdrop) that is solid left of the
        // curtain's inner edge and empty right of it. The head slides out from the empty side.
        void BuildPeek(RectTransform root)
        {
            const int W = 1024, H = 576;
            var tex = new Texture2D(W, H, TextureFormat.Alpha8, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new byte[W * H];
            for (int y = 0; y < H; y++)
            {
                int edge = Mathf.RoundToInt(CurtainEdgeX((y + 0.5f) / H) * W);
                for (int x = 0; x < W; x++) px[y * W + x] = (byte)(x < edge ? 255 : 0);
            }
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            var clip = NewImage("Curtain Clip", root, Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f), Color.white);
            Stretch(clip.rectTransform);
            clip.raycastTarget = false;
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var head = NewImage("Edmund Head", clip.rectTransform, peekHead, Color.white);
            head.raycastTarget = false;
            head.preserveAspect = true;
            peekRt = head.rectTransform;
            peekRt.anchorMin = peekRt.anchorMax = new Vector2(0f, peekHeight);
            var size = peekHead.rect.size;
            peekRt.sizeDelta = new Vector2(peekHeadWidth, peekHeadWidth * size.y / Mathf.Max(1f, size.x));
            peekRt.pivot = new Vector2(0.5f, 0.5f);
            // Upright, tipped a little up as he looks round the curtain. Only ever slides in x.
            peekRt.localRotation = Quaternion.Euler(0f, 0f, peekTilt);
            // As fractions; turned into canvas px each frame. The edge slants, so "hidden" clears its
            // furthest point anywhere across the head's height.
            peekEdgeX = CurtainEdgeX(peekHeight);
            float halfH = peekRt.sizeDelta.y / 1080f * 0.6f;
            peekHiddenX = Mathf.Max(CurtainEdgeX(peekHeight - halfH), CurtainEdgeX(peekHeight), CurtainEdgeX(peekHeight + halfH));
            nextPeekMood = Time.unscaledTime + 6f;
            SetPeek(0f, 0f, 0f);
        }

        // Curtain edge x (fraction of the backdrop) at height v (fraction from the bottom).
        float CurtainEdgeX(float v)
        {
            var e = curtainEdge;
            if (v >= e[0].y) return e[0].x;
            for (int i = 1; i < e.Length; i++)
                if (v >= e[i].y)
                    return Mathf.Lerp(e[i].x, e[i - 1].x, Mathf.InverseLerp(e[i].y, e[i - 1].y, v));
            return e[e.Length - 1].x;
        }

        void UpdatePeek(float dt, float now)
        {
            if (peekRt == null) return;
            // Out once the menu has faded in; back behind the curtain when Start is pressed.
            float target = starting ? 0f : (shown > 0.95f ? 1f : 0f);
            if (!starting && now >= nextPeekMood)
            {
                // Every so often: a curious lean further out, or a shy duck back in.
                peekMood = Random.value < 0.6f ? 1 : 2;
                peekMoodUntil = now + (peekMood == 1 ? Random.Range(1.4f, 2.2f) : Random.Range(0.8f, 1.3f));
                nextPeekMood = now + Random.Range(6f, 11f);
            }
            if (now >= peekMoodUntil) peekMood = 0;
            float lean = starting ? 0f : peekMood == 1 ? 1f : 0f;
            if (!starting && peekMood == 2) target = 0.25f;

            float speed = starting ? 9f : 3.5f;
            peekAmount = Mathf.Lerp(peekAmount, target, 1f - Mathf.Exp(-speed * dt));
            peekLean = Mathf.Lerp(peekLean, lean, 1f - Mathf.Exp(-3f * dt));
            SetPeek(peekAmount, peekLean, now);
        }

        void SetPeek(float amount, float lean, float now)
        {
            // Read every frame so the Inspector values can be tuned live in Play mode.
            peekRt.anchorMin = peekRt.anchorMax = new Vector2(0f, peekHeight);
            var size = peekHead.rect.size;
            peekRt.sizeDelta = new Vector2(peekHeadWidth, peekHeadWidth * size.y / Mathf.Max(1f, size.x));
            peekRt.localRotation = Quaternion.Euler(0f, 0f, peekTilt);
            peekEdgeX = CurtainEdgeX(peekHeight);
            float halfH = peekRt.sizeDelta.y / 1080f * 0.6f;
            peekHiddenX = Mathf.Max(CurtainEdgeX(peekHeight - halfH), peekEdgeX, CurtainEdgeX(peekHeight + halfH));

            var parent = (RectTransform)peekRt.parent;
            float edge = peekEdgeX * parent.rect.width;
            float half = peekRt.sizeDelta.x * 0.55f; // half its width, plus a little for the tilt
            float hiddenX = peekHiddenX * parent.rect.width + half + 20f; // whole head tucked behind the velvet
            // Idle: a slow little creep in and out, sideways only.
            float creep = Mathf.Sin(now * 0.9f) * 6f * amount;
            float outX = edge + half - peekOut - lean * peekLeanOut + creep;
            peekRt.anchoredPosition = new Vector2(Mathf.Lerp(hiddenX, outX, amount), 0f);
        }

        Button NewButton(string name, RectTransform parent, string label, Vector2 pos, Vector2 size, int fontSize,
                         out RectTransform rt, out Text text)
        {
            var bg = buttonSprite != null
                ? NewImage(name, parent, buttonSprite, Color.white)
                : NewImage(name, parent, InkArt.Box(size.x / 100f, size.y / 100f, InkArt.Brass, hatch: 0.22f, radius: 0.35f, ink: 0.08f), Color.white);
            rt = bg.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            if (buttonSprite != null && buttonPressedSprite != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { pressedSprite = buttonPressedSprite };
            }
            else
            {
                var c = button.colors;
                c.normalColor = Color.white;
                c.highlightedColor = new Color(1f, 0.96f, 0.88f);
                c.selectedColor = new Color(1f, 0.96f, 0.88f);
                c.pressedColor = new Color(0.82f, 0.74f, 0.64f);
                c.disabledColor = new Color(0.75f, 0.7f, 0.65f);
                button.colors = c;
            }
            text = NewText("Label", rt, label, fontSize, Ink);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(20f, 8f);  // the frame's shaded lip sits at the bottom
            text.rectTransform.offsetMax = new Vector2(-20f, 0f);
            return button;
        }

        static bool Hovered(RectTransform rt)
        {
            var mouse = Mouse.current;
            return rt != null && mouse != null && RectTransformUtility.RectangleContainsScreenPoint(rt, mouse.position.ReadValue(), null);
        }

        static readonly Vector2 StartPos = new(0f, -205f), MusicPos = new(0f, -375f);

        void Pop(RectTransform rt, Button b, float dt, bool lit, Image icon, Vector2 home)
        {
            if (rt == null || b == null) return;
            bool on = b.interactable && lit;
            float k = 1f - Mathf.Exp(-18f * dt);
            float s = Mathf.Lerp(rt.localScale.x, on ? hoverScale : 1f, k);
            rt.localScale = new Vector3(s, s, 1f);
            rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, home + (on ? new Vector2(0f, -hoverSink) : Vector2.zero), k);
            // Warm glow on the button's drawing (and its icon), eased in and out.
            var img = b.targetGraphic as Image;
            if (img != null) img.color = Color.Lerp(img.color, on ? hoverTint : Color.white, 1f - Mathf.Exp(-14f * dt));
            if (icon != null) icon.color = Color.Lerp(icon.color, on ? hoverTint : Color.white, 1f - Mathf.Exp(-14f * dt));
        }

        Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        Text NewText(string name, RectTransform parent, string s, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            ((RectTransform)go.transform).SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow; // PirataOne's line height is taller than the box
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void SetFade(float a)
        {
            if (fade == null) return;
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
            fade.enabled = a > 0.001f;
        }
    }
}

using System.Collections;
using Puppet.Apartment;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Puppet.Menu
{
    /// <summary>
    /// The opening of the show: two velvet curtains swing shut over the main menu, the stage
    /// scene loads behind them, and they draw open onto Day 1's card (which holds its full time
    /// once they're open). Lives across the scene load, then removes itself.
    /// Curtain art is optional: empty = a procedural ink-hatched velvet placeholder.
    /// </summary>
    public class CurtainTransition : MonoBehaviour
    {
        [Tooltip("Left curtain panel. Empty = placeholder velvet.")]
        public Sprite leftCurtain;
        [Tooltip("Right curtain panel. Empty = the left one mirrored.")]
        public Sprite rightCurtain;
        public float closeSeconds = 0.9f;
        public float pauseSeconds = 0.35f;
        public float openSeconds = 1.4f;

        static readonly Color Velvet = new(0.6f, 0.15f, 0.11f);

        RectTransform left, right;
        float halfW;

        /// <summary>Close the curtains, load <paramref name="scene"/>, open them. <paramref name="onClosed"/> runs when the screen is covered.</summary>
        public static CurtainTransition Play(string scene, Sprite leftArt, Sprite rightArt, System.Action onClosed = null)
        {
            var go = new GameObject("Curtain Transition");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<CurtainTransition>();
            c.leftCurtain = leftArt;
            c.rightCurtain = rightArt;
            c.Build();
            c.StartCoroutine(c.Run(scene, onClosed));
            return c;
        }

        /// <summary>
        /// The final curtain: the same velvet swings shut over the stage. If a <paramref name="card"/>
        /// is given, the stage goes dark behind it and the curtains draw open again onto that card
        /// (e.g. "To Be Continued") hanging on its rope. After <paramref name="holdSeconds"/>, any key
        /// loads <paramref name="thenScene"/> (empty or not in Build Settings = stay).
        /// </summary>
        public static CurtainTransition Close(Sprite leftArt, Sprite rightArt, float holdSeconds = 3f, string thenScene = null,
            System.Action onClosed = null, Sprite card = null, Sprite backdrop = null, string[] credits = null)
        {
            var c = new GameObject("Final Curtain").AddComponent<CurtainTransition>();
            c.leftCurtain = leftArt;
            c.rightCurtain = rightArt;
            c.closeSeconds = 1.6f; // slower than the opening: the show is over
            c.backdrop = backdrop;
            c.credits = credits;
            c.Build();
            c.StartCoroutine(c.RunClose(holdSeconds, thenScene, onClosed, card));
            return c;
        }

        RectTransform cardRt;
        Sprite backdrop;
        string[] credits;
        RectTransform scroll;     // the card + the credits, rolling up inside the arch
        float cardBaseY = 60f, scrollEnd;
        RectTransform creditTitle, creditNames;

        [Tooltip("Where the game's name settles once the other credits fade (canvas px above the screen centre; " +
                 "just under the valance). It stays there to the end.")]
        public float titleRestY = 250f;
        [Tooltip("Seconds after the credits fade before Edmund walks on.")]
        public float edmundDelay = 2f;

        [Tooltip("Seconds on the card before the credits start rolling.")]
        public float creditsDelay = 3f;
        [Tooltip("Seconds for the one slide that brings all the credits in.")]
        public float creditsSlideSeconds = 1.8f;
        [Tooltip("Seconds the credits stay up, all at once, before they fade away.")]
        public float creditsHoldSeconds = 4f;
        [Tooltip("Shown once the credits have stopped (and the hold has passed): any key goes back to the menu.")]
        public string backPrompt = "Press any key to return to the main menu";

        [Header("After the credits: Edmund walks on (set by whoever closes the show; empty art = no Edmund)")]
        public PuppetRig.Art edmundArt;
        [Tooltip("What he says once he's stopped dead in the middle of the stage.")]
        public string edmundLine = "It was all you... wasn't it?";
        public string walkFace = "Happy", stopFace = "Surprised", lineFace = "Sad";
        [Tooltip("Walking speed (canvas px per second).")]
        public float edmundSpeed = 230f;
        [Tooltip("Seconds he stands frozen after stopping, before he speaks.")]
        public float edmundBeat = 1.4f;

        // The stage opening in UI_MenuBackdrop (1672 x 941), on the 1920 x 1080 canvas: inside the
        // arch and the valance, between the tied-back curtains.
        static readonly Vector2 OpeningCentre = new(0f, 10f), OpeningSize = new(1000f, 650f);

        IEnumerator RunClose(float holdSeconds, string thenScene, System.Action onClosed, Sprite card)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / closeSeconds)
            {
                SetOpen(1f - EaseInOut(t), Mathf.Sin(t * Mathf.PI) * 1.5f);
                yield return null;
            }
            SetOpen(0f);
            onClosed?.Invoke();

            if (card != null)
            {
                // Behind the shut curtains: a dark stage and the card hanging from the fly space.
                BuildCard(card);
                yield return new WaitForSecondsRealtime(pauseSeconds + 0.4f);
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / openSeconds)
                {
                    SetOpen(EaseInOut(t), Mathf.Sin(t * Mathf.PI) * 2.5f);
                    SwayCard();
                    yield return null;
                }
                SetOpen(1f);
            }

            if (scroll != null && credits != null && credits.Length > 0)
            {
                // A few seconds on "To Be Continued", then one slide: the card goes up and out and all the
                // credits arrive together. They hold for a glance, then fade away.
                for (float t = 0f; t < creditsDelay; t += Time.unscaledDeltaTime) { SwayCard(); yield return null; }
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / creditsSlideSeconds)
                {
                    scroll.anchoredPosition = new Vector2(0f, scrollEnd * EaseInOut(t));
                    SwayCard();
                    yield return null;
                }
                scroll.anchoredPosition = new Vector2(0f, scrollEnd);
                yield return new WaitForSecondsRealtime(creditsHoldSeconds);
                // The team and the names fade; the game's name rises a little and stays.
                var group = creditNames.GetComponent<CanvasGroup>();
                // Title's height on the canvas = the opening's top + the roll + its own place in the roll.
                float titleFrom = creditTitle.anchoredPosition.y;
                float titleCanvasY = OpeningCentre.y + OpeningSize.y * 0.5f + scroll.anchoredPosition.y + titleFrom;
                float titleTo = titleFrom + (titleRestY - titleCanvasY);
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.2f)
                {
                    group.alpha = 1f - Mathf.Clamp01(t / 0.7f);
                    creditTitle.anchoredPosition = new Vector2(0f, Mathf.Lerp(titleFrom, titleTo, EaseInOut(t)));
                    yield return null;
                }
                group.alpha = 0f;
                creditTitle.anchoredPosition = new Vector2(0f, titleTo);
                yield return new WaitForSecondsRealtime(edmundDelay);

                if (edmundArt != null && edmundArt.IsSet)
                    yield return EdmundWalksOn();
            }

            for (float t = 0f; t < holdSeconds; t += Time.unscaledDeltaTime) { SwayCard(); yield return null; }
            if (string.IsNullOrEmpty(thenScene) || !Application.CanStreamedLevelBeLoaded(thenScene))
            {
                while (true) { SwayCard(); yield return null; } // stay on it
            }
            // Then: how to get back, fading in and gently pulsing on the stage floor.
            var prompt = CreditLine(backPrompt, 44, new Color(0.97f, 0.9f, 0.78f));
            prompt.rectTransform.SetParent(transform, false);
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            prompt.rectTransform.anchoredPosition = new Vector2(0f, -405f);
            float shown = 0f;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            while (kb == null || !kb.anyKey.wasPressedThisFrame)
            {
                shown += Time.unscaledDeltaTime;
                var c = prompt.color;
                c.a = Mathf.Clamp01(shown / 0.8f) * (0.75f + 0.25f * Mathf.Sin(shown * 3f));
                prompt.color = c;
                SwayCard();
                yield return null;
                kb = UnityEngine.InputSystem.Keyboard.current;
            }
            SceneManager.LoadScene(thenScene);
        }

        // The credits fade from the opening, and Edmund walks on from behind the left curtain,
        // happy, hopping like the marionette he was... and stops dead in the middle of the stage.
        // A frozen beat, then he turns it on you.
        IEnumerator EdmundWalksOn()
        {
            const float FloorY = -405f;     // feet in the middle of the spotlight on the stage boards (UI_MenuBackdrop, 87% down)

            // He's clipped to the opening, so he steps out from behind the tied-back curtain.
            var stage = new GameObject("Edmund Stage", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            stage.SetParent(transform, false);
            stage.sizeDelta = new Vector2(OpeningSize.x, 1080f);
            stage.SetSiblingIndex(left.GetSiblingIndex()); // behind the curtain panels
            var ed = new StageEdmund(stage, edmundArt, 95f);
            ed.SetFace(walkFace);
            float x = -OpeningSize.x * 0.5f - 130f, phase = 0f;
            ed.root.anchoredPosition = new Vector2(x, FloorY);

            while (x < 0f)
            {
                float dt = Time.unscaledDeltaTime;
                x = Mathf.Min(0f, x + edmundSpeed * dt);
                phase += dt * Mathf.PI / 0.42f; // a step every 0.42 s
                ed.root.anchoredPosition = new Vector2(x, FloorY);
                ed.Pose(phase, 1f, 4f, Time.unscaledTime); // leaning into the walk
                yield return null;
            }

            // Dead stop: legs snap straight, the body pitches forward from the feet and rocks back.
            ed.SetFace(stopFace);
            for (float t = 0f; t < edmundBeat; t += Time.unscaledDeltaTime)
            {
                float lean = 12f * Mathf.Exp(-5f * t) * Mathf.Cos(t * 16f);
                ed.Pose(0f, 0f, lean, 0f); // frozen: no idle sway yet
                yield return null;
            }

            // Then he looks straight at you.
            ed.SetFace(lineFace);
            var bubble = BuildBubble(edmundLine, new Vector2(0f, FloorY + ed.Height + 20f), out var bubbleText);
            int n = edmundLine.Length;
            float shown = 0f, pop = 0f;
            while (shown < n || pop < 1f)
            {
                float dt = Time.unscaledDeltaTime;
                pop = Mathf.Min(1f, pop + dt / 0.28f);
                bubble.localScale = Vector3.one * EaseOutBack(pop);
                if (pop > 0.5f) shown = Mathf.Min(n, shown + dt * 22f); // characters per second
                int c = Mathf.FloorToInt(shown);
                // The rest of the line is there but clear, so the words don't shift as they appear.
                bubbleText.text = edmundLine.Substring(0, c) + "<color=#00000000>" + edmundLine.Substring(c) + "</color>";
                ed.Pose(0f, 0f, 0f, Time.unscaledTime);
                yield return null;
            }
            bubbleText.text = edmundLine;

            // He stays there, breathing, while the way back fades in.
            StartCoroutine(Idle(ed));
        }

        IEnumerator Idle(StageEdmund ed)
        {
            while (ed.root != null)
            {
                ed.Pose(0f, 0f, 0f, Time.unscaledTime);
                yield return null;
            }
        }

        // A paper speech bubble, its tail pointing down to the head below.
        RectTransform BuildBubble(string line, Vector2 tailTip, out Text text)
        {
            var rt = new GameObject("Edmund Bubble", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.SetSiblingIndex(left.GetSiblingIndex());
            rt.anchoredPosition = tailTip;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = Vector2.zero;
            rt.localScale = Vector3.zero;

            text = CreditLine(line, 38, InkArt.Ink);
            Destroy(text.GetComponent<Outline>());
            float w = text.preferredWidth + 56f, h = 74f, rise = 26f;

            var tail = new GameObject("Tail", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            tail.SetParent(rt, false);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0f);
            tail.sizeDelta = new Vector2(32f, 32f);
            tail.anchoredPosition = new Vector2(0f, rise);
            tail.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var timg = tail.GetComponent<Image>();
            timg.sprite = InkArt.Box(0.32f, 0.32f, InkArt.Cream, hatch: 0f, radius: 0.04f, ink: 0.04f);
            timg.raycastTarget = false;

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(rt, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(w, h);
            box.anchoredPosition = new Vector2(0f, rise + 8f);
            var bimg = box.GetComponent<Image>();
            bimg.sprite = InkArt.Box(w / 100f, h / 100f, InkArt.Cream, hatch: 0.12f, radius: 0.3f, ink: 0.06f);
            bimg.raycastTarget = false;

            text.rectTransform.SetParent(box, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(0f, 6f);
            text.rectTransform.offsetMax = Vector2.zero;
            return rt;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        void BuildCard(Sprite card)
        {
            if (backdrop != null) { BuildFramed(card); return; }
            var back = new GameObject("Dark Stage", typeof(RectTransform), typeof(Image));
            var brt = (RectTransform)back.transform;
            brt.SetParent(transform, false);
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var bimg = back.GetComponent<Image>();
            bimg.color = new Color(0.03f, 0.02f, 0.03f);
            // A warm spotlight on the card.
            var spot = new GameObject("Spotlight", typeof(RectTransform), typeof(Image));
            var srt = (RectTransform)spot.transform;
            srt.SetParent(brt, false);
            srt.sizeDelta = new Vector2(1500f, 1000f);
            srt.anchoredPosition = new Vector2(0f, 20f);
            var simg = spot.GetComponent<Image>();
            simg.sprite = InkArt.Glow();
            simg.color = new Color(InkArt.Brass.r, InkArt.Brass.g, InkArt.Brass.b, 0.3f);
            simg.raycastTarget = false;

            // The card's rope leaves the top of the drawing: hang it from the top of the screen.
            var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardRt = (RectTransform)go.transform;
            cardRt.SetParent(transform, false);
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 1f);
            cardRt.pivot = new Vector2(0.5f, 1f); // swings from the rope
            float w = 1300f;
            cardRt.sizeDelta = new Vector2(w, w * card.rect.height / card.rect.width);
            cardRt.anchoredPosition = new Vector2(0f, 60f);
            var img = go.GetComponent<Image>();
            img.sprite = card;
            img.preserveAspect = true;
            img.raycastTarget = false;
            // Both go behind the curtain panels.
            cardRt.SetAsFirstSibling();
            brt.SetAsFirstSibling();
        }

        // The theatre from the main menu (arched proscenium, red curtains tied back both sides); the card
        // hangs in its opening and the credits wait below it, all inside a mask so they roll up behind
        // the valance and vanish under the stage floor's edge.
        void BuildFramed(Sprite card)
        {
            // A dark fill for any screen wider or taller than the drawing...
            var dark = new GameObject("Dark", typeof(RectTransform), typeof(Image));
            var drt = (RectTransform)dark.transform;
            drt.SetParent(transform, false);
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = drt.offsetMax = Vector2.zero;
            dark.GetComponent<Image>().color = new Color(0.05f, 0.03f, 0.03f);
            // ...and the theatre at its drawn shape (the opening stays where the credits are).
            var back = new GameObject("Theatre", typeof(RectTransform), typeof(Image));
            var brt = (RectTransform)back.transform;
            brt.SetParent(transform, false);
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = backdrop.rect.width / backdrop.rect.height;
            brt.sizeDelta = new Vector2(1080f * aspect, 1080f);
            var bimg = back.GetComponent<Image>();
            bimg.sprite = backdrop;
            bimg.raycastTarget = false;

            var view = new GameObject("Opening", typeof(RectTransform), typeof(RectMask2D));
            var vrt = (RectTransform)view.transform;
            vrt.SetParent(transform, false);
            vrt.anchoredPosition = OpeningCentre;
            vrt.sizeDelta = OpeningSize;

            scroll = new GameObject("Roll", typeof(RectTransform)).GetComponent<RectTransform>();
            scroll.SetParent(vrt, false);
            scroll.anchorMin = scroll.anchorMax = new Vector2(0.5f, 1f);
            scroll.pivot = new Vector2(0.5f, 1f);
            scroll.sizeDelta = Vector2.zero;

            // The card hangs from above the valance (its rope runs up out of the opening).
            var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardRt = (RectTransform)go.transform;
            cardRt.SetParent(scroll, false);
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 1f);
            cardRt.pivot = new Vector2(0.5f, 1f);
            float w = OpeningSize.x * 0.92f, h = w * card.rect.height / card.rect.width;
            cardRt.sizeDelta = new Vector2(w, h);
            cardBaseY = 40f;
            cardRt.anchoredPosition = new Vector2(0f, cardBaseY);
            var img = go.GetComponent<Image>();
            img.sprite = card;
            img.preserveAspect = true;
            img.raycastTarget = false;

            // The credits, as one block that fits the opening at a glance (out of sight below the card
            // until the slide): the game's name, the team under it, then everyone's names side by side.
            float top = -(h - cardBaseY) - OpeningSize.y * 0.55f;
            var cream = new Color(0.97f, 0.9f, 0.78f);
            int names = credits == null ? 0 : Mathf.Max(0, credits.Length - 2);
            // The team and the names fade after their glance; the game's name stays up to the end.
            creditNames = new GameObject("Names", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            creditNames.SetParent(scroll, false);
            creditNames.anchorMin = creditNames.anchorMax = new Vector2(0.5f, 1f);
            creditNames.sizeDelta = Vector2.zero;
            for (int i = 0; credits != null && i < credits.Length; i++)
            {
                int size = i == 0 ? 110 : i == 1 ? 64 : 76;
                var line = CreditLine(credits[i], size, i == 0 ? InkArt.Brass : cream);
                line.rectTransform.SetParent(i == 0 ? scroll : creditNames, false);
                if (i == 0) creditTitle = line.rectTransform;
                if (i < 2) line.rectTransform.anchoredPosition = new Vector2(0f, top - i * 130f);
                else
                {
                    line.rectTransform.sizeDelta = new Vector2(300f, size * 1.6f);
                    line.rectTransform.anchoredPosition = new Vector2((i - 2 - (names - 1) * 0.5f) * 270f, top - 250f);
                }
            }
            // One slide: the card goes up and out, the block comes to rest in the middle of the opening.
            float blockCentre = top - (names > 0 ? 125f : credits != null && credits.Length > 1 ? 65f : 0f);
            scrollEnd = -blockCentre - OpeningSize.y * 0.5f;

            // All of it behind the curtain panels.
            vrt.SetAsFirstSibling();
            brt.SetAsFirstSibling();
            drt.SetAsFirstSibling();
        }

        static Text CreditLine(string text, int size, Color color)
        {
            var t = new GameObject("Credit " + text, typeof(RectTransform)).AddComponent<Text>();
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            t.rectTransform.sizeDelta = new Vector2(1000f, size * 1.6f);
            t.font = Puppet.Prototype.GameFont.Font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(InkArt.Ink.r, InkArt.Ink.g, InkArt.Ink.b, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        void SwayCard()
        {
            if (cardRt == null) return;
            float now = Time.unscaledTime;
            cardRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.9f) * 1.5f);
            cardRt.anchoredPosition = new Vector2(0f, cardBaseY + Mathf.Sin(now * 1.3f) * 6f);
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // above the menu, the day card and the HUD
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>(); // swallows clicks while the curtains move

            // Each panel is a little over half the screen wide so they overlap in the middle,
            // and a little taller than the screen so the swing never shows a gap.
            halfW = 1920f * 0.5f;
            // No right-hand art = the left one mirrored.
            var leftArt = leftCurtain != null ? leftCurtain : MakeVelvet();
            left = Panel("Left Curtain", leftArt, 0f, false);
            right = Panel("Right Curtain", rightCurtain != null ? rightCurtain : leftArt, 1f, rightCurtain == null);
            SetOpen(1f);
        }

        RectTransform Panel(string name, Sprite sprite, float side, bool mirror)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(side, 0.5f);
            // Pivot on the outer edge (a mirrored panel's outer edge is its local left).
            rt.pivot = new Vector2(mirror ? 1f - side : side, 0.5f);
            rt.sizeDelta = new Vector2(halfW + 60f, 1080f * 1.1f);
            if (mirror) rt.localScale = new Vector3(-1f, 1f, 1f);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            return rt;
        }

        IEnumerator Run(string scene, System.Action onClosed)
        {
            // Swing shut: ease in, so they meet with a soft thump.
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / closeSeconds)
            {
                SetOpen(1f - EaseInOut(t));
                yield return null;
            }
            SetOpen(0f);
            onClosed?.Invoke();

            // Day 1's card waits behind the curtains and holds its full time after they open.
            DayCard.OpeningHold = pauseSeconds + openSeconds;
            var load = SceneManager.LoadSceneAsync(scene);
            while (load != null && !load.isDone) yield return null;
            yield return null; // let the first frame's hitches pass behind the curtains
            yield return new WaitForSecondsRealtime(pauseSeconds);

            // Draw open, with a little sway as the velvet settles.
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / openSeconds)
            {
                SetOpen(EaseInOut(t), Mathf.Sin(t * Mathf.PI) * 2.5f);
                yield return null;
            }
            SetOpen(1f);
            Destroy(gameObject);
        }

        /// <summary>0 = shut (meeting in the middle), 1 = drawn fully off screen.</summary>
        void SetOpen(float open, float swayDeg = 0f)
        {
            // The canvas can be wider than 1920 (wide screens): panels and their travel follow it.
            var crt = (RectTransform)transform;
            if (crt.rect.width > 1f && Mathf.Abs(crt.rect.width * 0.5f - halfW) > 1f)
            {
                halfW = crt.rect.width * 0.5f;
                left.sizeDelta = right.sizeDelta = new Vector2(halfW + 60f, Mathf.Max(crt.rect.height, 1080f) * 1.1f);
            }
            float x = Mathf.Lerp(0f, halfW + 80f, open);
            left.anchoredPosition = new Vector2(-x, 0f);
            right.anchoredPosition = new Vector2(x, 0f);
            left.localRotation = Quaternion.Euler(0f, 0f, -swayDeg);
            right.localRotation = Quaternion.Euler(0f, 0f, swayDeg);
        }

        static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Placeholder left panel: rust-red velvet folds, cross-hatched in the creases,
        /// an ink edge and a brass fringe along the bottom.</summary>
        static Sprite MakeVelvet()
        {
            const int w = 512, h = 600;
            var px = new Color32[w * h];
            Color ink = InkArt.Ink, brass = InkArt.Brass;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Folds: vertical waves, gathered a little tighter toward the top.
                float u = x / (float)w;
                float gather = 1f + 0.35f * (y / (float)h);
                float fold = Mathf.Sin(u * Mathf.PI * 2f * 7f * gather + Mathf.PerlinNoise(u * 3f, y * 0.004f) * 2f);
                float shade = 0.5f + 0.5f * fold;                       // 0 = deep crease, 1 = lit ridge
                Color c = Color.Lerp(Velvet * 0.55f, Velvet * 1.15f, shade);
                c.a = 1f;
                // Hatching in the creases (two directions where it's darkest).
                if (shade < 0.38f && ((x + y) % 7) < 1) c = Color.Lerp(c, ink, 0.6f);
                if (shade < 0.18f && ((x - y + 1000) % 7) < 1) c = Color.Lerp(c, ink, 0.6f);
                // Crease lines.
                if (Mathf.Abs(fold + 0.92f) < 0.05f) c = Color.Lerp(c, ink, 0.7f);
                // Brass fringe at the bottom, ink line above it.
                if (y < 26) c = ((x / 6) % 2 == 0) ? brass : Color.Lerp(brass, ink, 0.35f);
                else if (y < 32) c = ink;
                // Ink edge on the inner (right) side, where the two curtains meet.
                if (x > w - 7) c = ink;
                // Paper grain.
                float g = (Mathf.PerlinNoise(x * 0.25f, y * 0.25f) - 0.5f) * 0.05f;
                px[y * w + x] = new Color(c.r + g, c.g + g, c.b + g, 1f);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}

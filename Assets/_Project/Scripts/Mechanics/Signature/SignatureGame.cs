using System;
using System.Collections.Generic;
using Puppet.Apartment;
using PuppetGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// Signature: trace a path of keys like a pen stroke. Press the next key while still holding
    /// the last one (roll the fingers); the pen must never lift. Letting go of every key, or
    /// pressing a key off the path, blots the ink and the stroke starts over at once.
    /// The ink is drawn on the keyboard and, at the same time, on the document above it, so the
    /// shape of the path IS the signature. Guide off = forge it from memory (only the first key shows).
    /// </summary>
    public class SignatureGame : MonoBehaviour
    {
        public VirtualKeyboard keyboard;
        public RectTransform canvasRoot;

        [Header("Look")]
        public float inkWidth = 14f;
        public Vector2 paperPos = new(-420f, 230f);
        public Vector2 paperSize = new(560f, 300f);

        public bool Running { get; private set; }
        public event Action Signed;
        public event Action Blotted;

        static readonly Color Ink = new(0.12f, 0.1f, 0.18f);
        static readonly Color Guide = new(0.16f, 0.11f, 0.09f, 0.6f);
        static readonly Color PaperColor = new(0.96f, 0.92f, 0.82f);

        Key[] path = Array.Empty<Key>();
        bool showGuide;
        int next;            // index of the key to press next (0 = not started)
        int blots, hintAfterBlots;
        float blotTime = -1f, show, doneTime = -1f, pulse;

        RectTransform kbOverlay, guideRoot, inkRoot, paper, paperInk, ring, nib, blot, paperBlot, letGoRing;
        Text letGoText;
        float letGoAlpha;
        [Tooltip("Shown over the oldest key while three keys of the stroke are held: a pen only needs two (and many keyboards can't read a 4th key while 3 are down).")]
        public string letGoHint = "let go";
        readonly Dictionary<Key, Vector2> keyPos = new();
        readonly HashSet<Key> heldLast = new();
        readonly List<Key> pressedNow = new();
        float liftedFor;
        [Tooltip("Seconds with no key held before the pen counts as lifted (forgives keyboard ghosting).")]
        public float liftGrace = 0.15f;
        Rect pathBounds;
        AudioSource sfx;
        AudioClip scratch, splat, flourish;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            scratch = ProceduralAudio.Blip(700f, 0.18f, 0.05f);
            splat = ProceduralAudio.Pop(0.8f);
            flourish = ProceduralAudio.Arpeggio(660f, 0.3f);
            BuildPaper();
        }

        /// <summary>Start one signature. guide = the whole route is dotted on the keys.
        /// hintAfter = without the guide, this many blots bring the route back as a hint (0 = never).</summary>
        public void Begin(Key[] route, bool guide, int hintAfter = 0)
        {
            path = route;
            showGuide = guide;
            hintAfterBlots = hintAfter;
            blots = 0;
            Running = true;
            doneTime = -1f;
            heldLast.Clear();
            var kb = Keyboard.current;
            if (kb != null) foreach (var k in KeyLayout.AllKeys) if (kb[k].isPressed) heldLast.Add(k); // keys already down don't count
            EnsureOverlay();
            CacheKeys();
            BuildGuide();
            ResetStroke();
        }

        /// <summary>Dev cheat: the paper counts as signed.</summary>
        public bool DevWin()
        {
            if (!Running) return false;
            End();
            Signed?.Invoke();
            return true;
        }

        /// <summary>Dev cheat: a clean paper, the same route.</summary>
        public bool DevRestart()
        {
            if (!Running) return false;
            Begin(path, showGuide, hintAfterBlots);
            return true;
        }

        public void End()
        {
            Running = false;
            if (kbOverlay != null) kbOverlay.gameObject.SetActive(false);
        }

        void ResetStroke()
        {
            next = 0;
            liftedFor = 0f;
            Clear(inkRoot);
            Clear(paperInk);
            blot.gameObject.SetActive(false);
            paperBlot.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            show = Mathf.MoveTowards(show, Running ? 1f : 0f, dt / 0.25f);
            if (paper != null)
            {
                paper.gameObject.SetActive(show > 0f);
                paper.anchoredPosition = paperPos + new Vector2(0f, (1f - Mathf.SmoothStep(0f, 1f, show)) * 500f);
            }
            if (!Running || kbOverlay == null) return;

            // Keep the overlay on the keyboard (it slides up with it).
            kbOverlay.SetAsLastSibling();
            pulse += dt;

            // Newly pressed letters (own edge tracking: robust to several input updates per frame).
            var kb = Keyboard.current;
            pressedNow.Clear();
            if (kb != null)
                foreach (var k in KeyLayout.AllKeys)
                {
                    bool down = kb[k].isPressed;
                    if (down && !heldLast.Contains(k)) pressedNow.Add(k);
                    if (down) heldLast.Add(k); else heldLast.Remove(k);
                }

            if (doneTime >= 0f)
            {
                if (Time.time - doneTime > 0.45f) { Running = false; kbOverlay.gameObject.SetActive(false); Signed?.Invoke(); }
                return;
            }
            if (blotTime >= 0f)
            {
                // Short beat on the blot, then a fresh stroke (instant retry).
                if (Time.time - blotTime > 0.4f) { blotTime = -1f; ResetStroke(); }
                UpdateMarkers();
                return;
            }

            if (kb == null) return;
            foreach (var k in pressedNow)
            {
                if (next < path.Length && k == path[next])
                {
                    if (next > 0) AddSegment(path[next - 1], path[next]);
                    else AddDot(path[0]);
                    next++;
                    sfx.pitch = 0.9f + 0.5f * next / Mathf.Max(1, path.Length);
                    sfx.PlayOneShot(scratch);
                    if (next == path.Length)
                    {
                        doneTime = Time.time;
                        sfx.pitch = 1f;
                        sfx.PlayOneShot(flourish);
                        return;
                    }
                }
                else if (next > 0 && Array.IndexOf(path, k, 0, next) < 0) { Blot(); return; } // off the path
            }

            // The pen lifted: nothing held any more.
            // (A short grace first: a keyboard that ghosts may report the next key only once the
            // previous one is lifted, leaving a frame or two with nothing held.)
            if (next > 0 && heldLast.Count == 0) liftedFor += Time.deltaTime; else liftedFor = 0f;
            if (liftedFor > liftGrace) { liftedFor = 0f; Blot(); return; }
            UpdateMarkers();
        }

        void Blot()
        {
            blotTime = Time.time;
            sfx.pitch = 1f;
            sfx.PlayOneShot(splat);
            ScreenShake.Add(0.25f);
            var at = keyPos[path[Mathf.Clamp(next - 1, 0, path.Length - 1)]];
            blot.localPosition = at;
            blot.gameObject.SetActive(true);
            paperBlot.anchoredPosition = ToPaper(at);
            paperBlot.gameObject.SetActive(true);
            blots++;
            if (!showGuide && hintAfterBlots > 0 && blots >= hintAfterBlots)
            {
                showGuide = true; // stuck: the route fades back in
                BuildGuide();
            }
            Blotted?.Invoke();
        }

        void UpdateMarkers()
        {
            // Ring on the key to press next: always on the first key; the rest only with the guide.
            bool ringOn = blotTime < 0f && next < path.Length && (showGuide || next == 0);
            ring.gameObject.SetActive(ringOn);
            if (ringOn)
            {
                ring.localPosition = keyPos[path[next]];
                ring.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(pulse * 8f));
            }
            nib.gameObject.SetActive(next > 0 && blotTime < 0f);
            if (next > 0) nib.localPosition = keyPos[path[next - 1]];

            // Holding an old key (two or more behind the pen): ask to let go of it. Rolling only
            // needs the last two keys, and a 4th key often doesn't register with 3 held (ghosting).
            int old = -1;
            if (blotTime < 0f)
                for (int i = 0; i <= next - 3; i++)
                    if (heldLast.Contains(path[i])) { old = i; break; }
            letGoAlpha = Mathf.MoveTowards(letGoAlpha, old >= 0 ? 1f : 0f, Time.deltaTime / (old >= 0 ? 0.15f : 0.2f));
            letGoRing.gameObject.SetActive(letGoAlpha > 0f);
            letGoText.gameObject.SetActive(letGoAlpha > 0f);
            if (old >= 0)
            {
                letGoRing.localPosition = keyPos[path[old]];
                letGoText.rectTransform.localPosition = keyPos[path[old]] + new Vector2(0f, 75f + Mathf.Sin(pulse * 2.4f) * 5f);
            }
            if (letGoAlpha > 0f)
            {
                letGoRing.GetComponent<Image>().color = new Color(0.86f, 0.24f, 0.2f, 0.9f * letGoAlpha);
                letGoRing.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(pulse * 10f));
                letGoText.color = new Color(0.97f, 0.9f, 0.78f, letGoAlpha);
                letGoText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(pulse * 1.7f) * 3f);
                letGoText.transform.SetAsLastSibling();
            }
        }

        // ---------- drawing ----------

        void AddSegment(Key a, Key b)
        {
            Line(inkRoot, keyPos[a], keyPos[b], inkWidth, Ink);
            Dot(inkRoot, keyPos[b], inkWidth, Ink);
            Line(paperInk, ToPaper(keyPos[a]), ToPaper(keyPos[b]), 7f, Ink);
            Dot(paperInk, ToPaper(keyPos[b]), 7f, Ink);
        }

        void AddDot(Key a)
        {
            Dot(inkRoot, keyPos[a], inkWidth, Ink);
            Dot(paperInk, ToPaper(keyPos[a]), 7f, Ink);
        }

        void BuildGuide()
        {
            Clear(guideRoot);
            guideRoot.gameObject.SetActive(showGuide);
            if (!showGuide) return;
            for (int i = 0; i < path.Length; i++)
            {
                Dot(guideRoot, keyPos[path[i]], 24f, Guide);
                if (i == 0) continue;
                // Dotted line between the keys.
                Vector2 a = keyPos[path[i - 1]], b = keyPos[path[i]];
                for (float t = 0.25f; t < 0.8f; t += 0.25f) Dot(guideRoot, Vector2.Lerp(a, b, t), 11f, Guide);
            }
        }

        // Path bounds on the keyboard -> the signature box on the paper.
        Vector2 ToPaper(Vector2 kbPoint)
        {
            var box = new Rect(-paperSize.x * 0.38f, -paperSize.y * 0.34f, paperSize.x * 0.76f, paperSize.y * 0.42f); // under the typed lines, on the line
            float s = Mathf.Min(box.width / Mathf.Max(1f, pathBounds.width), box.height / Mathf.Max(1f, pathBounds.height));
            var c = pathBounds.center;
            return box.center + (kbPoint - c) * s;
        }

        static void Line(Transform parent, Vector2 a, Vector2 b, float w, Color c)
        {
            var img = NewImage("Ink", parent, c);
            var d = b - a;
            img.rectTransform.sizeDelta = new Vector2(d.magnitude, w);
            img.rectTransform.localPosition = (a + b) * 0.5f;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        static Sprite circle;

        static void Dot(Transform parent, Vector2 p, float size, Color c)
        {
            var img = NewImage("Dot", parent, c);
            img.sprite = Circle();
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.localPosition = p;
        }

        static Sprite Circle()
        {
            if (circle != null) return circle;
            const int n = 64;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n * 0.5f - d) * 255));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return circle;
        }

        static Image NewImage(string name, Transform parent, Color c)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static RectTransform NewRoot(string name, Transform parent)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.localPosition = Vector3.zero;
            r.sizeDelta = Vector2.zero;
            return r;
        }

        static void Clear(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        void EnsureOverlay()
        {
            if (kbOverlay == null)
            {
                kbOverlay = NewRoot("Signature Overlay", keyboard.transform);
                guideRoot = NewRoot("Guide", kbOverlay);
                inkRoot = NewRoot("Ink", kbOverlay);
                ring = NewImage("NextKey", kbOverlay, new Color(0.98f, 0.82f, 0.35f, 0.9f)).rectTransform;
                ring.GetComponent<Image>().sprite = RingSprite();
                ring.sizeDelta = new Vector2(110f, 110f);
                letGoRing = NewImage("LetGo", kbOverlay, new Color(0.86f, 0.24f, 0.2f, 0.9f)).rectTransform;
                letGoRing.GetComponent<Image>().sprite = RingSprite();
                letGoRing.sizeDelta = new Vector2(104f, 104f);
                letGoRing.gameObject.SetActive(false);
                letGoText = new GameObject("LetGoHint", typeof(RectTransform)).AddComponent<Text>();
                letGoText.rectTransform.SetParent(kbOverlay, false);
                letGoText.rectTransform.sizeDelta = new Vector2(240f, 40f);
                letGoText.font = Resources.Load<Font>("Fonts/PirataOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                letGoText.fontSize = 30;
                letGoText.alignment = TextAnchor.MiddleCenter;
                letGoText.horizontalOverflow = HorizontalWrapMode.Overflow;
                letGoText.raycastTarget = false;
                letGoText.text = letGoHint;
                var o = letGoText.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.16f, 0.11f, 0.09f, 0.9f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
                letGoText.gameObject.SetActive(false);
                nib = NewImage("Nib", kbOverlay, Ink).rectTransform;
                nib.GetComponent<Image>().sprite = Circle();
                nib.sizeDelta = new Vector2(26f, 26f);
                blot = NewImage("Blot", kbOverlay, Ink).rectTransform;
                blot.GetComponent<Image>().sprite = InkArt.Blob(0.9f, 0.75f, Ink, 0f);
                blot.sizeDelta = new Vector2(90f, 75f);
            }
            kbOverlay.gameObject.SetActive(true);
        }

        void CacheKeys()
        {
            keyPos.Clear();
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var k in path)
            {
                var v = keyboard.GetView(k);
                if (v == null) continue;
                // Key centre in the overlay's space (the overlay sits at the keyboard's pivot).
                Vector2 p = kbOverlay.InverseTransformPoint(((RectTransform)v.transform).TransformPoint(((RectTransform)v.transform).rect.center));
                keyPos[k] = p;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            pathBounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        void BuildPaper()
        {
            paper = NewImage("Document", canvasRoot, new Color(0.16f, 0.11f, 0.09f)).rectTransform;
            paper.sizeDelta = paperSize + new Vector2(8f, 8f);
            var sheet = NewImage("Sheet", paper, PaperColor).rectTransform;
            sheet.sizeDelta = paperSize;
            // Typed lines (grey bars) and the signature line.
            for (int i = 0; i < 3; i++)
            {
                var l = NewImage("Typed", paper, new Color(0.55f, 0.5f, 0.45f)).rectTransform;
                l.sizeDelta = new Vector2(paperSize.x * (i == 2 ? 0.5f : 0.8f), 8f);
                l.localPosition = new Vector2(i == 2 ? -paperSize.x * 0.15f : 0f, paperSize.y * 0.36f - i * 24f);
            }
            var sigLine = NewImage("SignHere", paper, new Color(0.3f, 0.25f, 0.22f)).rectTransform;
            sigLine.sizeDelta = new Vector2(paperSize.x * 0.8f, 3f);
            sigLine.localPosition = new Vector2(0f, -paperSize.y * 0.36f);
            paperInk = NewRoot("PaperInk", paper);
            paperBlot = NewImage("PaperBlot", paper, Ink).rectTransform;
            paperBlot.GetComponent<Image>().sprite = InkArt.Blob(0.6f, 0.5f, Ink, 0f);
            paperBlot.sizeDelta = new Vector2(60f, 50f);
            paperBlot.gameObject.SetActive(false);
            paper.gameObject.SetActive(false);
        }

        static Sprite ringSprite;

        static Sprite RingSprite()
        {
            if (ringSprite != null) return ringSprite;
            const int n = 96;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                float a = Mathf.Clamp01(n * 0.5f - 1f - d) * Mathf.Clamp01(d - (n * 0.5f - 9f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return ringSprite;
        }
    }
}

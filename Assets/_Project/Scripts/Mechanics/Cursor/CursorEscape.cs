using System;
using System.Collections;
using System.Collections.Generic;
using Puppet.Apartment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// The runaway cursor (Deniz's minigame), ported from feature/Deniz
    /// Assets/_Game/Scripts/Story/Minigames/CursorMinigame.cs onto the stage: same phases and
    /// numbers, our UI instead of StoryUI/TMP, English text. Their file stays the original.
    ///  1. Move the fake cursor (mouse) toward the file: "YOU ARE NOT GRIMSBY!" throws it back.
    ///  2. Blocks fall from the top; a hit sends the cursor back to the start. Every few seconds
    ///     the hand meddles (drags, shakes, reverses or weighs down the cursor).
    ///     A firewall maze winds up to the file: its walls are solid (the cursor slides along them),
    ///     and a falling block sends the cursor back to the start of its corridor, not the bottom.
    ///  3. Reach the file and click it: it opens. (Here it holds Grimsby's signature.) The file stays
    ///     locked (decrypting) until <see cref="minSeconds"/> have passed, so it always takes a while.
    /// Esc gives up (nothing lost, try again later). Tab skips (testing), like theirs.
    /// </summary>
    public class CursorEscape : MonoBehaviour
    {
        public RectTransform canvasRoot;
        [Tooltip("Their desktop art (MG_Desktop, 1672x941). Empty = a plain blue desktop with a folder.")]
        public Sprite desktopBackground;
        public PuppeteerHand hand;
        public float cursorSensitivity = 1f; // StoryTuning.CursorSensitivity
        [Tooltip("The file can't be opened before this many seconds of the block phase (it's decrypting).")]
        public float minSeconds = 30f;
        [Tooltip("Firewall maze between the start and the file.")]
        public bool maze = true;

        public bool Running { get; private set; }
        public event Action Won;

        class Block { public RectTransform Rt; public Vector2 Size; public float Speed; }
        enum Meddle { None, Drift, Jitter, Reverse, Heavy }

        static readonly Vector2 Start = new(0f, -360f);
        static readonly Vector2 Bounds = new(780f, 430f);
        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);

        /// <summary>A pixel in the desktop art (1672x941) -> screen coordinates (the art fills 1920x1080).</summary>
        static Vector2 ArtPx(float px, float py) => new((px / 1672f - 0.5f) * 1920f, (0.5f - py / 941f) * 1080f);

        RectTransform root, area;

        // ---------- the firewall maze ----------
        const float WallT = 28f;
        static Rect H(float y, float x0, float x1) => new(x0, y - WallT * 0.5f, x1 - x0, WallT);
        static Rect V(float x, float y0, float y1) => new(x - WallT * 0.5f, y0, WallT, y1 - y0);
        // Four rows with gaps on alternate ends (a serpentine up the screen), and stubs in every
        // corridor that leave only a narrow slot (~46-65 px) to weave through.
        static readonly Rect[] MazeWalls =
        {
            H(-250f, -780f, 560f), H(-120f, -560f, 780f), H(10f, -780f, 560f), H(140f, -560f, 780f),
            V(300f, -430f, -316f),                         // corridor 1 (start -> right gap)
            V(250f, -236f, -180f), V(-250f, -190f, -134f), // corridor 2 (right -> left)
            V(-200f, -106f, -50f), V(250f, -60f, -4f),     // corridor 3 (left -> right)
            V(200f, 24f, 80f), V(-250f, 70f, 126f),        // corridor 4 (right -> left)
            V(-400f, 154f, 365f), V(-200f, 230f, 430f),    // the last stretch to the file
        };
        static readonly float[] RowY = { -250f, -120f, 10f, 140f };
        // Where a hit puts the cursor back: the start of the corridor it was in.
        static readonly Vector2[] Checkpoints = { new(0f, -360f), new(670f, -185f), new(-670f, -55f), new(670f, 75f), new(-670f, 200f) };
        Rect[] walls = Array.Empty<Rect>();

        bool Blocked(Vector2 p)
        {
            foreach (var w in walls)
                if (p.x > w.xMin - 4f && p.x < w.xMax + 4f && p.y > w.yMin - 4f && p.y < w.yMax + 4f) return true;
            return false;
        }

        // Solid walls: move in small steps, each axis on its own, so the cursor slides along a wall
        // and a fast flick can't tunnel through one.
        Vector2 MoveSolid(Vector2 pos, Vector2 d)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / 8f));
            var step = d / steps;
            for (int i = 0; i < steps; i++)
            {
                var nx = Move(pos, new Vector2(step.x, 0f));
                if (!Blocked(nx)) pos = nx;
                var ny = Move(pos, new Vector2(0f, step.y));
                if (!Blocked(ny)) pos = ny;
            }
            return pos;
        }

        Vector2 Checkpoint(Vector2 p)
        {
            if (walls.Length == 0) return Start;
            int row = 0;
            foreach (float y in RowY) if (p.y > y) row++;
            return Checkpoints[Mathf.Clamp(row, 0, Checkpoints.Length - 1)];
        }

        void BuildMaze()
        {
            walls = maze ? MazeWalls : Array.Empty<Rect>();
            foreach (var w in walls)
            {
                var edge = Img(area, "Firewall", new Color(1f, 0.45f, 0.15f), w.size + new Vector2(6f, 6f), w.center);
                Img(edge.transform, "Core", new Color(0.32f, 0.07f, 0.06f), w.size, Vector2.zero);
                if (w.width > 600f) Txt(edge.transform, "FIREWALL", 16, new Color(1f, 0.7f, 0.5f), w.size, Vector2.zero);
            }
        }
        Font font;
        bool cancel;
        AudioSource sfx;
        AudioClip alarm, deny, error, win;

        void Awake()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            alarm = ProceduralAudio.Blip(880f, 0.3f, 0.12f);
            deny = ProceduralAudio.Blip(220f, 0.3f, 0.2f);
            error = ProceduralAudio.Blip(140f, 0.35f, 0.25f);
            win = ProceduralAudio.Arpeggio(660f, 0.35f);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Start. <paramref name="secret"/> = the keys of the route drawn in the opened file.</summary>
        public void Begin(Key[] secret)
        {
            if (Running) return;
            cancel = false;
            StartCoroutine(Run(secret));
        }

        /// <summary>Walk away (Esc): close the screen, nothing won.</summary>
        public void Cancel() => cancel = true;

        IEnumerator Run(Key[] secret)
        {
            Running = true;
            BuildScreen();
            bool art = desktopBackground != null;
            Vector2 filePos = art ? ArtPx(830, 195) : new Vector2(0f, 330f);

            if (art)
            {
                // Cover the cursor painted in the art (no two cursors on screen).
                Img(area, "HidePaintedCursor", new Color(0.096f, 0.19f, 0.447f), new Vector2(72, 108), ArtPx(892, 255));
            }
            else
            {
                var folderBox = Img(area, "File", new Color(1f, 0.85f, 0.35f), new Vector2(100, 76), filePos);
                Img(folderBox.transform, "Tab", new Color(0.95f, 0.75f, 0.25f), new Vector2(44, 14), new Vector2(-28, 44));
            }
            var folder = Img(area, "FileGlow", new Color(1f, 0.95f, 0.6f, 0f), new Vector2(150, 130), filePos);
            Txt(area, "SECRET.txt", 24, Color.white, new Vector2(200, 30), filePos + new Vector2(0, -75));
            var fileRect = new Rect(filePos - new Vector2(75, 70), new Vector2(150, 140));

            var warn = Txt(area, "", 64, new Color(1f, 0.2f, 0.15f), new Vector2(1500, 100), new Vector2(0, 60));
            warn.fontStyle = FontStyle.Bold;
            var meddleText = Txt(area, "", 32, new Color(1f, 0.7f, 0.65f), new Vector2(900, 40), new Vector2(0, -400));
            var redFlash = Img(root, "RedFlash", new Color(1f, 0f, 0f, 0f), Vector2.zero, Vector2.zero);
            Stretch(redFlash.rectTransform);

            var cursor = new GameObject("Cursor", typeof(RectTransform)).GetComponent<RectTransform>();
            cursor.SetParent(area, false);
            cursor.anchoredPosition = Start;
            // A real pointer arrow (tip = the hot spot at the cursor's position).
            var arrow = Img(cursor, "Arrow", Color.white, new Vector2(30, 46), Vector2.zero);
            arrow.sprite = PointerSprite();
            arrow.rectTransform.pivot = new Vector2(0f, 1f);
            arrow.rectTransform.anchoredPosition = Vector2.zero;

            // Start the fake cursor where the real one was, then take the real one away: the hand
            // moves the fake one around (drags, flips, weighs it down), so the system cursor must
            // never show at the same time.
            Vector2 pos = RealCursorInArea();
            cursor.anchoredPosition = pos;
            HideSystemCursor();
            bool won = false;

            // Phase 1: getting close to the file sets off the warning.
            while (true)
            {
                if (cancel) { Close(); yield break; }
                if (Skip) { won = true; break; }
                pos = Move(pos, MouseDelta * cursorSensitivity);
                cursor.anchoredPosition = pos;
                if ((pos - filePos).magnitude < 260f) break;
                yield return null;
            }
            if (!won)
            {
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    bool on = ((int)(t / 0.15f)) % 2 == 0;
                    if (on && warn.text == "") sfx.PlayOneShot(alarm);
                    warn.text = on ? "YOU ARE NOT GRIMSBY!" : "";
                    redFlash.color = new Color(1f, 0f, 0f, on ? 0.25f : 0f);
                    pos = Vector2.Lerp(pos, Start, 1f - Mathf.Exp(-4f * Time.deltaTime));
                    cursor.anchoredPosition = pos;
                    yield return null;
                }
                warn.text = "";
                redFlash.color = Color.clear;
                pos = Start;
                cursor.anchoredPosition = pos;
                // Edmund's line (their ui.Say), as a caption on the screen.
                var say = Txt(area, "Edmund: I need that file.", 34, Cream, new Vector2(1200, 50), new Vector2(0, -300));
                yield return new WaitForSeconds(1.4f);
                Destroy(say.gameObject);
                warn.fontSize = 30;
                warn.rectTransform.anchoredPosition = new Vector2(0, 200);
            }

            // Phase 2: the maze, falling blocks, and the hand meddles. The file decrypts meanwhile.
            BuildMaze();
            pos = Start;
            cursor.anchoredPosition = pos;
            cursor.SetAsLastSibling(); // over the maze
            var lockText = Txt(area, "", 22, new Color(1f, 0.85f, 0.4f), new Vector2(300, 30), filePos + new Vector2(0, 92));
            var lockBack = Img(area, "LockBar", new Color(0f, 0f, 0f, 0.6f), new Vector2(164, 14), filePos + new Vector2(0, 70));
            var lockFill = Img(lockBack.transform, "Fill", new Color(1f, 0.8f, 0.3f), new Vector2(0f, 10f), Vector2.zero);
            lockFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            lockFill.rectTransform.anchoredPosition = new Vector2(-80f, 0f);
            float lockedFlash = 0f;
            var blocks = new List<Block>();
            float spawnT = 0.3f, time = 0f, invuln = 0.8f, meddleT = 3.5f, meddleLeft = 0f, flashT = 0f;
            Meddle meddle = Meddle.None;
            Vector2 drift = Vector2.zero;

            while (!won)
            {
                float dt = Time.deltaTime;
                time += dt;
                if (cancel) { Close(); yield break; }
                if (Skip) { won = true; break; }

                meddleT -= dt;
                if (meddleT <= 0f && meddle == Meddle.None)
                {
                    meddle = (Meddle)UnityEngine.Random.Range(1, 5);
                    meddleLeft = 1.6f;
                    drift = UnityEngine.Random.insideUnitCircle.normalized * 300f;
                    drift.y = -Mathf.Abs(drift.y);
                    meddleText.text = meddle == Meddle.Drift ? "The hand drags the cursor!" :
                        meddle == Meddle.Jitter ? "The hand trembles!" :
                        meddle == Meddle.Reverse ? "The hand flips the controls!" : "The hand weighs the cursor down!";
                    sfx.PlayOneShot(deny, 0.5f);
                    hand?.Jerk();
                }
                if (meddle != Meddle.None && (meddleLeft -= dt) <= 0f)
                {
                    meddle = Meddle.None;
                    meddleText.text = "";
                    meddleT = UnityEngine.Random.Range(3.5f, 6f);
                }

                Vector2 d = MouseDelta * cursorSensitivity;
                switch (meddle)
                {
                    case Meddle.Drift: d += drift * dt; break;
                    case Meddle.Jitter: d += UnityEngine.Random.insideUnitCircle * 9f; break;
                    case Meddle.Reverse: d = -d; break;
                    case Meddle.Heavy: d *= 0.35f; break;
                }
                pos = MoveSolid(pos, d);
                cursor.anchoredPosition = pos;
                invuln -= dt;
                arrow.enabled = invuln <= 0f || ((int)(invuln / 0.08f)) % 2 == 0;

                if ((spawnT -= dt) <= 0f)
                {
                    float diff = Mathf.Clamp01(time / 40f);
                    spawnT = Mathf.Lerp(0.6f, 0.32f, diff) * UnityEngine.Random.Range(0.8f, 1.2f);
                    var size = new Vector2(UnityEngine.Random.Range(140f, 380f), UnityEngine.Random.Range(36f, 56f));
                    var img = Img(area, "Block", new Color(0.85f, 0.15f, 0.15f), size, new Vector2(UnityEngine.Random.Range(-720f, 720f), 500f));
                    Txt(img.transform, "NO ACCESS", 20, Color.white, size, Vector2.zero);
                    blocks.Add(new Block { Rt = img.rectTransform, Size = size, Speed = UnityEngine.Random.Range(220f, 420f) * (1f + diff * 0.5f) });
                    cursor.SetAsLastSibling();
                }

                bool hit = false;
                for (int i = blocks.Count - 1; i >= 0; i--)
                {
                    var b = blocks[i];
                    b.Rt.anchoredPosition += Vector2.down * b.Speed * dt;
                    if (invuln <= 0f && new Rect(b.Rt.anchoredPosition - b.Size / 2f, b.Size).Contains(pos)) hit = true;
                    if (b.Rt.anchoredPosition.y < -520f) { Destroy(b.Rt.gameObject); blocks.RemoveAt(i); }
                }
                if (hit)
                {
                    sfx.PlayOneShot(error);
                    pos = Checkpoint(pos);
                    invuln = 1f;
                    flashT = 0.25f;
                }
                flashT = Mathf.Max(0f, flashT - dt);
                redFlash.color = new Color(1f, 0f, 0f, flashT);
                warn.text = ((int)(time / 0.5f)) % 2 == 0 ? "ACCESS DENIED" : "";

                // Decrypting: the file only opens once the bar is full.
                float unlock = Mathf.Clamp01(time / Mathf.Max(0.1f, minSeconds));
                bool unlocked = unlock >= 1f;
                lockFill.rectTransform.sizeDelta = new Vector2(160f * unlock, 10f);
                lockedFlash = Mathf.Max(0f, lockedFlash - dt);
                lockText.text = unlocked ? "UNLOCKED" : lockedFlash > 0f ? "LOCKED" : $"DECRYPTING {Mathf.FloorToInt(unlock * 100f)}%";
                lockText.color = unlocked ? new Color(0.6f, 1f, 0.6f) : lockedFlash > 0f ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.85f, 0.4f);

                bool over = fileRect.Contains(pos);
                if (over && Click)
                {
                    if (unlocked) won = true;
                    else { lockedFlash = 0.8f; sfx.PlayOneShot(deny, 0.6f); }
                }
                folder.color = new Color(1f, 0.95f, 0.6f, over ? (unlocked ? 0.35f : 0.12f) : 0f);
                yield return null;
            }

            foreach (var b in blocks) if (b.Rt != null) Destroy(b.Rt.gameObject);
            warn.text = "";
            meddleText.text = "";
            redFlash.color = Color.clear;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            cursor.gameObject.SetActive(false);

            // The file opens: Grimsby's signature (their version showed the safe code here).
            sfx.PlayOneShot(win);
            OpenFile(secret);
            for (float t = 0f; t < 2.6f && !cancel; t += Time.deltaTime) yield return null;
            Close();
            Won?.Invoke();
        }

        void Close()
        {
            walls = Array.Empty<Rect>();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            if (root != null) Destroy(root.gameObject);
            root = area = null;
            Running = false;
        }

        static Vector2 Move(Vector2 pos, Vector2 d)
        {
            pos += d;
            pos.x = Mathf.Clamp(pos.x, -Bounds.x, Bounds.x);
            pos.y = Mathf.Clamp(pos.y, -Bounds.y, Bounds.y);
            return pos;
        }

        Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() / Mathf.Max(0.01f, canvasRoot.GetComponentInParent<Canvas>().scaleFactor) : Vector2.zero;
        // Own edge tracking (robust to several input updates per frame), read once per frame in Update.
        bool Click => clickNow;
        bool Skip => skipNow;
        bool clickNow, skipNow, clickWas, skipWas, devSkip;

        /// <summary>Dev cheat: same as its own Tab skip (the file opens, then Won).</summary>
        public bool DevWin()
        {
            if (!Running) return false;
            devSkip = true;
            return true;
        }

        void Update()
        {
            // The editor (and alt-tab) can give the system cursor back: keep it hidden while running.
            if (Running && root != null) HideSystemCursor();
            bool c = Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool k = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            clickNow = c && !clickWas;
            skipNow = (k && !skipWas) || devSkip;
            devSkip = false;
            clickWas = c;
            skipWas = k;
        }

        static void HideSystemCursor()
        {
            if (UnityEngine.Cursor.lockState != CursorLockMode.Locked) UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            if (UnityEngine.Cursor.visible) UnityEngine.Cursor.visible = false;
        }

        // The real mouse position in the minigame's 1920x1080 area (clamped to its bounds).
        Vector2 RealCursorInArea()
        {
            if (Mouse.current == null || area == null) return Start;
            var canvas = canvasRoot.GetComponentInParent<Canvas>();
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, Mouse.current.position.ReadValue(), cam, out var local))
                return Start;
            return Move(local, Vector2.zero);
        }

        static Sprite pointer;

        // Classic arrow pointer: white with an ink outline, tip at the top-left corner.
        static Sprite PointerSprite()
        {
            if (pointer != null) return pointer;
            const int w = 30, h = 46;
            // Outline polygon in pixels (y down from the tip).
            var poly = new Vector2[] { new(1, 1), new(1, 37), new(10, 29), new(16, 43), new(22, 40), new(16, 27), new(27, 27) };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool inside = Inside(poly, p);
                float edge = EdgeDistance(poly, p);
                Color32 c = new(0, 0, 0, 0);
                if (inside) c = edge < 2.2f ? new Color32(20, 16, 14, 255) : new Color32(255, 255, 255, 255);
                else if (edge < 1f) c = new Color32(20, 16, 14, (byte)(255 * (1f - edge)));
                px[(h - 1 - y) * w + x] = c; // texture rows go up
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply();
            pointer = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 1f));
            return pointer;
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    c = !c;
            return c;
        }

        static float EdgeDistance(Vector2[] poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        // ---------- screen ----------

        void BuildScreen()
        {
            root = new GameObject("Cursor Screen", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvasRoot, false);
            Stretch(root);
            Stretch(Img(root, "Dim", new Color(0f, 0f, 0f, 0.85f), Vector2.zero, Vector2.zero).rectTransform);
            area = new GameObject("Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(root, false);
            area.sizeDelta = new Vector2(1920f, 1080f);
            if (desktopBackground != null)
            {
                var bg = Img(area, "Desktop", Color.white, new Vector2(1920f, 1080f), Vector2.zero);
                bg.sprite = desktopBackground;
            }
            else Img(area, "Desktop", new Color(0.096f, 0.19f, 0.447f), new Vector2(1920f, 1080f), Vector2.zero);
            root.SetAsLastSibling();
        }

        // A notepad window with the route drawn on a little keyboard grid.
        void OpenFile(Key[] secret)
        {
            var win = Img(area, "Notepad", Ink, new Vector2(788, 448), new Vector2(0, 20));
            Img(win.transform, "Paper", Cream, new Vector2(780, 440), Vector2.zero);
            Txt(win.transform, "GRIMSBY_SIGNATURE.txt", 28, Ink, new Vector2(700, 50), new Vector2(0, 185)).fontStyle = FontStyle.Bold;
            if (secret == null || secret.Length == 0) return;

            const float unit = 58f;
            Vector2 KeyPos(Key k)
            {
                string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
                float[] off = { 0f, 0.3f, 0.8f };
                string n = k.ToString();
                for (int r = 0; r < 3; r++)
                {
                    int i = rows[r].IndexOf(n, StringComparison.Ordinal);
                    if (n.Length == 1 && i >= 0) return new Vector2((i + off[r] - 4.7f) * unit, (1 - r) * unit - 30f);
                }
                return Vector2.zero;
            }
            // Faint keys, then the ink route over them.
            foreach (var row in new[] { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" })
                foreach (char c in row)
                {
                    var p = KeyPos((Key)Enum.Parse(typeof(Key), c.ToString()));
                    Txt(win.transform, c.ToString(), 22, new Color(0.6f, 0.55f, 0.48f), new Vector2(40, 40), p);
                }
            for (int i = 1; i < secret.Length; i++)
            {
                Vector2 a = KeyPos(secret[i - 1]), b = KeyPos(secret[i]);
                var seg = Img(win.transform, "Ink", new Color(0.12f, 0.1f, 0.18f), new Vector2((b - a).magnitude, 9f), (a + b) * 0.5f);
                seg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
        }

        static Image Img(Transform parent, string name, Color c, Vector2 size, Vector2 pos)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = size;
            img.rectTransform.anchoredPosition = pos;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(Transform parent, string s, int size, Color c, Vector2 box, Vector2 pos)
        {
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            t.rectTransform.SetParent(parent, false);
            t.rectTransform.sizeDelta = box;
            t.rectTransform.anchoredPosition = pos;
            t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(2, -2);
            return t;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}

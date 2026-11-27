using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// On-screen keyboard built at runtime. Keys fill up as their note approaches
    /// (full = hit now). Cyan = tap/chord, orange = hold. While a hold is active its
    /// fill drains to show how long is left. Thin colored strip = which limb the key moves.
    /// </summary>
    public class KeyboardView : MonoBehaviour
    {
        public PrototypeGame game;
        public NoteJudge judge;
        public BeatClock clock;

        [Tooltip("How many beats ahead a key starts lighting up.")]
        public float lookaheadBeats = 3f;

        static readonly Color TapColor = new(0.2f, 0.95f, 1f);
        static readonly Color HoldColor = new(1f, 0.6f, 0.15f);
        static readonly Color IdleColor = new(0.12f, 0.12f, 0.15f);

        const float KeySize = 96f;
        const float KeyStep = 106f;

        class Cell
        {
            public RectTransform root;
            public Image bg, fill;
            public Text label, sub;
            public Color idle;
            // per-frame
            public float approach;  // 0..1 (pending) — 1 means "now"
            public bool hasPending, pendingHold, holding;
            public float holdRemaining;
            public float pendingHoldBeats;
        }

        readonly Dictionary<Key, Cell> cells = new();
        Font font;
        Text judgementText, centerText, statsText;
        Image tensionFill, centerBackdrop;
        float judgementAlpha;
        bool labelsResolved;

        void Awake() => Build();

        void OnEnable() { if (game != null) game.Judged += OnJudged; }
        void OnDisable() { if (game != null) game.Judged -= OnJudged; }

        void OnJudged(RuntimeNote note, Judgement j)
        {
            judgementText.text = j switch
            {
                Judgement.Perfect => "PERFECT",
                Judgement.Good => "GOOD",
                Judgement.Dropped => "DROPPED",
                _ => "MISS",
            };
            judgementText.color = j switch
            {
                Judgement.Perfect => new Color(1f, 0.9f, 0.3f),
                Judgement.Good => new Color(0.5f, 1f, 0.6f),
                _ => new Color(1f, 0.35f, 0.35f),
            };
            judgementAlpha = 1f;
        }

        void Update()
        {
            if (!labelsResolved && Keyboard.current != null)
            {
                foreach (var kv in cells) kv.Value.label.text = KeyLayout.Label(kv.Key);
                labelsResolved = true;
            }

            UpdateKeys();
            UpdateHud();
        }

        void UpdateKeys()
        {
            foreach (var c in cells.Values)
            {
                c.approach = 0f;
                c.hasPending = c.pendingHold = c.holding = false;
            }

            if (game.Started && !game.Finished)
            {
                double t = clock.SongTime;
                double look = lookaheadBeats * clock.SecondsPerBeat;

                var notes = judge.Notes;
                for (int i = 0; i < notes.Count; i++)
                {
                    var n = notes[i];
                    if (n.state == NoteState.Done) continue;
                    if (n.state == NoteState.Pending && n.time - t > look) break;

                    foreach (var k in n.keys)
                    {
                        if (!cells.TryGetValue(k, out var c)) continue;
                        if (n.state == NoteState.Holding)
                        {
                            c.holding = true;
                            c.holdRemaining = Mathf.Clamp01((float)((n.endTime - t) / (n.endTime - n.time)));
                        }
                        else
                        {
                            float p = Mathf.Clamp01(1f - (float)((n.time - t) / look));
                            if (!c.hasPending || p > c.approach)
                            {
                                c.hasPending = true;
                                c.approach = p;
                                c.pendingHold = n.type == NoteType.Hold;
                                c.pendingHoldBeats = (float)((n.endTime - n.time) / clock.SecondsPerBeat);
                            }
                        }
                    }
                }
            }

            var kb = Keyboard.current;
            foreach (var kv in cells)
            {
                var c = kv.Value;
                bool down = kb != null && kb[kv.Key].isPressed;

                Color bg = c.idle;
                float fill = 0f;
                Color fillColor = TapColor;
                string sub = "";

                if (c.holding)
                {
                    fillColor = HoldColor;
                    fill = c.holdRemaining;
                    bg = Color.Lerp(c.idle, HoldColor, 0.35f);
                    sub = "HOLD";
                }
                else if (c.hasPending)
                {
                    fillColor = c.pendingHold ? HoldColor : TapColor;
                    fill = c.approach;
                    if (c.approach >= 0.97f) bg = Color.Lerp(c.idle, fillColor, 0.6f);
                    if (c.pendingHold) sub = $"HOLD {c.pendingHoldBeats:0.#}";
                }

                if (down) bg = Color.Lerp(bg, Color.white, 0.35f);

                c.bg.color = bg;
                fillColor.a = 0.75f;
                c.fill.color = fillColor;
                c.fill.rectTransform.anchorMax = new Vector2(1f, fill);
                c.sub.text = sub;
                c.root.localScale = Vector3.one * (down ? 0.9f : 1f);
            }
        }

        void UpdateHud()
        {
            judgementAlpha = Mathf.MoveTowards(judgementAlpha, 0f, Time.deltaTime * 1.8f);
            var jc = judgementText.color;
            jc.a = judgementAlpha;
            judgementText.color = jc;
            judgementText.rectTransform.localScale = Vector3.one * (1f + judgementAlpha * 0.15f);

            tensionFill.rectTransform.anchorMax = new Vector2(game.Tension, 1f);
            tensionFill.color = Color.Lerp(new Color(0.8f, 0.5f, 0.25f), new Color(1f, 0.85f, 0.3f), game.Tension);

            statsText.text = $"COMBO  {game.Combo}\nBEAT  {(game.Started ? Mathf.Max(0, (int)clock.Beat) : 0)}";

            if (!game.Started)
                centerText.text = "Hold the keys to lift Edmund's limbs.\nHit them when they fill up.\n\nPress SPACE to start";
            else if (game.Finished)
                centerText.text =
                    $"DONE\n\nPerfect {game.Counts[(int)Judgement.Perfect]}   Good {game.Counts[(int)Judgement.Good]}   " +
                    $"Miss {game.Counts[(int)Judgement.Miss]}   Dropped {game.Counts[(int)Judgement.Dropped]}\n" +
                    $"Max combo {game.MaxCombo} / {game.TotalNotes}\n\nPress ENTER to restart";
            else if (clock.Beat < 0)
                centerText.text = "Get ready...";
            else
                centerText.text = "";

            centerBackdrop.enabled = centerText.text.Length > 0;
        }

        // ---------- Construction ----------

        void Build()
        {
            font = Resources.Load<Font>("Fonts/PirataOne-Regular"); // game font (Assets/_Game/Resources/Fonts)
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("KeyboardUI", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            var cam = Camera.main;
            if (cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // Keyboard panel, bottom center.
            float width = (10 + KeyLayout.RowStagger[2]) * KeyStep;
            var panel = Rect("Keyboard", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(width, 3 * KeyStep);
            panel.anchoredPosition = new Vector2(0, 30);

            for (int r = 0; r < KeyLayout.Rows.Length; r++)
            for (int col = 0; col < KeyLayout.Rows[r].Length; col++)
            {
                var key = KeyLayout.Rows[r][col];
                KeyLayout.TryGetLimb(key, out var limb);

                var cellRt = Rect(key.ToString(), panel);
                cellRt.anchorMin = cellRt.anchorMax = new Vector2(0f, 0f);
                cellRt.pivot = new Vector2(0.5f, 0.5f);
                cellRt.sizeDelta = new Vector2(KeySize, KeySize);
                cellRt.anchoredPosition = new Vector2(
                    (col + KeyLayout.RowStagger[r]) * KeyStep + KeySize * 0.5f,
                    (2 - r) * KeyStep + KeySize * 0.5f);

                var cell = new Cell
                {
                    root = cellRt,
                    idle = Color.Lerp(IdleColor, KeyLayout.LimbColor(limb), 0.12f),
                };
                cell.bg = Img("BG", cellRt, cell.idle);
                Stretch(cell.bg.rectTransform);

                cell.fill = Img("Fill", cellRt, TapColor);
                var frt = cell.fill.rectTransform;
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = new Vector2(1f, 0f);
                frt.offsetMin = frt.offsetMax = Vector2.zero;

                var strip = Img("LimbStrip", cellRt, KeyLayout.LimbColor(limb));
                var srt = strip.rectTransform;
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = new Vector2(1f, 0f);
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = new Vector2(0f, 6f);

                cell.label = Txt("Label", cellRt, 36, TextAnchor.MiddleCenter, KeyLayout.Label(key));
                Stretch(cell.label.rectTransform);
                cell.sub = Txt("Sub", cellRt, 15, TextAnchor.UpperCenter, "");
                Stretch(cell.sub.rectTransform);
                cell.sub.rectTransform.offsetMax = new Vector2(0, -4);

                cells[key] = cell;
            }

            // Tension bar, top center.
            var barBg = Img("TensionBG", root, new Color(0, 0, 0, 0.5f));
            var brt = barBg.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.sizeDelta = new Vector2(700, 26);
            brt.anchoredPosition = new Vector2(0, -50);
            tensionFill = Img("TensionFill", brt, Color.yellow);
            var tfr = tensionFill.rectTransform;
            tfr.anchorMin = Vector2.zero;
            tfr.anchorMax = new Vector2(0.3f, 1f);
            tfr.offsetMin = tfr.offsetMax = Vector2.zero;
            var tLabel = Txt("TensionLabel", brt, 18, TextAnchor.LowerCenter, "STRING TENSION");
            var tlr = tLabel.rectTransform;
            tlr.anchorMin = new Vector2(0, 1);
            tlr.anchorMax = new Vector2(1, 1);
            tlr.pivot = new Vector2(0.5f, 0f);
            tlr.sizeDelta = new Vector2(0, 26);
            tlr.anchoredPosition = new Vector2(0, 2);

            judgementText = Txt("Judgement", root, 64, TextAnchor.MiddleCenter, "");
            var jrt = judgementText.rectTransform;
            jrt.anchorMin = jrt.anchorMax = new Vector2(0.5f, 1f);
            jrt.sizeDelta = new Vector2(800, 100);
            jrt.anchoredPosition = new Vector2(0, -150);
            judgementText.fontStyle = FontStyle.Bold;

            statsText = Txt("Stats", root, 28, TextAnchor.UpperLeft, "");
            var strt = statsText.rectTransform;
            strt.anchorMin = strt.anchorMax = new Vector2(0f, 1f);
            strt.pivot = new Vector2(0f, 1f);
            strt.sizeDelta = new Vector2(400, 120);
            strt.anchoredPosition = new Vector2(40, -40);

            centerBackdrop = Img("CenterBackdrop", root, new Color(0, 0, 0, 0.65f));
            var cbr = centerBackdrop.rectTransform;
            cbr.anchorMin = cbr.anchorMax = new Vector2(0.5f, 0.5f);
            cbr.sizeDelta = new Vector2(1100, 340);
            cbr.anchoredPosition = new Vector2(0, 160);

            centerText = Txt("Center", root, 40, TextAnchor.MiddleCenter, "");
            var crt = centerText.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1100, 340);
            crt.anchoredPosition = new Vector2(0, 160);
            var shadow = centerText.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(3, -3);
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image Img(string name, Transform parent, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, int size, TextAnchor align, string text)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}

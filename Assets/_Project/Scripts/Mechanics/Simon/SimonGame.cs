using System;
using System.Collections;
using System.Collections.Generic;
using Puppet.Apartment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    public enum SimonDir { Up, Down, Left, Right }

    /// <summary>
    /// Simon Says with the arrow keys. Someone demonstrates a sequence of moves (the arrows light
    /// up one by one), then the arrows go blank and the player repeats it; each arrow drags
    /// Edmund through the same move. The sequence grows each round. A wrong arrow: the round is
    /// shown again at once (instant retry). No words: cards, arrows, a ding or a buzz.
    /// Double moves: some cards show two arrows (and two dots). That arrow has to be pressed
    /// twice in a row, the second press within <see cref="doubleWindow"/> of the first.
    /// </summary>
    public class SimonGame : MonoBehaviour
    {
        public RectTransform canvasRoot;

        [Header("Feel")]
        [Tooltip("Seconds per demonstrated move.")]
        public float showStep = 0.6f;
        [Tooltip("Card row (canvas px). Low: the floor is empty during the drill, and the hand stays visible.")]
        public Vector2 rowPos = new(0f, -420f);

        [Header("Double moves (press the same arrow twice)")]
        [Tooltip("Chance that a move is a double. 0 turns double moves off.")]
        [Range(0f, 1f)] public float doubleChance = 0.3f;
        [Tooltip("Seconds allowed between the two presses of a double move.")]
        public float doubleWindow = 0.6f;
        [Tooltip("Seconds between the two demonstrated beats of a double move.")]
        public float doubleShowGap = 0.36f;

        public bool Running { get; private set; }
        /// <summary>The demonstrator does this move (animate the NPC).</summary>
        public event Action<SimonDir> Demonstrate;
        /// <summary>The player did this move correctly (animate Edmund).</summary>
        public event Action<SimonDir> Performed;
        public event Action Missed;
        public event Action Done;

        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);
        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Lit = new(0.98f, 0.82f, 0.35f);
        static readonly Color Wrong = new(0.86f, 0.24f, 0.2f);

        class Slot
        {
            public RectTransform card, pivot;
            public Image[] arrows;  // one, or two for a double move
            public Image[] pips;    // empty, or two dots for a double move
        }

        readonly List<SimonDir> seq = new();
        readonly List<bool> doubles = new();
        readonly List<Slot> slots = new();
        int[] rounds = Array.Empty<int>();
        int round, input;
        int presses;           // presses already made on the current (double) move
        float doubleDeadline;  // the second press of a double must come before this
        bool listening;
        readonly bool[] wasDown = new bool[4];
        RectTransform row;
        AudioSource sfx;
        AudioClip[] tones;
        AudioClip buzz, ding;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            // One tone per direction, like the old toy.
            tones = new[] { ProceduralAudio.Blip(784f, 0.3f, 0.18f), ProceduralAudio.Blip(392f, 0.3f, 0.18f), ProceduralAudio.Blip(523f, 0.3f, 0.18f), ProceduralAudio.Blip(659f, 0.3f, 0.18f) };
            buzz = ProceduralAudio.Blip(110f, 0.35f, 0.35f);
            ding = ProceduralAudio.Arpeggio(880f, 0.3f);
            row = new GameObject("Simon Row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(canvasRoot, false);
            row.anchoredPosition = rowPos;
        }

        /// <summary>Play rounds of growing length (e.g. 3, 4, 5); each round extends the same sequence.</summary>
        public void Begin(int[] roundLengths)
        {
            rounds = roundLengths;
            seq.Clear();
            doubles.Clear();
            int max = 0;
            foreach (int n in rounds) max = Mathf.Max(max, n);
            for (int i = 0; i < max; i++)
            {
                SimonDir d;
                do d = (SimonDir)UnityEngine.Random.Range(0, 4);
                while (i > 0 && d == seq[i - 1] && UnityEngine.Random.value < 0.7f); // fewer repeats, clearer to read
                seq.Add(d);
                // Never the first move (it reads as the start of the row), so the drill eases in.
                doubles.Add(i > 0 && UnityEngine.Random.value < doubleChance);
            }
            // If doubles are on, the first round shows at least one, so it is taught at once.
            if (doubleChance > 0f && rounds.Length > 0 && rounds[0] > 1)
            {
                bool any = false;
                for (int i = 0; i < rounds[0]; i++) any |= doubles[i];
                if (!any) doubles[UnityEngine.Random.Range(1, rounds[0])] = true;
            }
            round = 0;
            Running = true;
            StopAllCoroutines();
            StartCoroutine(ShowRound());
        }

        public void End()
        {
            Running = false;
            listening = false;
            StopAllCoroutines();
            ClearSlots();
        }

        IEnumerator ShowRound()
        {
            listening = false;
            int n = rounds[round];
            BuildSlots(n);
            yield return new WaitForSeconds(0.35f);
            for (int i = 0; i < n; i++)
            {
                var slot = slots[i];
                SetArrows(slot, seq[i], Lit, 1);
                StartCoroutine(Pop(slot.card));
                sfx.PlayOneShot(tones[(int)seq[i]]);
                Demonstrate?.Invoke(seq[i]);
                if (doubles[i])
                {
                    yield return new WaitForSeconds(doubleShowGap);
                    SetArrows(slot, seq[i], Lit, 2);
                    StartCoroutine(Pop(slot.card));
                    sfx.PlayOneShot(tones[(int)seq[i]]);
                    Demonstrate?.Invoke(seq[i]);
                }
                yield return new WaitForSeconds(showStep);
            }
            // Your turn: the arrows go blank (a double move keeps its two empty dots).
            yield return new WaitForSeconds(0.2f);
            foreach (var s in slots) { HideArrows(s); SetPips(s, 0); }
            input = 0;
            presses = 0;
            var kb = Keyboard.current;
            for (int i = 0; i < 4; i++) wasDown[i] = kb != null && Key(kb, (SimonDir)i).isPressed;
            listening = true;
        }

        void Update()
        {
            if (!Running || !listening) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            // Half a double move, and the second press never came.
            if (presses > 0 && Time.time > doubleDeadline)
            {
                Miss(slots[input], seq[input]);
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                var d = (SimonDir)i;
                bool down = Key(kb, d).isPressed;
                bool pressed = down && !wasDown[i];
                wasDown[i] = down;
                if (!pressed || !listening) continue;

                var slot = slots[input];
                if (d == seq[input])
                {
                    presses++;
                    int needed = doubles[input] ? 2 : 1;
                    SetArrows(slot, d, Lit, presses);
                    SetPips(slot, presses);
                    StartCoroutine(Pop(slot.card));
                    sfx.PlayOneShot(tones[i]);
                    Performed?.Invoke(d);
                    if (presses < needed)
                    {
                        doubleDeadline = Time.time + doubleWindow;
                        continue;
                    }
                    presses = 0;
                    input++;
                    if (input == rounds[round]) StartCoroutine(RoundDone());
                }
                else Miss(slot, d);
            }
        }

        void Miss(Slot slot, SimonDir shown)
        {
            presses = 0;
            SetArrows(slot, shown, Wrong, 1);
            StartCoroutine(Shake(slot.card));
            sfx.PlayOneShot(buzz);
            ScreenShake.Add(0.25f);
            Missed?.Invoke();
            StartCoroutine(Retry());
        }

        IEnumerator RoundDone()
        {
            listening = false;
            sfx.PlayOneShot(ding);
            yield return new WaitForSeconds(0.5f);
            round++;
            if (round >= rounds.Length)
            {
                Running = false;
                ClearSlots();
                Done?.Invoke();
                yield break;
            }
            StartCoroutine(ShowRound());
        }

        IEnumerator Retry()
        {
            listening = false;
            yield return new WaitForSeconds(0.6f);
            StartCoroutine(ShowRound()); // same round, shown again
        }

        static UnityEngine.InputSystem.Controls.KeyControl Key(Keyboard kb, SimonDir d) => d switch
        {
            SimonDir.Up => kb.upArrowKey,
            SimonDir.Down => kb.downArrowKey,
            SimonDir.Left => kb.leftArrowKey,
            _ => kb.rightArrowKey,
        };

        // ---------- cards ----------

        void BuildSlots(int n)
        {
            ClearSlots();
            const float size = 120f, gap = 22f;
            float x0 = -(n - 1) * (size + gap) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                bool dbl = doubles[i];
                var card = Img("Card", row, Ink, new Vector2(size, size)).rectTransform;
                card.anchoredPosition = new Vector2(x0 + i * (size + gap), 0f);
                Img("Face", card, Cream, new Vector2(size - 10f, size - 10f));
                // The pivot turns to the direction; a double move's two arrows sit one behind the other (>>).
                var pivot = new GameObject("Arrows", typeof(RectTransform)).GetComponent<RectTransform>();
                pivot.SetParent(card, false);
                if (dbl) pivot.anchoredPosition = new Vector2(0f, 8f);
                var arrows = new Image[dbl ? 2 : 1];
                for (int a = 0; a < arrows.Length; a++)
                {
                    var arrow = Img("Arrow", pivot, Lit, dbl ? new Vector2(54f, 50f) : new Vector2(78f, 70f));
                    arrow.sprite = InkArt.Arrow();
                    if (dbl) arrow.rectTransform.anchoredPosition = new Vector2(a == 0 ? -16f : 16f, 0f);
                    arrow.enabled = false;
                    arrows[a] = arrow;
                }
                var pips = Array.Empty<Image>();
                if (dbl)
                {
                    pips = new Image[2];
                    for (int p = 0; p < 2; p++)
                    {
                        var pip = Img("Pip", card, Ink, new Vector2(14f, 14f));
                        pip.rectTransform.anchoredPosition = new Vector2(p == 0 ? -13f : 13f, -size * 0.5f + 20f);
                        pip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        pips[p] = pip;
                    }
                }
                var slot = new Slot { card = card, pivot = pivot, arrows = arrows, pips = pips };
                SetPips(slot, 0);
                slots.Add(slot);
            }
        }

        void ClearSlots()
        {
            foreach (var s in slots) if (s.card != null) Destroy(s.card.gameObject);
            slots.Clear();
        }

        /// <summary>Show the first <paramref name="count"/> arrows of a card (a double card has two).</summary>
        static void SetArrows(Slot s, SimonDir d, Color c, int count)
        {
            s.pivot.localRotation = Quaternion.Euler(0f, 0f, d switch
            {
                SimonDir.Up => 90f,
                SimonDir.Down => -90f,
                SimonDir.Left => 180f,
                _ => 0f,
            });
            for (int a = 0; a < s.arrows.Length; a++)
            {
                s.arrows[a].enabled = a < Mathf.Max(1, count);
                s.arrows[a].color = c;
            }
        }

        static void HideArrows(Slot s)
        {
            foreach (var a in s.arrows) a.enabled = false;
        }

        /// <summary>A double card's dots: empty (ink outline colour) until pressed, then lit.</summary>
        static void SetPips(Slot s, int filled)
        {
            for (int p = 0; p < s.pips.Length; p++) s.pips[p].color = p < filled ? Lit : Ink;
        }

        static IEnumerator Pop(RectTransform r)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
            {
                if (r == null) yield break;
                r.localScale = Vector3.one * (1f + 0.2f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            if (r != null) r.localScale = Vector3.one;
        }

        static IEnumerator Shake(RectTransform r)
        {
            var p0 = r.anchoredPosition;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                if (r == null) yield break;
                r.anchoredPosition = p0 + new Vector2(Mathf.Sin(t * 40f) * 10f * (1f - t), 0f);
                yield return null;
            }
            if (r != null) r.anchoredPosition = p0;
        }

        static Image Img(string name, Transform parent, Color c, Vector2 size)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = size;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }
    }
}

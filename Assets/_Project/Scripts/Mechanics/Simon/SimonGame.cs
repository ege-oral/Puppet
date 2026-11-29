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
    /// </summary>
    public class SimonGame : MonoBehaviour
    {
        public RectTransform canvasRoot;

        [Header("Feel")]
        [Tooltip("Seconds per demonstrated move.")]
        public float showStep = 0.6f;
        [Tooltip("Card row (canvas px). Low: the floor is empty during the drill, and the hand stays visible.")]
        public Vector2 rowPos = new(0f, -420f);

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

        readonly List<SimonDir> seq = new();
        readonly List<(RectTransform card, Image arrow)> slots = new();
        int[] rounds = Array.Empty<int>();
        int round, input;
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
            int max = 0;
            foreach (int n in rounds) max = Mathf.Max(max, n);
            for (int i = 0; i < max; i++)
            {
                SimonDir d;
                do d = (SimonDir)UnityEngine.Random.Range(0, 4);
                while (i > 0 && d == seq[i - 1] && UnityEngine.Random.value < 0.7f); // fewer repeats, clearer to read
                seq.Add(d);
            }
            round = 0;
            Running = true;
            StopAllCoroutines();
            StartCoroutine(ShowRound());
        }

        /// <summary>Dev cheat: every round done.</summary>
        public bool DevWin()
        {
            if (!Running) return false;
            End();
            Done?.Invoke();
            return true;
        }

        /// <summary>Dev cheat: the same rounds again, with a fresh sequence.</summary>
        public bool DevRestart()
        {
            if (!Running) return false;
            End();
            Begin(rounds);
            return true;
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
                var (card, arrow) = slots[i];
                SetArrow(arrow, seq[i], Lit);
                StartCoroutine(Pop(card));
                sfx.PlayOneShot(tones[(int)seq[i]]);
                Demonstrate?.Invoke(seq[i]);
                yield return new WaitForSeconds(showStep);
            }
            // Your turn: the arrows go blank.
            yield return new WaitForSeconds(0.2f);
            foreach (var s in slots) s.arrow.enabled = false;
            input = 0;
            var kb = Keyboard.current;
            for (int i = 0; i < 4; i++) wasDown[i] = kb != null && Key(kb, (SimonDir)i).isPressed;
            listening = true;
        }

        void Update()
        {
            if (!Running || !listening) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 0; i < 4; i++)
            {
                var d = (SimonDir)i;
                bool down = Key(kb, d).isPressed;
                bool pressed = down && !wasDown[i];
                wasDown[i] = down;
                if (!pressed || !listening) continue;

                var (card, arrow) = slots[input];
                if (d == seq[input])
                {
                    SetArrow(arrow, d, Lit);
                    StartCoroutine(Pop(card));
                    sfx.PlayOneShot(tones[i]);
                    Performed?.Invoke(d);
                    input++;
                    if (input == rounds[round]) StartCoroutine(RoundDone());
                }
                else
                {
                    SetArrow(arrow, d, Wrong);
                    StartCoroutine(Shake(card));
                    sfx.PlayOneShot(buzz);
                    ScreenShake.Add(0.25f);
                    Missed?.Invoke();
                    StartCoroutine(Retry());
                }
            }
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
                var card = Img("Card", row, Ink, new Vector2(size, size)).rectTransform;
                card.anchoredPosition = new Vector2(x0 + i * (size + gap), 0f);
                Img("Face", card, Cream, new Vector2(size - 10f, size - 10f));
                var arrow = Img("Arrow", card, Lit, new Vector2(78f, 70f));
                arrow.sprite = InkArt.Arrow();
                arrow.enabled = false;
                slots.Add((card, arrow));
            }
        }

        void ClearSlots()
        {
            foreach (var s in slots) if (s.card != null) Destroy(s.card.gameObject);
            slots.Clear();
        }

        static void SetArrow(Image arrow, SimonDir d, Color c)
        {
            arrow.enabled = true;
            arrow.color = c;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, d switch
            {
                SimonDir.Up => 90f,
                SimonDir.Down => -90f,
                SimonDir.Left => 180f,
                _ => 0f,
            });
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

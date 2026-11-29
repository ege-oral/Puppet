using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Finale Phase 2: Tame the Hand, an accordion duel. At the door the real hand comes down.
    /// Each round it plays a call (low sour notes, a finger jab on every beat), then Edmund answers:
    /// bellows + melody, the street show's controls. The hand's fingers are the DON'T keys.
    ///  - While he answers, the hand sinks toward him as the bellows strain; a burst or a pop and
    ///    it lunges (a knock, no death) and the same answer comes back at once.
    ///  - Every answer he finishes ties one of his old strings (bronze, silver, gold) to the hand,
    ///    and from then on his bellows yank it about: the puppeteer becomes the puppet.
    ///  - After the third, it dances to his chord and is hauled up into the dark. Free.
    /// </summary>
    public class FinaleDuel : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public PuppeteerHand hand;
        public StageCamera stageCam;
        public FinaleBoss finale;
        public FinaleSet finaleSet;
        public StreetPerformance performance;
        public Bellows bellows;
        public SpeechBubble bubble;

        [Header("Duel")]
        public string startLine = "Not anymore.";
        [Tooltip("Edmund's answers, one per round. Its DON'T keys are the hand's fingers.")]
        public List<TaskSpec> rounds = new()
        {
            new TaskSpec { name = "Duel 1", length = 3, cursedIndices = new[] { 1 }, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Duel 2", length = 4, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Duel 3", length = 4, cursedIndices = new[] { 0, 2 }, beatsPerBalloon = 2f, waitForRelease = false },
        };
        [Tooltip("Bellows beats per stroke in each round (the last one is faster).")]
        public float[] strokeBeats = { 2f, 2f, 1f };
        [Tooltip("Beats before the bellows can strain after the call (time to start pumping).")]
        public float answerGraceBeats = 2f;

        [Header("The hand")]
        public float handWidth = 2.6f;
        [Tooltip("Where it hovers, relative to Edmund's feet.")]
        public Vector2 hoverOffset = new(1.5f, 2.6f);
        [Tooltip("How low it sinks at full bellows strain (just above his head).")]
        public float grabY = 2.0f;
        [Tooltip("Once on strings, how far his bellows yank it up and down.")]
        public float puppetYank = 0.45f;

        [Header("The iron cage (drawn hand holding it)")]
        [Tooltip("The hand with the cage: intact, 1 bar bent, 2 bars bent, broken. Every answer bends one more.")]
        public Sprite[] cageStates = new Sprite[0];
        [Tooltip("The cage on its own: at the end it drops over the hand that held it.")]
        public Sprite cageAlone;
        public float artScale = 0.0065f;
        [Tooltip("While it waits, the cage hangs beside him (to his right), bottom this high off the floor.")]
        public float cageWaitBottom = 0.9f;
        public float cageWaitSide = 1.6f;
        [Tooltip("Straining bellows / a sour note bring it over him and down to this height (0 = on the floor).")]
        public float cageTrapBottom = 0.05f;
        const float CageBottomPx = 855f, CageCentrePx = 234f; // on the HandCage drawings
        bool CageMode => cageStates != null && cageStates.Length >= 4 && cageStates[0] != null;
        int cageState;

        static readonly Color[] StringColors =
        {
            new(0.8f, 0.5f, 0.25f),   // bronze
            new(0.8f, 0.83f, 0.88f),  // silver
            new(1f, 0.8f, 0.3f),      // gold
        };
        static readonly float[] CallRoots = { 110f, 87.31f, 65.41f, 98f }; // Am F C G, an octave down

        public enum State { None, Intro, Call, Answer, Won, Done }
        public State Current { get; private set; }
        public bool Active => Current is not State.None and not State.Done;
        public int Lunges { get; private set; }
        /// <summary>The hand is gone: Edmund is free (the ending takes it from here).</summary>
        public event System.Action Phase2Done;

        SpriteRenderer big;
        readonly List<LineRenderer> strings = new();
        float dip, jab, enter, haul;
        float baseStroke;
        Vector3 handPos;
        AudioSource sfx;
        AudioClip thud, whoosh, snap;
        readonly Dictionary<int, AudioClip> callNotes = new();
        BalloonGame Game => performance.game;
        float Spb => bellows.clock != null ? bellows.clock.SecondsPerBeat : 0.8f;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            thud = ProceduralAudio.Blip(70f, 0.6f, 0.25f);
            whoosh = ProceduralAudio.Blip(260f, 0.3f, 0.2f);
            snap = ProceduralAudio.Blip(1500f, 0.35f, 0.08f);
            if (finale != null) finale.Phase1Done += Begin;
            if (Game != null) Game.BalloonPopped += OnPopped;
        }

        void OnDestroy()
        {
            if (finale != null) finale.Phase1Done -= Begin;
            if (Game != null) Game.BalloonPopped -= OnPopped;
        }

        public void Begin()
        {
            if (Current != State.None) return;
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Current = State.Intro;
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            baseStroke = bellows.beatsPerStroke;

            // The real hand comes down in front of the door.
            big = new GameObject("The Hand (duel)").AddComponent<SpriteRenderer>();
            big.sortingOrder = 30;
            if (CageMode)
            {
                // It comes back with the iron cage, to put him in it for good.
                cageState = 0;
                big.sprite = cageStates[0];
                big.color = Color.white;
                big.transform.localScale = Vector3.one * (artScale * big.sprite.pixelsPerUnit);
            }
            else
            {
                big.sprite = hand != null ? hand.HandSprite : null;
                big.color = hand != null ? hand.angrySkin : Color.white;
                big.transform.localScale = Vector3.one * FitWidth(big.sprite, handWidth);
            }
            handPos = HoverPoint() + Vector3.up * 9f;
            big.transform.position = handPos;
            sfx.PlayOneShot(whoosh);
            yield return StringSnip.Animate(0.6f, u => enter = StringSnip.Ease(u));
            enter = 1f;
            ScreenShake.Add(0.35f);
            sfx.PlayOneShot(thud);
            edmund.SetFace("Worried");
            yield return new WaitForSeconds(0.5f);

            // He doesn't run this time.
            bubble.Show(edmund.transform, startLine, upKeyHint: false);
            yield return new WaitForSeconds(1.3f);
            bubble.Hide();
            edmund.SetFace("Happy");
            walker.holdAtX = null;
            StartShow();
        }

        void StartShow()
        {
            Current = State.Call;
            performance.StartContest(walker.transform.position.x, rounds, OnShowDone, Call, OnAnswered, duel: true);
        }

        // ---------- each round ----------

        // The hand's call: the bellows rest, it jabs a sour note on every beat.
        IEnumerator Call(int round)
        {
            Current = State.Call;
            bellows.End();
            yield return new WaitForSeconds(Spb * 0.5f);
            int notes = rounds[round].length;
            float root = CallRoots[round % CallRoots.Length];
            for (int i = 0; i < notes; i++)
            {
                if (!performance.Playing) yield break;
                float f = root * Mathf.Pow(2f, (i % 2 == 0 ? 0 : (i % 4 == 1 ? 6 : 1)) / 12f); // tritones and semitones
                sfx.pitch = 1f;
                sfx.PlayOneShot(CallNote(f), 0.7f);
                jab = 1f;
                ScreenShake.Add(0.12f);
                yield return new WaitForSeconds(Spb);
            }
            // His turn.
            bellows.beatsPerStroke = round < strokeBeats.Length ? strokeBeats[round] : baseStroke;
            bellows.Begin(answerGraceBeats);
            Current = State.Answer;
        }

        void OnAnswered(int round, float score)
        {
            // His music ties one of his old strings to the hand.
            if (round < StringColors.Length) StartCoroutine(TieString(StringColors[round]));
            // ...and bends one more bar of the cage; the third answer breaks it open.
            if (CageMode && big != null)
            {
                cageState = Mathf.Min(cageState + 1, cageStates.Length - 1);
                if (cageStates[cageState] != null) big.sprite = cageStates[cageState];
                sfx.PlayOneShot(thud, 0.8f);
            }
            sfx.PlayOneShot(snap);
            ScreenShake.Add(0.25f);
            dip = 1.2f; // knocked up and back
            edmund.SetFace("Laughing");
        }

        void OnPopped(Balloon b)
        {
            if (Current != State.Answer) return;
            // A sour note: the hand lunges at him. No death; the same answer comes back.
            Lunges++;
            dip = -(HoverPoint().y - LowestY + (CageMode ? 0f : 0.6f));
            sfx.PlayOneShot(thud);
            ScreenShake.Add(0.35f);
            edmund.SetFace("Dizzy");
        }

        void OnShowDone(float score)
        {
            if (Current is not (State.Call or State.Answer)) return; // dev skip already took over
            bellows.beatsPerStroke = baseStroke;
            if (score < 0f) { StartShow(); return; } // (no walking off a duel, but just in case)
            StartCoroutine(Won());
        }

        IEnumerator Won()
        {
            Current = State.Won;
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            edmund.SetFace("Laughing");

            // It dances to his chord, four beats, on his strings.
            for (int i = 0; i < 4; i++)
            {
                dip = i % 2 == 0 ? 0.6f : -0.4f;
                sfx.PlayOneShot(snap, 0.5f);
                yield return new WaitForSeconds(Spb);
            }
            // The empty cage turns on its owner: it drops from the flies over the hand.
            if (CageMode && cageAlone != null && big != null) yield return CageTheHand();
            // Then the strings haul it up into the dark.
            sfx.PlayOneShot(whoosh);
            yield return StringSnip.Animate(0.9f, u => haul = u * u * 14f);
            ScreenShake.Add(0.3f);
            foreach (var s in strings) Destroy(s.gameObject);
            strings.Clear();
            Destroy(big.gameObject);
            big = null;

            walker.holdAtX = null;
            walker.inputEnabled = true;
            edmund.SetFace("Happy");
            Current = State.Done;
            Phase2Done?.Invoke();
        }

        /// <summary>Dev skip: every round answered.</summary>
        public void DevWin()
        {
            if (Current is State.None or State.Won or State.Done) return;
            StopAllCoroutines();
            Current = State.Won; // before stopping the show, so its report is ignored
            enter = 1f;
            if (performance.Playing) performance.DevStop();
            bellows.End();
            bellows.beatsPerStroke = baseStroke;
            if (big == null) { Current = State.Done; walker.holdAtX = null; walker.inputEnabled = true; Phase2Done?.Invoke(); return; }
            while (strings.Count < StringColors.Length) StartCoroutine(TieString(StringColors[strings.Count]));
            if (CageMode) { cageState = cageStates.Length - 1; big.sprite = cageStates[cageState]; }
            StartCoroutine(Won());
        }

        // ---------- the hand ----------

        Vector3 HoverPoint()
        {
            var p = walker.transform.position;
            if (CageMode) return new Vector3(p.x + CageAxisToCentre() + cageWaitSide, CageCentreY(cageWaitBottom), -0.1f);
            return new Vector3(p.x + hoverOffset.x, hoverOffset.y, -0.1f);
        }

        // The cage drawing: sprite centre height for a given cage-bottom height, and the axis offset.
        float CageCentreY(float bottom) => bottom + (CageBottomPx - cageStates[0].rect.height * 0.5f) * artScale;
        float CageAxisToCentre() => (cageStates[0].rect.width * 0.5f - CageCentrePx) * artScale;
        float LowestY => CageMode ? CageCentreY(cageTrapBottom) : grabY;
        /// <summary>The cage right over him (where it slams down).</summary>
        float OverHimX => walker.transform.position.x + CageAxisToCentre();

        IEnumerator CageTheHand()
        {
            var cage = new GameObject("Cage (on the hand)").AddComponent<SpriteRenderer>();
            cage.sprite = cageAlone;
            cage.sortingOrder = 31; // over the hand
            // Big enough to swallow the fist and the broken cage it holds.
            float bodyPx = cageAlone.rect.height * 0.78f;
            float k = 4.4f / bodyPx;
            cage.transform.localScale = Vector3.one * (k * cageAlone.pixelsPerUnit);
            float h = cageAlone.rect.height * k;
            var handBottom = big.transform.position.y - (CageBottomPx - cageStates[0].rect.height * 0.5f) * artScale;
            float axisX = big.transform.position.x - CageAxisToCentre();
            float landY = handBottom - 0.15f + h * 0.5f;
            cage.transform.SetParent(big.transform, true);
            sfx.PlayOneShot(whoosh);
            yield return StringSnip.Animate(0.4f, u =>
                cage.transform.position = new Vector3(axisX, Mathf.Lerp(landY + 9f, landY, u * u), -0.15f));
            ScreenShake.Add(0.4f);
            sfx.PlayOneShot(thud);
            dip = -0.3f;
            yield return new WaitForSeconds(0.5f);
        }

        void LateUpdate()
        {
            if (big == null) return;
            float dt = Time.deltaTime;
            var hover = HoverPoint();
            float y = hover.y;

            // Answering: it sinks toward him as the bellows strain.
            if (Current == State.Answer) y = Mathf.Lerp(hover.y, LowestY, bellows.Strain);
            // On his strings: his thumb yanks it (bellows shut = up), and it sways on the beat.
            float tied = strings.Count / (float)StringColors.Length;
            if (bellows.Running) y += tied * puppetYank * (bellows.Position - 0.5f) * 2f;
            double beat = bellows.clock != null && bellows.clock.IsRunning ? bellows.clock.Beat : Time.time / Spb;
            float sway = Mathf.Sin((float)beat * Mathf.PI) * tied * 12f;

            dip = Mathf.Lerp(dip, 0f, 1f - Mathf.Exp(-5f * dt));
            jab = Mathf.MoveTowards(jab, 0f, dt * 5f);
            var target = new Vector3(hover.x, y + dip - jab * 0.35f + haul, hover.z);
            // The cage swings across from his side as it comes down on him.
            if (CageMode && Current != State.Won && Current != State.Done)
            {
                float drop = Mathf.Max(0.01f, hover.y - LowestY);
                float reach = Mathf.Clamp01(Mathf.Max(Current == State.Answer ? bellows.Strain : 0f, -dip / drop));
                target.x = Mathf.Lerp(hover.x, OverHimX, reach);
            }
            // Entering: falls in from above.
            target.y += (1f - enter) * 9f;
            handPos = Vector3.Lerp(handPos, target, 1f - Mathf.Exp(-14f * dt));
            float tremble = Current == State.Answer ? bellows.Strain * 0.06f : 0f;
            big.transform.position = handPos + new Vector3(Mathf.Sin(Time.time * 47f), Mathf.Sin(Time.time * 39f), 0f) * tremble;
            big.transform.rotation = Quaternion.Euler(0f, 0f, sway - jab * 6f);

            // Strings run from the wrist straight up into the dark.
            for (int i = 0; i < strings.Count; i++)
            {
                var top = big.transform.position + new Vector3((i - 1) * 0.35f, 0.6f, 0f);
                strings[i].SetPosition(0, top);
                var end = strings[i].GetPosition(1);
                strings[i].SetPosition(1, new Vector3(top.x, end.y, top.z));
            }
        }

        IEnumerator TieString(Color c)
        {
            var lr = new GameObject("Duel String").AddComponent<LineRenderer>();
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = c;
            lr.startWidth = lr.endWidth = 0.05f;
            lr.positionCount = 2;
            lr.sortingOrder = 29;
            strings.Add(lr);
            var p = big != null ? big.transform.position : HoverPoint();
            lr.SetPosition(0, p + Vector3.up * 14f);
            lr.SetPosition(1, p + Vector3.up * 14f);
            // It drops from the flies onto the wrist.
            yield return StringSnip.Animate(0.35f, u =>
            {
                if (lr == null) return;
                var root = lr.GetPosition(0);
                lr.SetPosition(1, new Vector3(root.x, root.y + 14f * (1f - u * u), root.z));
            });
            if (lr != null) lr.SetPosition(1, lr.GetPosition(0) + Vector3.up * 14f);
        }

        // ---------- helpers ----------

        static float FitWidth(Sprite sp, float width) =>
            sp == null ? 1f : width / (sp.rect.width / sp.pixelsPerUnit);

        /// <summary>A low, buzzy, slightly detuned note: the hand's voice.</summary>
        AudioClip CallNote(float freq)
        {
            int key = Mathf.RoundToInt(freq * 10f);
            if (callNotes.TryGetValue(key, out var c)) return c;
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * 0.6f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 5f) * Mathf.Min(1f, t * 200f);
                float s = 0f;
                foreach (float d in new[] { 1f, 1.012f })
                {
                    float ph = 2f * Mathf.PI * freq * d * t;
                    s += Mathf.Sin(ph) + 0.6f * Mathf.Sin(2f * ph) + 0.45f * Mathf.Sin(3f * ph) + 0.3f * Mathf.Sin(5f * ph);
                }
                data[i] = env * s * 0.22f;
            }
            c = AudioClip.Create($"Call{freq:0}", n, 1, rate, false);
            c.SetData(data, 0);
            callNotes[key] = c;
            return c;
        }
    }
}

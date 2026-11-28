using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// The office, in free order like the apartment. What's on depends on the day:
    ///  - Typewriter (every day): Grimsby's memos are command words, a balloon chord per word.
    ///  - Day 1: Grimsby is in. Sign his papers with HIS signature, route shown (you learn it).
    ///  - Day 2: Grimsby is out (his hat on the desk). His cabinet is locked by signature:
    ///    forge it FROM MEMORY. It opens: his silver scissors snip the silver string (right arm).
    ///    (Two blots and the route fades back in, so nobody gets stuck.)
    ///  - Day 3: Grimsby is back; his papers again, from memory.
    ///  - The exit stays shut until the day's tasks are done (Edmund says what's left).
    /// </summary>
    public class OfficeRoutine : MonoBehaviour
    {
        [Header("Scene refs")]
        public BalloonGame game;
        public SignatureGame signature;
        public SimonGame simon;
        public CursorEscape cursorGame;
        public StageWalker walker;
        public PuppetRig edmund;
        public StageCamera stageCam;
        public OfficeSet set;
        public SpeechBubble bubble;
        public StageDirector director;
        [Tooltip("Owns the keyboard slide (externalTask keeps it up).")]
        public ApartmentRoutine keyboardOwner;
        public RectTransform canvasRoot;

        [Header("Typewriter: command words (per day)")]
        public string typeLine = "Mr. Grimsby's memos.";
        public string[] memoWordsDay1 = { "OBEY", "NOD", "SMILE" };
        public string[] memoWordsDay2 = { "BOW", "SIT", "QUIET" };
        public string[] memoWordsDay3 = { "STAY", "OBEY", "DANCE" };
        [Tooltip("The whole word appears at once: time to type it = base + per letter (beats; 75 bpm = 0.8 s).")]
        public float wordBaseBeats = 1.2f, wordBeatsPerLetter = 0.6f;

        [Header("Signature")]
        public string signLine = "Sign these. MY name.";
        [Tooltip("Grimsby's own signature: a hooked G (one pen stroke, 5 keys). Signed last on Day 1, forged from memory on Day 2.")]
        public Key[] signaturePath = { Key.Y, Key.G, Key.B, Key.N, Key.J };

        /// <summary>A shape drawn as one pen stroke over neighbouring keys (5 keys at most: a 6-key chord ghosts).</summary>
        [System.Serializable]
        public class Shape
        {
            public string name;
            public Key[] keys;
            public Shape(string n, params Key[] k) { name = n; keys = k; }
        }

        [Tooltip("The other papers on his desk: each one gets a different shape (picked at random, no repeats). F is avoided: it ghosts on some keyboards.")]
        public List<Shape> paperShapes = new()
        {
            new Shape("V (approved)", Key.U, Key.J, Key.M, Key.K, Key.I), // right hand: X, D, R, F ghost on some keyboards
            new Shape("Mountain", Key.Z, Key.S, Key.E, Key.D, Key.C),
            new Shape("Lightning", Key.T, Key.G, Key.Y, Key.H, Key.U),
            new Shape("Tick", Key.H, Key.N, Key.J, Key.I),
            new Shape("Smile", Key.Q, Key.A, Key.Z, Key.X, Key.C),
            new Shape("Wave", Key.B, Key.H, Key.N, Key.J, Key.M),
        };
        [Tooltip("Papers to sign on Day 1: the first ones are random shapes, the last one is his signature.")]
        public int documents = 3;
        readonly List<Key[]> todaysPapers = new();

        [Header("Day 2: the forgery")]
        public string cabinetLine = "His cabinet. His signature.";
        [Tooltip("Blots before the route fades back in as a hint (0 = never).")]
        public int hintAfterBlots = 2;
        [Tooltip("Where along the silver string the snip happens: 0 at the hand, 1 at the bar.")]
        public float cutT = 0.6f;

        [Header("Day 2: Grimsby's computer (Deniz's runaway cursor)")]
        public string computerLine = "His computer. His files.";

        [Header("Day 3: Grimsby's morning drill (Simon Says)")]
        public string drillLine = "Morning drill! Do as I do.";
        [Tooltip("Moves per round; the same sequence grows each round.")]
        public int[] drillRounds = { 3, 4, 5 };

        [Header("Flow")]
        public float triggerRange = 1.1f;
        [Range(0f, 1f)] public float startAtBlend = 0.55f;
        public string closedDoorLine = "Still need:";

        public int Day => director != null ? director.Day : 1;
        public bool TypingDone { get; private set; }
        public bool SigningDone { get; private set; }
        public bool SilverTaken { get; private set; }
        public bool DrillDone { get; private set; }
        public bool FilesDone { get; private set; }
        bool GrimsbyIn => Day != 2;
        bool PapersToday => Day <= 1;
        bool DrillToday => Day >= 3 && !DrillDone;
        bool FilesToday => Day == 2 && !FilesDone;
        bool CabinetToday => Day >= 2 && !SilverTaken;
        public bool AllDone => TypingDone && (!PapersToday || SigningDone) && !CabinetToday && !DrillToday && !FilesToday;

        enum Task { None, Typing, Signing, Forgery, Drill, Files }
        Task current;
        int wordIndex, docIndex;
        readonly List<TaskSpec> wordSpecs = new();
        readonly List<string> wordTexts = new();
        Transform grimsby;
        SpriteRenderer typeGlow, signGlow, cabinetGlow, computerGlow, exitGlow;
        bool upWasDown, escWasDown, shownByMe, opening;
        AudioSource sfx;
        AudioClip creak;

        float TypeX => set.TypewriterSpot.position.x;
        float SignX => set.SignSpot.position.x;
        float CabinetX => set.CabinetSpot.position.x;
        float ComputerX => set.ComputerSpot.position.x;

        void Start()
        {
            game.TaskSucceeded += OnWordDone;
            game.SequenceCompleted += OnWordTyped;
            signature.Signed += OnSigned;
            signature.Blotted += OnBlotted;
            if (simon != null)
            {
                simon.Demonstrate += d => PlayMove(grimsby, d, false);
                simon.Performed += d => PlayMove(edmund.transform, d, true);
                simon.Missed += () => edmund.SetFace("Surprised");
                simon.Done += OnDrillDone;
            }
            if (cursorGame != null) cursorGame.Won += OnFilesDone;
            if (director != null) director.NewDay += OnNewDay;
            sfx = gameObject.AddComponent<AudioSource>();
            creak = ProceduralAudio.Blip(140f, 0.3f, 0.35f);

            grimsby = set.Grimsby;
            typeGlow = Glow(set.TypewriterSpot.position + new Vector3(0f, 1.1f, 1.2f));
            signGlow = Glow(set.SignSpot.position + new Vector3(0.6f, 1.2f, 1.2f));
            cabinetGlow = Glow(set.CabinetSpot.position + new Vector3(0f, 1.1f, 1.3f));
            computerGlow = Glow(set.ComputerSpot.position + new Vector3(0f, 1.2f, 1.3f));
            exitGlow = set.ExitDoor.Find("Glow")?.GetComponent<SpriteRenderer>();
            SetupDay();
        }

        void OnDestroy()
        {
            if (game != null) { game.TaskSucceeded -= OnWordDone; game.SequenceCompleted -= OnWordTyped; }
            if (signature != null) { signature.Signed -= OnSigned; signature.Blotted -= OnBlotted; }
            if (director != null) director.NewDay -= OnNewDay;
        }

        void OnNewDay(int day)
        {
            TypingDone = SigningDone = DrillDone = FilesDone = false;
            wordIndex = docIndex = 0;
            todaysPapers.Clear();
            SetupDay();
        }

        // Today's memos, and whether Grimsby is in.
        void SetupDay()
        {
            var words = Day <= 1 ? memoWordsDay1 : Day == 2 ? memoWordsDay2 : memoWordsDay3;
            wordSpecs.Clear();
            wordTexts.Clear();
            foreach (var w in words)
            {
                wordTexts.Add(w);
                var keys = new string[w.Length];
                for (int i = 0; i < w.Length; i++) keys[i] = w[i].ToString();
                wordSpecs.Add(new TaskSpec { name = "Memo " + w, keys = keys, length = w.Length, allAtOnce = true,
                    wordBeats = wordBaseBeats + wordBeatsPerLetter * w.Length, beatsPerBalloon = 99f, waitForRelease = true });
            }
            grimsby.gameObject.SetActive(GrimsbyIn);
            set.AwayHat.gameObject.SetActive(!GrimsbyIn);
        }

        void Update()
        {
            bool inOffice = walker.set == set;
            float x = walker.transform.position.x;
            bool free = inOffice && current == Task.None && walker.inputEnabled;

            Task here = Task.None;
            if (free && !TypingDone && Mathf.Abs(x - TypeX) < triggerRange) here = Task.Typing;
            if (free && PapersToday && !SigningDone && Mathf.Abs(x - SignX) < triggerRange) here = Task.Signing;
            if (free && CabinetToday && Mathf.Abs(x - CabinetX) < triggerRange) here = Task.Forgery;
            if (free && DrillToday && Mathf.Abs(x - SignX) < triggerRange) here = Task.Drill;
            if (free && FilesToday && cursorGame != null && Mathf.Abs(x - ComputerX) < triggerRange) here = Task.Files;
            bool atClosedDoor = free && !AllDone && x > set.WalkMaxX - 0.8f;

            // Bubbles: Edmund at his typewriter / the cabinet, Grimsby at his desk, Edmund at the shut exit.
            if (here == Task.Typing) Say(edmund.transform, typeLine, true);
            else if (here == Task.Signing) Say(grimsby, signLine, true);
            else if (here == Task.Forgery) Say(edmund.transform, cabinetLine, true);
            else if (here == Task.Drill) Say(grimsby, drillLine, true);
            else if (here == Task.Files) Say(edmund.transform, computerLine, true);
            else if (atClosedDoor) Say(edmund.transform, StillToDo(), false);
            else if (shownByMe) { bubble.Hide(); shownByMe = false; }

            // Glows: the one you're at is bright, the next undone one pulses (the hand's Guide).
            Task guide = !TypingDone ? Task.Typing : PapersToday && !SigningDone ? Task.Signing : FilesToday ? Task.Files : CabinetToday ? Task.Forgery : DrillToday ? Task.Drill : Task.None;
            bool busy = current != Task.None;
            SetGlow(typeGlow, busy || TypingDone ? 0f : here == Task.Typing ? 1f : guide == Task.Typing ? 0.5f : 0f);
            bool deskTask = (PapersToday && !SigningDone) || DrillToday;
            SetGlow(signGlow, busy || !deskTask ? 0f : here is Task.Signing or Task.Drill ? 1f : guide is Task.Signing or Task.Drill ? 0.5f : 0f);
            SetGlow(cabinetGlow, busy || !CabinetToday ? 0f : here == Task.Forgery ? 1f : guide == Task.Forgery ? 0.5f : 0f);
            SetGlow(computerGlow, busy || !FilesToday ? 0f : here == Task.Files ? 1f : guide == Task.Files ? 0.5f : 0f);
            SetGlow(exitGlow, inOffice && AllDone ? 0.7f : 0f);
            set.exitOpen = AllDone;

            var kb = Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && here != Task.None) StartTask(here);
            upWasDown = up;

            bool esc = kb != null && kb.escapeKey.isPressed;
            if (esc && !escWasDown && current != Task.None) Cancel();
            escWasDown = esc;
        }

        void Say(Transform who, string line, bool up)
        {
            bubble.Show(who, line, upKeyHint: up);
            shownByMe = true;
        }

        void StartTask(Task t)
        {
            current = t;
            bubble.Hide();
            shownByMe = false;
            float at = t == Task.Typing ? TypeX : t == Task.Forgery ? CabinetX : t == Task.Files ? ComputerX : SignX;
            walker.inputEnabled = false;
            walker.holdAtX = at;
            if (t == Task.Files)
            {
                // Full-screen desktop (mouse): no keyboard, no camera move.
                cursorGame.Begin(signaturePath);
                return;
            }
            if (t == Task.Drill)
            {
                // No keyboard needed (arrows only): keep the wide shot, Grimsby and Edmund side by side.
                StartCoroutine(BeginDrill());
                return;
            }
            stageCam.FrameTask(new Vector3(at, 0f, 0f));
            if (keyboardOwner != null) keyboardOwner.externalTask = true;
            StartCoroutine(BeginWhenFramed(t));
        }

        IEnumerator BeginWhenFramed(Task t)
        {
            yield return new WaitForSeconds(stageCam.BlendTime * startAtBlend);
            if (current != t) yield break;
            if (t == Task.Typing)
            {
                // The word's timer runs on the beat: make sure the beat is going (it isn't yet if no key
                // has been pressed today, e.g. straight into the office), or the caps sit tiny and never grow.
                game.EnsureMusic();
                game.RunTask(wordSpecs[wordIndex]);
            }
            else BeginSignature();
        }

        // Day 1 papers: route shown. Day 3 papers and the Day 2 cabinet: from memory.
        void BeginSignature()
        {
            bool guide = current == Task.Signing && Day <= 1;
            var path = signaturePath; // the cabinet: his signature, from memory
            if (current == Task.Signing)
            {
                if (todaysPapers.Count == 0) DealPapers();
                path = todaysPapers[Mathf.Clamp(docIndex, 0, todaysPapers.Count - 1)];
            }
            signature.Begin(path, guide, guide ? 0 : hintAfterBlots);
        }

        // A different shape on every paper (shuffled pool), his own signature on the last one.
        void DealPapers()
        {
            todaysPapers.Clear();
            var pool = new List<Shape>(paperShapes);
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            for (int i = 0; i < documents - 1 && pool.Count > 0; i++) todaysPapers.Add(pool[i % pool.Count].keys);
            todaysPapers.Add(signaturePath);
        }

        void OnWordDone(TaskSpec spec)
        {
            if (current != Task.Typing || wordIndex >= wordSpecs.Count || spec != wordSpecs[wordIndex]) return;
            wordIndex++;
            if (wordIndex < wordSpecs.Count) { StartCoroutine(NextWord()); return; }
            TypingDone = true;
            edmund.SetFace("Sad"); // he typed OBEY for his master
            Finish();
        }

        // The moment the whole word is held: Edmund does what it says (the pose overrides the keys).
        void OnWordTyped()
        {
            if (current != Task.Typing || wordIndex >= wordTexts.Count || game.CurrentTask != wordSpecs[wordIndex]) return;
            edmund.PlayAction(wordTexts[wordIndex]);
        }

        IEnumerator NextWord()
        {
            // Let him finish acting the last word out before the next memo comes in.
            yield return new WaitForSeconds(Mathf.Max(0.35f, edmund.ActionLeft + 0.15f));
            if (current == Task.Typing && wordIndex < wordSpecs.Count) game.RunTask(wordSpecs[wordIndex]);
        }

        void OnSigned()
        {
            if (current == Task.Forgery) { StartCoroutine(OpenCabinet()); return; }
            if (current != Task.Signing) return;
            docIndex++;
            if (docIndex < documents) { StartCoroutine(NextDocument()); return; }
            SigningDone = true;
            Finish();
        }

        IEnumerator NextDocument()
        {
            yield return new WaitForSeconds(0.3f); // the signed paper flies off, a fresh one drops in
            if (current == Task.Signing) BeginSignature();
        }

        // The forged signature works: the doors swing open, his scissors snip the silver string.
        IEnumerator OpenCabinet()
        {
            opening = true;
            if (keyboardOwner != null) keyboardOwner.externalTask = false;
            stageCam.EndTask(); // pull back so the cabinet and the strings are both in view
            sfx.PlayOneShot(creak);
            if (set.SafeFront != null)
            {
                var safe = set.SafeFront;
                yield return StringSnip.Animate(0.3f, t => safe.color = new Color(1f, 1f, 1f, 1f - t)); // the painted safe swings aside
                safe.gameObject.SetActive(false);
            }
            var doors = set.CabinetDoors;
            yield return StringSnip.Animate(0.6f, t =>
            {
                float a = StringSnip.Ease(t) * 110f;
                doors[0].localRotation = Quaternion.Euler(0f, a, 0f);
                doors[1].localRotation = Quaternion.Euler(0f, -a, 0f);
            });
            yield return new WaitForSeconds(0.35f);
            yield return StringSnip.Run(this, set.SilverScissors, edmund, 1, cutT, sfx, new Color(0.8f, 0.83f, 0.88f));
            SilverTaken = true;
            opening = false;
            Finish();
        }

        IEnumerator BeginDrill()
        {
            yield return new WaitForSeconds(0.35f);
            if (current == Task.Drill) simon.Begin(drillRounds);
        }

        void OnFilesDone()
        {
            if (current != Task.Files) return;
            FilesDone = true;
            edmund.SetFace("Amazed"); // his signature, in his own file
            Finish();
        }

        void OnDrillDone()
        {
            if (current != Task.Drill) return;
            DrillDone = true;
            edmund.SetFace("Sad"); // he did exactly as he was told
            Finish();
        }

        // One move at a time per puppet: a double move (or fast presses) restarts the move from the
        // rest pose, so a second hop never starts from mid-air and leaves the puppet floating.
        readonly Dictionary<Transform, (Coroutine routine, Vector3 pos, Vector3 scale)> moving = new();

        void PlayMove(Transform t, SimonDir d, bool isEdmund)
        {
            if (moving.TryGetValue(t, out var m))
            {
                if (m.routine != null) StopCoroutine(m.routine);
                var p = t.localPosition;
                p.y = m.pos.y;
                if (!isEdmund) p.x = m.pos.x; // Edmund's x belongs to the walker
                t.localPosition = p;
                t.localScale = m.scale;
                moving.Remove(t);
            }
            var rest = (t.localPosition, t.localScale);
            var routine = StartCoroutine(MoveThenClear(t, d, isEdmund));
            if (routine != null && t != null) moving[t] = (routine, rest.Item1, rest.Item2);
        }

        IEnumerator MoveThenClear(Transform t, SimonDir d, bool isEdmund)
        {
            yield return Move(t, d, isEdmund);
            moving.Remove(t);
        }

        // Simon moves, for Grimsby (his box puppet) and Edmund: hop, bow, a step to the side and back.
        IEnumerator Move(Transform t, SimonDir d, bool isEdmund)
        {
            const float dur = 0.32f;
            Vector3 basePos = t.localPosition, baseScale = t.localScale;
            float side = d == SimonDir.Left ? -1f : d == SimonDir.Right ? 1f : 0f;
            if (isEdmund && side != 0f) walker.holdAtX = SignX + side * 0.45f;
            for (float u = 0f; u < 1f; u += Time.deltaTime / dur)
            {
                float k = Mathf.Sin(u * Mathf.PI);
                if (d == SimonDir.Up)
                {
                    var p = t.localPosition;
                    p.y = basePos.y + k * 0.45f;
                    t.localPosition = p;
                }
                else if (d == SimonDir.Down) t.localScale = new Vector3(baseScale.x, baseScale.y * (1f - 0.22f * k), baseScale.z);
                else if (!isEdmund) t.localPosition = basePos + new Vector3(side * 0.35f * k, 0f, 0f);
                yield return null;
            }
            if (d == SimonDir.Up) { var p = t.localPosition; p.y = basePos.y; t.localPosition = p; }
            if (d == SimonDir.Down) t.localScale = baseScale;
            if (!isEdmund && side != 0f) t.localPosition = basePos;
            if (isEdmund && side != 0f && current == Task.Drill) walker.holdAtX = SignX;
        }

        void OnBlotted() => edmund.SetFace("Surprised");

        /// <summary>Dev skip: stop any task and count the day's office work as done. Skipping the
        /// Day 2 forgery still takes the silver scissors (the silver string is cut).</summary>
        public void DevFinishAll()
        {
            if (opening) return;
            if (current != Task.None) Cancel();
            TypingDone = SigningDone = DrillDone = FilesDone = true;
            if (Day >= 2 && !SilverTaken)
            {
                SilverTaken = true;
                set.SilverScissors.gameObject.SetActive(false);
                GameEvents.RaiseStringCut(1);
            }
        }

        void Cancel()
        {
            if (opening) return; // the cabinet is already opening: let the snip finish
            StopAllCoroutines();
            if (current == Task.Typing) game.CancelTask();
            else if (current == Task.Drill) simon.End();
            else if (current == Task.Files) cursorGame.Cancel();
            else signature.End();
            Finish();
        }

        void Finish()
        {
            current = Task.None;
            walker.holdAtX = null;
            walker.inputEnabled = true;
            stageCam.EndTask();
            if (keyboardOwner != null) keyboardOwner.externalTask = false;
        }

        string StillToDo()
        {
            var left = new List<string>();
            if (!TypingDone) left.Add("the memos");
            if (PapersToday && !SigningDone) left.Add("Grimsby's papers");
            if (FilesToday) left.Add("Grimsby's files");
            if (CabinetToday) left.Add("Grimsby's cabinet");
            if (DrillToday) left.Add("Grimsby's drill");
            return $"{closedDoorLine} {string.Join(", ", left)}.";
        }

        // ---------- glows ----------

        SpriteRenderer Glow(Vector3 pos)
        {
            var g = InkArt.Add("Task Glow", set.transform, InkArt.Glow(), Vector3.zero, 0, new Color(1f, 0.9f, 0.6f, 0f));
            g.transform.position = pos;
            g.transform.localScale = Vector3.one * 2.4f;
            return g;
        }

        static void SetGlow(SpriteRenderer g, float level)
        {
            if (g == null) return;
            var c = g.color;
            float target = level <= 0f ? 0f : level >= 1f ? 0.55f : 0.2f + 0.12f * Mathf.Sin(Time.time * 4f);
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 2f);
            g.color = c;
        }
    }
}

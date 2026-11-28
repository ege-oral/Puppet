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
        public float beatsPerLetter = 3f;

        [Header("Signature")]
        public string signLine = "Sign these. MY name.";
        [Tooltip("Grimsby's signature: a route of neighbouring keys (one pen stroke).")]
        public Key[] signaturePath = { Key.T, Key.R, Key.E, Key.D, Key.C, Key.V, Key.B, Key.N, Key.J, Key.U };
        public int documents = 2;

        [Header("Day 2: the forgery")]
        public string cabinetLine = "His cabinet. His signature.";
        [Tooltip("Blots before the route fades back in as a hint (0 = never).")]
        public int hintAfterBlots = 2;
        [Tooltip("Where along the silver string the snip happens: 0 at the hand, 1 at the bar.")]
        public float cutT = 0.6f;

        [Header("Flow")]
        public float triggerRange = 1.1f;
        [Range(0f, 1f)] public float startAtBlend = 0.55f;
        public string closedDoorLine = "Still need:";

        public int Day => director != null ? director.Day : 1;
        public bool TypingDone { get; private set; }
        public bool SigningDone { get; private set; }
        public bool SilverTaken { get; private set; }
        bool GrimsbyIn => Day != 2;
        bool PapersToday => GrimsbyIn;
        bool CabinetToday => Day >= 2 && !SilverTaken;
        public bool AllDone => TypingDone && (!PapersToday || SigningDone) && !CabinetToday;

        enum Task { None, Typing, Signing, Forgery }
        Task current;
        int wordIndex, docIndex;
        readonly List<TaskSpec> wordSpecs = new();
        Transform grimsby;
        SpriteRenderer typeGlow, signGlow, cabinetGlow, exitGlow;
        bool upWasDown, escWasDown, shownByMe, opening;
        AudioSource sfx;
        AudioClip creak;

        float TypeX => set.TypewriterSpot.position.x;
        float SignX => set.SignSpot.position.x;
        float CabinetX => set.CabinetSpot.position.x;

        void Start()
        {
            game.TaskSucceeded += OnWordDone;
            signature.Signed += OnSigned;
            signature.Blotted += OnBlotted;
            if (director != null) director.NewDay += OnNewDay;
            sfx = gameObject.AddComponent<AudioSource>();
            creak = ProceduralAudio.Blip(140f, 0.3f, 0.35f);

            grimsby = NpcPuppet.Grimsby(set.transform, new Vector3(set.GrimsbyX, 0.1f, 1.75f));
            typeGlow = Glow(set.TypewriterSpot.position + new Vector3(0f, 1.1f, 1.2f));
            signGlow = Glow(set.SignSpot.position + new Vector3(0.6f, 1.2f, 1.2f));
            cabinetGlow = Glow(set.CabinetSpot.position + new Vector3(0f, 1.1f, 1.3f));
            exitGlow = set.ExitDoor.Find("Glow")?.GetComponent<SpriteRenderer>();
            SetupDay();
        }

        void OnDestroy()
        {
            if (game != null) game.TaskSucceeded -= OnWordDone;
            if (signature != null) { signature.Signed -= OnSigned; signature.Blotted -= OnBlotted; }
            if (director != null) director.NewDay -= OnNewDay;
        }

        void OnNewDay(int day)
        {
            TypingDone = SigningDone = false;
            wordIndex = docIndex = 0;
            SetupDay();
        }

        // Today's memos, and whether Grimsby is in.
        void SetupDay()
        {
            var words = Day <= 1 ? memoWordsDay1 : Day == 2 ? memoWordsDay2 : memoWordsDay3;
            wordSpecs.Clear();
            foreach (var w in words)
            {
                var keys = new string[w.Length];
                for (int i = 0; i < w.Length; i++) keys[i] = w[i].ToString();
                wordSpecs.Add(new TaskSpec { name = "Memo " + w, keys = keys, length = w.Length, beatsPerBalloon = beatsPerLetter, waitForRelease = true });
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
            bool atClosedDoor = free && !AllDone && x > set.WalkMaxX - 0.8f;

            // Bubbles: Edmund at his typewriter / the cabinet, Grimsby at his desk, Edmund at the shut exit.
            if (here == Task.Typing) Say(edmund.transform, typeLine, true);
            else if (here == Task.Signing) Say(grimsby, signLine, true);
            else if (here == Task.Forgery) Say(edmund.transform, cabinetLine, true);
            else if (atClosedDoor) Say(edmund.transform, StillToDo(), false);
            else if (shownByMe) { bubble.Hide(); shownByMe = false; }

            // Glows: the one you're at is bright, the next undone one pulses (the hand's Guide).
            Task guide = !TypingDone ? Task.Typing : PapersToday && !SigningDone ? Task.Signing : CabinetToday ? Task.Forgery : Task.None;
            bool busy = current != Task.None;
            SetGlow(typeGlow, busy || TypingDone ? 0f : here == Task.Typing ? 1f : guide == Task.Typing ? 0.5f : 0f);
            SetGlow(signGlow, busy || !PapersToday || SigningDone ? 0f : here == Task.Signing ? 1f : guide == Task.Signing ? 0.5f : 0f);
            SetGlow(cabinetGlow, busy || !CabinetToday ? 0f : here == Task.Forgery ? 1f : guide == Task.Forgery ? 0.5f : 0f);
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
            float at = t == Task.Typing ? TypeX : t == Task.Signing ? SignX : CabinetX;
            walker.inputEnabled = false;
            walker.holdAtX = at;
            stageCam.FrameTask(new Vector3(at, 0f, 0f));
            if (keyboardOwner != null) keyboardOwner.externalTask = true;
            StartCoroutine(BeginWhenFramed(t));
        }

        IEnumerator BeginWhenFramed(Task t)
        {
            yield return new WaitForSeconds(stageCam.BlendTime * startAtBlend);
            if (current != t) yield break;
            if (t == Task.Typing) game.RunTask(wordSpecs[wordIndex]);
            else BeginSignature();
        }

        // Day 1 papers: route shown. Day 3 papers and the Day 2 cabinet: from memory.
        void BeginSignature()
        {
            bool guide = current == Task.Signing && Day <= 1;
            signature.Begin(signaturePath, guide, guide ? 0 : hintAfterBlots);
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

        IEnumerator NextWord()
        {
            yield return new WaitForSeconds(0.35f);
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

        void OnBlotted() => edmund.SetFace("Surprised");

        void Cancel()
        {
            if (opening) return; // the cabinet is already opening: let the snip finish
            StopAllCoroutines();
            if (current == Task.Typing) game.CancelTask();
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
            if (CabinetToday) left.Add("Grimsby's cabinet");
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

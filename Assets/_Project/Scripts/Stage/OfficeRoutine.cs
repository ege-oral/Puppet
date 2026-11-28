using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// The office, in free order like the apartment:
    ///  - Typewriter (Edmund's desk): Grimsby's memos are command words (OBEY, NOD, SMILE).
    ///    Each word is a balloon chord: grab its letters in order and hold the whole word.
    ///  - Grimsby's desk: sign his papers with HIS signature (the Signature mechanic). Day 1 shows
    ///    the route; later days will ask for it from memory (the silver-scissors forgery).
    ///  - The exit stays shut until both are done (Edmund says what's left).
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

        [Header("Typewriter: command words")]
        public string typeLine = "Mr. Grimsby's memos.";
        public string[] memoWords = { "OBEY", "NOD", "SMILE" };
        public float beatsPerLetter = 3f;

        [Header("Signature")]
        public string signLine = "Sign these. MY name.";
        [Tooltip("Grimsby's signature: a route of neighbouring keys (one pen stroke).")]
        public Key[] signaturePath = { Key.T, Key.R, Key.E, Key.D, Key.C, Key.V, Key.B, Key.N, Key.J, Key.U };
        public int documents = 2;
        [Tooltip("Show the route on the keys (Day 1). Off = from memory.")]
        public bool signatureGuide = true;

        [Header("Flow")]
        public float triggerRange = 1.1f;
        [Range(0f, 1f)] public float startAtBlend = 0.55f;
        public string closedDoorLine = "Still need:";

        public bool TypingDone { get; private set; }
        public bool SigningDone { get; private set; }
        public bool AllDone => TypingDone && SigningDone;

        enum Task { None, Typing, Signing }
        Task current;
        int wordIndex, docIndex;
        readonly List<TaskSpec> wordSpecs = new();
        Transform grimsby;
        SpriteRenderer typeGlow, signGlow, exitGlow;
        bool upWasDown, escWasDown, shownByMe;

        float TypeX => set.TypewriterSpot.position.x;
        float SignX => set.SignSpot.position.x;

        void Start()
        {
            foreach (var w in memoWords)
            {
                var keys = new string[w.Length];
                for (int i = 0; i < w.Length; i++) keys[i] = w[i].ToString();
                wordSpecs.Add(new TaskSpec { name = "Memo " + w, keys = keys, length = w.Length, beatsPerBalloon = beatsPerLetter, waitForRelease = true });
            }
            game.TaskSucceeded += OnWordDone;
            signature.Signed += OnSigned;
            signature.Blotted += OnBlotted;
            if (director != null) director.NewDay += OnNewDay;

            grimsby = NpcPuppet.Grimsby(set.transform, new Vector3(set.GrimsbyX, 0.1f, 1.75f));
            typeGlow = Glow(set.TypewriterSpot.position + new Vector3(0f, 1.1f, 1.2f));
            signGlow = Glow(set.SignSpot.position + new Vector3(0.6f, 1.2f, 1.2f));
            exitGlow = set.ExitDoor.Find("Glow")?.GetComponent<SpriteRenderer>();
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
        }

        void Update()
        {
            bool inOffice = walker.set == set;
            float x = walker.transform.position.x;
            bool free = inOffice && current == Task.None && walker.inputEnabled;

            Task here = Task.None;
            if (free && !TypingDone && Mathf.Abs(x - TypeX) < triggerRange) here = Task.Typing;
            if (free && !SigningDone && Mathf.Abs(x - SignX) < triggerRange) here = Task.Signing;
            bool atClosedDoor = free && !AllDone && x > set.WalkMaxX - 0.8f;

            // Bubbles: Edmund at his typewriter, Grimsby at his desk, Edmund at the shut exit.
            if (here == Task.Typing) Say(edmund.transform, typeLine, true);
            else if (here == Task.Signing) Say(grimsby, signLine, true);
            else if (atClosedDoor) Say(edmund.transform, StillToDo(), false);
            else if (shownByMe) { bubble.Hide(); shownByMe = false; }

            // Glows: the one you're at is bright, the next undone one pulses (the hand's Guide).
            Task guide = !TypingDone ? Task.Typing : !SigningDone ? Task.Signing : Task.None;
            SetGlow(typeGlow, current != Task.None || TypingDone ? 0f : here == Task.Typing ? 1f : guide == Task.Typing ? 0.5f : 0f);
            SetGlow(signGlow, current != Task.None || SigningDone ? 0f : here == Task.Signing ? 1f : guide == Task.Signing ? 0.5f : 0f);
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
            float at = t == Task.Typing ? TypeX : SignX;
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
            else signature.Begin(signaturePath, signatureGuide);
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
            if (current != Task.Signing) return;
            docIndex++;
            if (docIndex < documents) { StartCoroutine(NextDocument()); return; }
            SigningDone = true;
            Finish();
        }

        IEnumerator NextDocument()
        {
            yield return new WaitForSeconds(0.3f); // the signed paper flies off, a fresh one drops in
            if (current == Task.Signing) signature.Begin(signaturePath, signatureGuide);
        }

        void OnBlotted() => edmund.SetFace("Surprised");

        void Cancel()
        {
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
            if (!SigningDone) left.Add("Grimsby's papers");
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

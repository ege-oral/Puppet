using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Puppet.Prototype
{
    public enum BalloonKind { Normal, Cursed }
    public enum BalloonState { Hidden, Inflating, Held, Popped, Released, Resisted, Swapping }

    public class Balloon
    {
        public Key key;
        public Key originalKey;
        public Key swapFrom;
        public BalloonKind kind;
        public BalloonState state;
        public double spawnBeat;
        public double popBeat;
        /// <summary>Last grab landed on a beat.</summary>
        public bool perfect;
        /// <summary>Onboarding balloon: never pops, just waits.</summary>
        public bool patient;
        /// <summary>Release phase: this held balloon is the one to let go of now.</summary>
        public bool releaseNow;
        /// <summary>This attempt already swapped this balloon to a new letter for free because of keyboard ghosting.</summary>
        public bool ghostRerolled;
        /// <summary>Double-press letter: tap the key once, then press it again (and hold) to grab it.</summary>
        public bool doubleTap;
        /// <summary>Double-press letter: taps already made this attempt (0 or 1; the second press grabs).</summary>
        public int taps;
        /// <summary>Real time of the first tap (for <see cref="BalloonGame.doubleTapWindow"/>).</summary>
        public float tapTime;
        /// <summary>Mash letter (break out of a cage): pressed over and over, in turn with its neighbour.</summary>
        public bool mash;
        /// <summary>Mash letter: real time of its last counted press (the cap flashes its pressed art).</summary>
        public float mashHitTime = -9f;

        /// <summary>0..1 how inflated (1 = about to pop).</summary>
        public float Progress(double beat) =>
            Mathf.Clamp01((float)((beat - spawnBeat) / Math.Max(0.0001, popBeat - spawnBeat)));
    }

    public enum StepType { Grab, Resist, Swap, Release }

    /// <summary>One self-contained balloon sequence that a world object (shower, stove...) asks for.</summary>
    [Serializable]
    public class TaskSpec
    {
        public string name = "Task";
        [Tooltip("Fixed letters. Empty = a random zig-zag of 'length' letters.")]
        public string[] keys = Array.Empty<string>();
        public int length = 3;
        [Tooltip("Indices (into the letters) that are cursed: DON'T press, let them pop.")]
        public int[] cursedIndices = Array.Empty<int>();
        [Tooltip("Indices (into the letters) that are double-press: tap once, then press again and hold. Ignored on cursed letters and whole words.")]
        public int[] doubleIndices = Array.Empty<int>();
        [Tooltip("Never pop (lesson-1 style). Letting go just deflates back.")]
        public bool patient;
        [Tooltip("Beats until a balloon pops (ignored when patient).")]
        public float beatsPerBalloon = 3f;
        [Tooltip("Completed caps stay lit until every key is let go.")]
        public bool waitForRelease = true;
        [Tooltip("After everything is held, let go of the keys one at a time, in the order shown (bedtime).")]
        public bool releaseAfter;
        [Tooltip("The whole word appears at once on one shared timer: type (and hold) it in order before it pops.")]
        public bool allAtOnce;
        [Tooltip("allAtOnce: beats for the whole word.")]
        public float wordBeats = 4f;
    }

    public class Step
    {
        public StepType type;
        public int balloon;
        public Key swapTo;
        public double startBeat;
    }

    /// <summary>One string = one stage. Difficulty lerps from Start to End as tension fills.</summary>
    [Serializable]
    public class StringStage
    {
        public string name = "BRONZE";
        public Color color = new(0.8f, 0.5f, 0.25f);
        [Tooltip("Tension gained per completed sequence (0.25 = 4 sequences to snap).")]
        public float gainPerSuccess = 0.25f;
        public float beatsStart = 2f, beatsEnd = 1.6f;
        public int lengthStart = 3, lengthEnd = 4;
        [Range(0, 1)] public float cursedChanceStart, cursedChanceEnd;
        [Range(0, 1)] public float swapChanceStart, swapChanceEnd;
        [Tooltip("First sequence of this stage is guaranteed to contain a cursed balloon.")]
        public bool introduceCursed;
        [Tooltip("First sequence of this stage is guaranteed to contain a swap.")]
        public bool introduceSwap;
    }

    /// <summary>
    /// VERSION 1 — Balloon sequence (+ strings, cursed balloons, swaps, escalation).
    /// Grab each letter balloon before it pops and keep holding it. Dark (cursed) balloons
    /// must NOT be pressed. A swap turns a held letter into another one: move that finger
    /// without releasing the rest. Completed sequences fill the string's tension; when it is
    /// full the string snaps. Bronze → Silver → Gold, then Edmund is free.
    /// </summary>
    public class BalloonGame : MonoBehaviour
    {
        public enum Phase { Idle, Waiting, Playing, Success, Failed, Snap, Free }

        [Header("Systems")]
        public BeatClock clock;
        public AudioSource sfx;
        [Tooltip("Optional. Empty = looping metronome at 'bpm'.")]
        public AudioClip music;

        [Header("Tempo")]
        public float bpm = 75f;
        [Tooltip("Hear the metronome tick (off: it still keeps the beat silently).")]
        public bool metronomeSound = false;
        public float countInBeats = 4f;
        public float pauseBeatsAfterFail = 2f;
        public float snapPauseBeats = 3f;
        [Tooltip("Beats the success shine plays before the caps fly off and the next sequence comes.")]
        public float successShineBeats = 1f;

        [Header("Sequence")]
        [Tooltip("Never more than this many keys held at once (keyboard ghosting).")]
        public int maxHeld = 4;
        [Tooltip("Minimum horizontal distance (in key widths) between consecutive letters.")]
        public float minJump = 3f;
        [Tooltip("Extra attempts after the first failure.")]
        public int retries = 2;
        [Tooltip("Tension lost per failed attempt.")]
        public float failPenalty = 0.1f;

        [Header("Strings (stages)")]
        public List<StringStage> stages = new()
        {
            new StringStage
            {
                name = "BRONZE", color = new Color(0.8f, 0.5f, 0.25f), gainPerSuccess = 0.25f,
                beatsStart = 2f, beatsEnd = 1.6f, lengthStart = 3, lengthEnd = 4,
                cursedChanceStart = 0.2f, cursedChanceEnd = 0.35f, introduceCursed = true,
            },
            new StringStage
            {
                name = "SILVER", color = new Color(0.8f, 0.83f, 0.88f), gainPerSuccess = 0.25f,
                beatsStart = 1.7f, beatsEnd = 1.35f, lengthStart = 3, lengthEnd = 4,
                cursedChanceStart = 0.25f, cursedChanceEnd = 0.3f,
                swapChanceStart = 0.35f, swapChanceEnd = 0.6f, introduceSwap = true,
            },
            new StringStage
            {
                name = "GOLD", color = new Color(1f, 0.8f, 0.3f), gainPerSuccess = 0.2f,
                beatsStart = 1.4f, beatsEnd = 1f, lengthStart = 4, lengthEnd = 5,
                cursedChanceStart = 0.3f, cursedChanceEnd = 0.4f,
                swapChanceStart = 0.5f, swapChanceEnd = 0.7f,
            },
        };

        [Header("Wrong press feedback")]
        [Range(0f, 1f)] public float wrongPressShake = 0.6f;

        [Header("On-beat grabs")]
        [Tooltip("Seconds from a beat that still count as PERFECT (generous for WebGL audio latency).")]
        public float perfectWindow = 0.09f;
        [Tooltip("Extra string tension per PERFECT grab.")]
        public float perfectTensionBonus = 0.02f;

        [Header("Onboarding (taught by doing, no text)")]
        [Tooltip("Start with the two lessons. Off = old flow (SPACE to start), handy for testing.")]
        public bool onboarding = true;
        [Tooltip("Lesson 1: patient balloons that never pop. Let go and the cap deflates back.")]
        public string[] lessonOneKeys = { "F", "J", "D" };
        [Tooltip("Lesson 2: first balloons that can pop, slowly. Unlimited retries.")]
        public int lessonTwoLength = 3;
        public float lessonTwoBeats = 3f;
        [Tooltip("After a sequence: letting go starts the next one; holding on auto-continues after this many beats.")]
        public float autoReleaseBeats = 1.5f;
        [Tooltip("Beats after the ending before the 'play again' balloon appears.")]
        public float restartDelayBeats = 3f;

        /// <summary>0 = normal play, 1 = lesson 1 (press &amp; hold), 2 = lesson 2 (pops).</summary>
        public int Lesson { get; private set; }

        [Header("Driven from outside (apartment tasks)")]
        [Tooltip("Something else (e.g. ApartmentGame) starts sequences with RunTask. No lessons, no SPACE start, no strings.")]
        public bool externalControl;

        TaskSpec task;
        public bool InTask => task != null;
        public TaskSpec CurrentTask => task;
        public event Action<TaskSpec> TaskSucceeded;
        public event Action<TaskSpec> TaskFailed;

        [Header("Double-press letters")]
        [Tooltip("Seconds allowed between the two presses of a double-press letter. Too slow: the first tap is forgotten (press twice again). 0 = only the balloon's own timer.")]
        public float doubleTapWindow = 0.6f;
        /// <summary>The first press of a double-press letter landed (the second one grabs it).</summary>
        public event Action<Balloon> BalloonTapped;

        /// <summary>Run one task sequence (shower, coffee...). Retries on failure until it succeeds.</summary>
        public void RunTask(TaskSpec spec)
        {
            task = spec;
            Lesson = 0;
            taskFailsInARow = 0;
            pendingFreshTask = false;
            BuildTask(spec);

            // Caps that can pop grow on the beat: if the beat isn't going yet (no key pressed so far
            // today, a dev skip...), they'd sit tiny and never grow. Start it now. Patient (lesson)
            // caps don't need it: there, the first press starts the music.
            if (!spec.patient) StartMusic();
            StartAttempt(clock.IsRunning ? Math.Ceiling(Beat + 0.25) : double.MinValue);
        }

        /// <summary>The task's letters and steps (random ones unless the task names its letters).</summary>
        void BuildTask(TaskSpec spec)
        {
            SequenceNumber++;
            Attempt = 1;
            pendingNewSequence = false;
            balloons.Clear();
            steps.Clear();

            var keys = new List<Key>();
            foreach (var name in spec.keys ?? Array.Empty<string>())
                if (Enum.TryParse(name, true, out Key k) && keyX.ContainsKey(k) && !keys.Contains(k)) keys.Add(k);
            if (keys.Count == 0) keys = ZigZag(Mathf.Max(1, spec.length));

            // Never ask for a chord this keyboard is known to ghost on.
            // (Not for real words: swapping a letter would misspell them.)
            var heldSoFar = new List<Key>();
            for (int i = 0; i < keys.Count && !spec.allAtOnce; i++)
            {
                bool cursedKey = spec.cursedIndices != null && Array.IndexOf(spec.cursedIndices, i) >= 0;
                if (cursedKey) continue;
                if (KeyGhosting.IsBlocked(heldSoFar, keys[i]))
                {
                    var alt = ReplacementKey(keys[i], heldSoFar, keys, heldSoFar);
                    if (alt.HasValue) keys[i] = alt.Value;
                }
                heldSoFar.Add(keys[i]);
            }
            if (!spec.allAtOnce) MakeChordSafe(keys, spec.cursedIndices);

            for (int i = 0; i < keys.Count; i++)
            {
                bool cursed = spec.cursedIndices != null && Array.IndexOf(spec.cursedIndices, i) >= 0;
                bool dbl = !cursed && !spec.allAtOnce && spec.doubleIndices != null && Array.IndexOf(spec.doubleIndices, i) >= 0;
                balloons.Add(new Balloon
                {
                    key = keys[i], originalKey = keys[i], state = BalloonState.Hidden,
                    kind = cursed ? BalloonKind.Cursed : BalloonKind.Normal,
                    patient = spec.patient && !cursed,
                    doubleTap = dbl,
                });
                steps.Add(new Step { type = cursed ? StepType.Resist : StepType.Grab, balloon = i });
            }
            if (spec.releaseAfter)
            {
                // Then let go of them one by one, in a shuffled order.
                var order = new List<int>();
                for (int i = 0; i < balloons.Count; i++) if (balloons[i].kind == BalloonKind.Normal) order.Add(i);
                for (int i = order.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
                foreach (int i in order) steps.Add(new Step { type = StepType.Release, balloon = i });
            }
        }

        /// <summary>A held key was let go during lesson 1: the cap went back to waiting.</summary>
        public event Action<Balloon> BalloonLetGo;

        /// <summary>A sequence was fully grabbed (fires before the success shine).</summary>
        public event Action SequenceCompleted;
        /// <summary>The held caps were let go after a success (they fly off now).</summary>
        public event Action SequenceCleared;

        [Tooltip("A DON'T letter stays up this share of a normal letter's time (lower = it comes and goes faster).")]
        [Range(0.2f, 1f)] public float cursedTimeScale = 0.5f;

        [Tooltip("Tasks: after the whole sequence is held, keeping it held this long also completes it (no need to let go).")]
        public float holdToFinishSeconds = 1.5f;
        float successSince = -1f;

        public int Perfects { get; private set; }

        [Header("Embedding")]
        [Tooltip("ENTER reloads the active scene. Turned off when the story (Kukla) runs this scene additively.")]
        public bool restartOnEnter = true;

        public event Action<Balloon> BalloonPopped;
        public event Action<Balloon> BalloonGrabbed;
        public event Action<Balloon> BalloonSpawned;
        public event Action<Balloon> BalloonResisted;
        public event Action<Balloon> SwapStarted;
        /// <summary>Arg: index of the stage whose string just snapped.</summary>
        public event Action<int> StringSnapped;
        /// <summary>A letter that is neither the live target nor already held. No penalty, feedback only.</summary>
        public event Action<Key> WrongKey;

        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public IReadOnlyList<Balloon> Balloons => balloons;
        /// <summary>Index of the balloon that sits in the middle of the row.</summary>
        public int LayoutIndex { get; private set; }
        public Step CurrentStep => stepIndex < steps.Count ? steps[stepIndex] : null;
        public bool CurrentStepStarted { get; private set; }
        public int Attempt { get; private set; } = 1;
        public int MaxAttempts => retries + 1;
        public int SequenceNumber { get; private set; }
        public int Completed { get; private set; }
        public int Abandoned { get; private set; }
        public int StageIndex { get; private set; }
        public StringStage Stage => stages[Mathf.Clamp(StageIndex, 0, stages.Count - 1)];
        public float Tension { get; private set; }
        public string FailReason { get; private set; } = "";
        public double NextStartBeat { get; private set; }
        public double Beat => clock != null && clock.IsRunning ? clock.Beat : 0;
        public float BeatsPerBalloon => Mathf.Lerp(Stage.beatsStart, Stage.beatsEnd, Tension);

        readonly List<Balloon> balloons = new();
        readonly List<Step> steps = new();
        int stepIndex;
        bool pendingNewSequence;
        bool pendingFreshTask;
        int taskFailsInARow;
        [Tooltip("A task that fails this many times in a row deals completely fresh letters (a guaranteed way out of any letters this keyboard can't play).")]
        public int freshLettersAfterFails = 3;
        bool firstSequenceOfStage = true;
        double successEndBeat;
        int currentLength;
        AudioClip grabClip, popClip, successClip, spawnClip, wrongClip, resistClip, swapClip, snapClip;

        static readonly Dictionary<Key, float> keyX = new();

        /// <summary>Letters only, positioned like the on-screen typewriter keyboard (PuppetGame.KeyboardLayout).</summary>
        static void EnsureKeyX()
        {
            if (keyX.Count > 0) return;
            var rows = PuppetGame.KeyboardLayout.Rows;
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                keyX[rows[r][c]] = c + PuppetGame.KeyboardLayout.RowOffsets[r];
        }

        /// <summary>Every letter a balloon can ask for (for the editor's chord simulator).</summary>
        public static IReadOnlyCollection<Key> BalloonKeys { get { EnsureKeyX(); return keyX.Keys; } }

        void Awake()
        {
            EnsureKeyX();

            grabClip = ProceduralAudio.Blip(660f, 0.35f, 0.08f);
            spawnClip = ProceduralAudio.Blip(440f, 0.12f, 0.05f);
            popClip = ProceduralAudio.Pop();
            successClip = ProceduralAudio.Arpeggio(660f);
            wrongClip = ProceduralAudio.Blip(110f, 0.45f, 0.14f);
            resistClip = ProceduralAudio.Blip(330f, 0.25f, 0.18f);
            swapClip = ProceduralAudio.Arpeggio(990f, 0.2f);
            snapClip = ProceduralAudio.Pop(1f);

            // Held keys play a sustained chord. Added at runtime so existing scenes get it too.
            var music = GetComponent<HoldMusic>();
            if (music == null) music = gameObject.AddComponent<HoldMusic>();
            if (music.game == null) music.game = this;
        }

        // ---------- Input edges ----------

        // Own edge detection (compare with last frame) instead of wasPressedThisFrame:
        // same result for players, and it also works with simulated/stepped input.
        readonly HashSet<Key> downLastFrame = new();
        Keyboard kbNow;
        bool Pressed(Key k) => kbNow[k].isPressed && !downLastFrame.Contains(k);

        // Input buffer. A press only exists for one frame as an edge, so a letter hit a hair before
        // its balloon shows (anticipating the beat), in the same frame as another letter, or out of
        // order inside a word used to be thrown away: the key was down but "didn't register".
        // Instead every press stays "fresh" (with its time) until a balloon uses it or the key is let go.
        readonly Dictionary<Key, float> freshPress = new();
        [Header("Input buffer")]
        [Tooltip("A letter pressed up to this many seconds before its balloon appears still grabs it.")]
        public float earlyPressGrace = 0.2f;
        /// <summary>Real time the current balloon (or the whole word) became visible.</summary>
        float shownAt;

        void TrackPresses()
        {
            foreach (var k in keyX.Keys)
            {
                if (!kbNow[k].isPressed) freshPress.Remove(k);
                else if (!downLastFrame.Contains(k)) freshPress[k] = Time.unscaledTime;
            }
        }

        /// <summary>The key is down and its press hasn't been used yet, and it isn't a stale hold from before the balloon showed.</summary>
        bool GrabbedNow(Key k) =>
            kbNow[k].isPressed && freshPress.TryGetValue(k, out float t) && t >= shownAt - earlyPressGrace;

        /// <summary>A letter of the visible word that is still waiting for its turn (pressing it early is fine).</summary>
        bool IsUpcomingWordLetter(Key k)
        {
            if (task == null || !task.allAtOnce) return false;
            foreach (var b in balloons)
                if (b.state == BalloonState.Inflating && b.key == k) return true;
            return false;
        }

        // Seed with keys already down (e.g. Enter still held after a restart).
        void Start()
        {
            kbNow = Keyboard.current;
            LateUpdate();
            if (externalControl) return;
            if (GameFlow.SkipLessons)
            {
                // Coming from the apartment: the lessons were the morning routine. Straight to the strings.
                GameFlow.SkipLessons = false;
                Begin();
            }
            else if (onboarding) StartLessonOne();
        }

        // ---------- Onboarding ----------

        /// <summary>Lesson 1: the first letter is already waiting. No music yet: your first press starts it.</summary>
        void StartLessonOne()
        {
            Lesson = 1;
            SequenceNumber = 1;
            Attempt = 1;
            balloons.Clear();
            steps.Clear();
            foreach (var name in lessonOneKeys)
            {
                if (!Enum.TryParse(name, true, out Key k) || !keyX.ContainsKey(k)) continue;
                balloons.Add(new Balloon { key = k, originalKey = k, state = BalloonState.Hidden, patient = true });
                steps.Add(new Step { type = StepType.Grab, balloon = balloons.Count - 1 });
            }
            StartAttempt(double.MinValue);
        }

        /// <summary>Start the beat now (performances need it before the first key is pressed).</summary>
        public void EnsureMusic() => StartMusic();

        void StartMusic()
        {
            if (clock.IsRunning) return;
            clock.bpm = bpm;
            if (music != null) clock.Play(music, true);
            else clock.Play(ProceduralAudio.MetronomeBar(bpm), true);
            clock.SetVolume(music != null || metronomeSound ? 1f : 0f); // the tick only keeps time: silent unless asked for
        }

        /// <summary>Lesson 1 let-go: that cap deflates back to waiting, later ones vanish. No failure.</summary>
        void Regress(int balloonIndex)
        {
            foreach (var rb in balloons) rb.releaseNow = false; // back to grabbing: no "let go" cue stays armed
            for (int j = balloonIndex; j < balloons.Count; j++)
            {
                var b = balloons[j];
                if (j == balloonIndex)
                {
                    b.state = BalloonState.Inflating;
                    BalloonLetGo?.Invoke(b);
                }
                else if (b.state != BalloonState.Hidden)
                {
                    if (b.state == BalloonState.Held) BalloonLetGo?.Invoke(b);
                    b.state = BalloonState.Hidden;
                }
            }
            for (int s = 0; s < steps.Count; s++)
            {
                if (steps[s].balloon != balloonIndex) continue;
                stepIndex = s;
                break;
            }
            CurrentStepStarted = true;
            LayoutIndex = balloonIndex;
            sfx.pitch = 0.7f;
            sfx.PlayOneShot(spawnClip, 0.8f);
        }

        bool AnyHeldDown()
        {
            foreach (var b in balloons)
                if (b.state == BalloonState.Held && kbNow[b.key].isPressed) return true;
            return false;
        }

        /// <summary>After a completed sequence: what comes next (lesson 2, the strings, or more of the same).</summary>
        void AfterSuccess(double beat)
        {
            ReleaseHeld();
            if (task != null)
            {
                var done = task;
                task = null;
                CurrentPhase = Phase.Idle; // hand control back to whoever started the task
                TaskSucceeded?.Invoke(done);
                return;
            }
            NextStartBeat = Math.Ceiling(beat + 0.5);
            CurrentPhase = Phase.Waiting;
            pendingNewSequence = true;

            if (Lesson == 1)
            {
                Lesson = 2;
            }
            else if (Lesson == 2)
            {
                Lesson = 0;
                StageIndex = 0;
                Tension = 0f;
                currentLength = Stage.lengthStart;
                firstSequenceOfStage = true;
            }
            else
            {
                currentLength++;
            }
        }

        void LateUpdate()
        {
            if (kbNow == null) return;
            downLastFrame.Clear();
            foreach (var k in KeyLayout.AllKeys) if (kbNow[k].isPressed) downLastFrame.Add(k);
            if (kbNow.spaceKey.isPressed) downLastFrame.Add(Key.Space);
            if (kbNow.enterKey.isPressed) downLastFrame.Add(Key.Enter);
        }

        // ---------- Loop ----------

        void Update()
        {
            var kb = kbNow = Keyboard.current;
            if (kb == null) return;
            TrackPresses();
            if (Mashing) { TickMash(); return; }

            if (restartOnEnter && Pressed(Key.Enter))
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            double beat = Beat;

            switch (CurrentPhase)
            {
                case Phase.Idle:
                    if (!externalControl && Pressed(Key.Space)) Begin();
                    break;

                case Phase.Waiting:
                case Phase.Failed:
                    if (beat >= NextStartBeat)
                    {
                        if (pendingFreshTask && task != null)
                        {
                            // Stuck on the same letters: deal fresh ones (a way out of any impossible chord).
                            pendingFreshTask = false;
                            BuildTask(task);
                        }
                        if (pendingNewSequence) DealNewSequence();
                        StartAttempt(NextStartBeat);
                    }
                    break;

                case Phase.Playing:
                    successSince = -1f;
                    TickPlaying(beat);
                    break;

                case Phase.Success:
                    // Lesson 1 teaches letting go: the caps stay lit until every key is released.
                    // Afterwards: letting go sends them off (next sequence on the next beat);
                    // holding on auto-continues so the flow never stalls.
                    bool released = !AnyHeldDown();
                    bool mustRelease = Lesson == 1 || (task != null && task.waitForRelease);
                    // Tasks: holding the finished chord for a moment counts too (you don't have to let go).
                    if (successSince < 0f) successSince = Time.time;
                    bool heldLongEnough = task != null && Time.time - successSince >= holdToFinishSeconds;
                    bool done = mustRelease
                        ? released || heldLongEnough
                        : heldLongEnough || (beat >= successEndBeat && released) || beat >= successEndBeat + autoReleaseBeats;
                    if (done) AfterSuccess(beat);
                    break;

                case Phase.Free:
                    // Play again = press the balloon that shows up. No text.
                    if (balloons.Count == 0 && beat >= NextStartBeat)
                    {
                        var k = ZigZag(1)[0];
                        balloons.Add(new Balloon { key = k, originalKey = k, state = BalloonState.Inflating, patient = true });
                        LayoutIndex = 0;
                        BalloonSpawned?.Invoke(balloons[0]);
                    }
                    else if (balloons.Count == 1 && Pressed(balloons[0].key))
                    {
                        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    }
                    break;

                case Phase.Snap:
                    if (beat >= successEndBeat) ReleaseHeld();
                    if (beat >= NextStartBeat)
                    {
                        if (StageIndex >= stages.Count - 1)
                        {
                            ReleaseHeld();
                            balloons.Clear();
                            steps.Clear();
                            NextStartBeat = beat + restartDelayBeats;
                            CurrentPhase = Phase.Free;
                            break;
                        }
                        StageIndex++;
                        Tension = 0f;
                        firstSequenceOfStage = true;
                        currentLength = Stage.lengthStart;
                        pendingNewSequence = true;
                        NextStartBeat = Math.Ceiling(beat + 0.5);
                        CurrentPhase = Phase.Waiting;
                    }
                    break;
            }
        }

        /// <summary>Abandon the running task (the player walked away): its balloons float off,
        /// no success or failure is reported, control goes back to whoever started it.</summary>
        public void CancelTask()
        {
            if (task == null) return;
            foreach (var b in balloons)
                if (b.state is BalloonState.Held or BalloonState.Inflating or BalloonState.Swapping or BalloonState.Resisted)
                    b.state = BalloonState.Released;
            SequenceCleared?.Invoke();
            task = null;
            pendingNewSequence = false;
            CurrentPhase = Phase.Idle;
        }

        /// <summary>Fail the running task from outside (e.g. the accordion runs out of air): the newest
        /// live balloon pops, and the same letters come back after the usual pause, like any pop.</summary>
        public bool ForceFail(string reason)
        {
            if (task == null || CurrentPhase != Phase.Playing) return false;
            Balloon culprit = null;
            foreach (var b in balloons)
                if (b.state is BalloonState.Held or BalloonState.Inflating or BalloonState.Swapping) culprit = b;
            culprit ??= balloons[steps[stepIndex].balloon];
            Fail(culprit, reason);
            return true;
        }

        /// <summary>Dev cheat: the running task counts as done, as if every letter was held (same
        /// success path, so whoever started it reacts normally). False if no task is running.</summary>
        public bool DevSolve()
        {
            if (task == null) return false;
            foreach (var b in balloons)
                if (b.kind == BalloonKind.Normal && b.state is BalloonState.Hidden or BalloonState.Inflating or BalloonState.Swapping)
                    b.state = BalloonState.Held;
            SequenceCompleted?.Invoke();
            GameEvents.Raise(Judgement.Perfect);
            AfterSuccess(Beat);
            return true;
        }

        /// <summary>Dev cheat: start the running task over from its first letter. False if none is running.</summary>
        public bool DevRestart()
        {
            if (task == null) return false;
            var t = task;
            CancelTask();
            RunTask(t);
            return true;
        }

        void ReleaseHeld()
        {
            bool any = false;
            foreach (var b in balloons)
            {
                if (b.state is not (BalloonState.Held or BalloonState.Resisted)) continue; // resisted DON'Ts leave with the row
                b.state = BalloonState.Released;
                any = true;
            }
            if (any) SequenceCleared?.Invoke();
        }

        void Begin()
        {
            clock.bpm = bpm;
            if (music != null) clock.Play(music, true);
            else clock.Play(ProceduralAudio.MetronomeBar(bpm), true);
            clock.SetVolume(music != null || metronomeSound ? 1f : 0f); // the tick only keeps time: silent unless asked for

            StageIndex = 0;
            Tension = 0f;
            currentLength = Stage.lengthStart;
            firstSequenceOfStage = true;
            DealNewSequence();
            NextStartBeat = countInBeats;
            CurrentPhase = Phase.Waiting;
        }

        void StartAttempt(double startBeat)
        {
            foreach (var b in balloons)
            {
                b.key = b.originalKey;
                b.state = BalloonState.Hidden;
                b.releaseNow = false;
                b.ghostRerolled = false;
                b.taps = 0;
            }
            stepIndex = 0;
            LayoutIndex = 0;
            CurrentStepStarted = false;
            steps[0].startBeat = startBeat;
            CurrentPhase = Phase.Playing;
        }

        void TickPlaying(double beat)
        {
            // 1) Every grabbed balloon must stay held. (Lesson 1: letting go just deflates it back.)
            for (int i = 0; i < balloons.Count; i++)
            {
                var b = balloons[i];
                if (b.state != BalloonState.Held || kbNow[b.key].isPressed || b.releaseNow) continue;
                if (b.patient) Regress(i);
                else Fail(b, "Let go!");
                return;
            }

            var step = steps[stepIndex];
            var cur = balloons[step.balloon];

            // 2) Wrong letters: feedback only.
            Key target = step.type == StepType.Swap ? step.swapTo : cur.key;
            foreach (var k in keyX.Keys)
            {
                if (k == target || !Pressed(k) || IsHeldOrSwapping(k) || IsUpcomingWordLetter(k)) continue;
                sfx.pitch = 1f;
                sfx.PlayOneShot(wrongClip);
                ScreenShake.Add(wrongPressShake);
                WrongKey?.Invoke(k);
            }

            // 3) Start the current step on its beat.
            if (!CurrentStepStarted)
            {
                if (beat < step.startBeat) return;
                CurrentStepStarted = true;
                // Words show every letter at once, so the clock for "pressed too early" starts with the word.
                if (!(task != null && task.allAtOnce) || stepIndex == 0) shownAt = Time.unscaledTime;
                if (task != null && task.allAtOnce)
                {
                    // The whole word pops up together, all on one timer.
                    if (stepIndex == 0)
                    {
                        double spawn = Math.Max(step.startBeat, beat);
                        foreach (var b in balloons)
                        {
                            b.spawnBeat = spawn;
                            b.popBeat = spawn + task.wordBeats;
                            b.state = BalloonState.Inflating;
                            BalloonSpawned?.Invoke(b);
                        }
                        LayoutIndex = 0;
                        sfx.pitch = 1f;
                        sfx.PlayOneShot(spawnClip);
                    }
                    goto resolve;
                }
                cur.spawnBeat = Math.Max(step.startBeat, beat);
                cur.popBeat = cur.patient ? double.MaxValue
                    : cur.spawnBeat + (task != null ? task.beatsPerBalloon : Lesson == 2 ? lessonTwoBeats : BeatsPerBalloon)
                      * (cur.kind == BalloonKind.Cursed ? cursedTimeScale : 1f); // DON'Ts flash by

                if (step.type == StepType.Release)
                {
                    cur.releaseNow = true;
                    cur.popBeat = double.MaxValue; // calm: no timer, just don't let go of the wrong one
                    LayoutIndex = step.balloon;
                    sfx.pitch = 0.8f;
                    sfx.PlayOneShot(spawnClip, 0.5f);
                }
                else if (step.type == StepType.Swap)
                {
                    cur.swapFrom = cur.key;
                    cur.key = step.swapTo;
                    cur.state = BalloonState.Swapping;
                    sfx.pitch = 1f;
                    sfx.PlayOneShot(swapClip);
                    SwapStarted?.Invoke(cur);
                }
                else
                {
                    cur.state = BalloonState.Inflating;
                    LayoutIndex = step.balloon;
                    sfx.pitch = 1f;
                    sfx.PlayOneShot(spawnClip);
                    BalloonSpawned?.Invoke(cur);
                }
            }

            resolve:
            // 4) Resolve it.
            switch (step.type)
            {
                case StepType.Grab:
                case StepType.Swap:
                {
                    bool needsTwo = cur.doubleTap && step.type == StepType.Grab;
                    // Double-press: the second press came too late, so the first tap is forgotten.
                    if (needsTwo && cur.taps > 0 && doubleTapWindow > 0f && Time.unscaledTime - cur.tapTime > doubleTapWindow)
                    {
                        cur.taps = 0;
                        BalloonTapped?.Invoke(cur);
                    }
                    // Lesson 1: a key that's still held from before counts (no lift-and-repress).
                    if (GrabbedNow(cur.key) || (cur.patient && !needsTwo && kbNow[cur.key].isPressed))
                    {
                        freshPress.Remove(cur.key); // this press is used up
                        if (needsTwo && cur.taps == 0)
                        {
                            // First tap: a light tick. Let go and press again to grab it.
                            cur.taps = 1;
                            cur.tapTime = Time.unscaledTime;
                            StartMusic();
                            sfx.pitch = 1.35f;
                            sfx.PlayOneShot(grabClip, 0.3f);
                            BalloonTapped?.Invoke(cur);
                            break;
                        }
                        cur.taps = 0;
                        // The very first press starts the music.
                        bool clockWasRunning = clock.IsRunning;
                        StartMusic();

                        // PERFECT = landed close to any beat (needs the beat to be running).
                        double offBeat = Math.Abs(beat - Math.Round(beat)) * (60.0 / bpm);
                        cur.perfect = clockWasRunning && !cur.patient && offBeat <= perfectWindow;
                        if (cur.perfect)
                        {
                            Perfects++;
                            Tension = Mathf.Min(0.99f, Tension + perfectTensionBonus); // snapping only on completion
                        }

                        cur.state = BalloonState.Held;
                        sfx.pitch = 1f;
                        sfx.PlayOneShot(grabClip, 0.4f);
                        BalloonGrabbed?.Invoke(cur);
                        GameEvents.Raise(cur.perfect ? Judgement.Perfect : Judgement.Good);
                        Advance(beat);
                    }
                    else if (beat >= cur.popBeat)
                    {
                        // Words: a timeout is just too slow (swapping a letter would misspell them).
                        if (!(task != null && task.allAtOnce) && ForgiveGhost(cur, step, beat)) break;
                        Fail(cur, step.type == StepType.Swap ? "Too slow!" : "Pop!");
                    }
                    break;
                }

                case StepType.Release:
                    if (!kbNow[cur.key].isPressed)
                    {
                        cur.releaseNow = false;
                        cur.state = BalloonState.Released; // floats away
                        sfx.pitch = 0.75f;
                        sfx.PlayOneShot(grabClip, 0.35f);
                        BalloonLetGo?.Invoke(cur);
                        Advance(beat);
                    }
                    break;

                case StepType.Resist:
                    // Holding it counts too, not just a fresh press.
                    if (kbNow[cur.key].isPressed)
                    {
                        Fail(cur, "You obeyed!");
                    }
                    else if (beat >= cur.popBeat)
                    {
                        cur.state = BalloonState.Resisted;
                        sfx.pitch = 1f;
                        sfx.PlayOneShot(resistClip);
                        BalloonResisted?.Invoke(cur);
                        Advance(beat);
                    }
                    break;
            }
        }

        void Advance(double beat)
        {
            stepIndex++;
            CurrentStepStarted = false;

            if (stepIndex < steps.Count)
            {
                // Next step on the next beat (at least a quarter beat away).
                // Lesson 1 doesn't wait for the beat: the next letter shows up right away.
                var curBalloon = balloons[steps[stepIndex - 1].balloon];
                steps[stepIndex].startBeat = curBalloon.patient || (task != null && task.allAtOnce) ? double.MinValue
                    : curBalloon.kind == BalloonKind.Cursed ? Math.Ceiling((beat + 0.1) * 2.0) / 2.0 // after a DON'T: the next half beat
                    : Math.Ceiling(beat + 0.25);
                return;
            }

            // Sequence complete.
            // The held chord swells instead of a separate jingle (HoldMusic).
            SequenceCompleted?.Invoke();
            GameEvents.Raise(Judgement.Perfect);
            successEndBeat = beat + successShineBeats;
            if (Lesson > 0 || task != null)
            {
                CurrentPhase = Phase.Success; // lessons don't touch the strings
                return;
            }

            Completed++;
            firstSequenceOfStage = false;
            Tension = Mathf.Clamp01(Tension + Stage.gainPerSuccess);

            if (Tension >= 1f)
            {
                sfx.PlayOneShot(snapClip);
                ScreenShake.Add(1f);
                StringSnapped?.Invoke(StageIndex);
                GameEvents.RaiseStringCut(StageIndex);
                NextStartBeat = Math.Ceiling(beat) + snapPauseBeats;
                CurrentPhase = Phase.Snap;
            }
            else
            {
                CurrentPhase = Phase.Success;
            }
        }

        // ---------- Mash: two neighbouring letters, pressed in turn, fast (breaking out of a cage) ----------

        /// <summary>A mash round is running (the usual letters are paused).</summary>
        public bool Mashing { get; private set; }
        /// <summary>Counted presses so far (drains when the player stops).</summary>
        public float MashProgress { get; private set; }
        public int MashNeeded { get; private set; }
        /// <summary>Which of the two letters counts next (-1: either, to start).</summary>
        public int MashNext { get; private set; } = -1;
        /// <summary>A press that counted (for the keyboard / cage feedback).</summary>
        public event Action<Balloon> MashPressed;
        Action mashDone;
        float mashDrain;

        /// <summary>
        /// Two letter caps the player presses in turn, quickly, <paramref name="presses"/> times; stopping
        /// lets the count drain. Same caps, keys and sounds as every other letter. Done: both fly off.
        /// </summary>
        public void RunMash(Key a, Key b, int presses, float drainPerSecond, Action done)
        {
            task = null;
            Lesson = 0;
            pendingNewSequence = pendingFreshTask = false;
            SequenceNumber++;
            balloons.Clear();
            steps.Clear();
            foreach (var k in new[] { a, b })
                balloons.Add(new Balloon { key = k, originalKey = k, state = BalloonState.Inflating, patient = true, mash = true });
            LayoutIndex = 0;
            MashNeeded = Mathf.Max(2, presses);
            MashProgress = 0f;
            MashNext = -1;
            mashDrain = drainPerSecond;
            mashDone = done;
            Mashing = true;
            shownAt = Time.unscaledTime;
            foreach (var bl in balloons) BalloonSpawned?.Invoke(bl);
        }

        /// <summary>Stop a mash round without finishing it (the caps just go).</summary>
        public void CancelMash()
        {
            if (!Mashing) return;
            Mashing = false;
            mashDone = null;
            foreach (var bl in balloons) bl.state = BalloonState.Hidden;
        }

        void TickMash()
        {
            for (int i = 0; i < balloons.Count && i < 2; i++)
            {
                var bl = balloons[i];
                if (!Pressed(bl.key)) continue;
                if (MashNext >= 0 && i != MashNext) continue; // the same key twice doesn't count
                MashProgress += 1f;
                MashNext = 1 - i;
                bl.mashHitTime = Time.unscaledTime;
                sfx.pitch = Mathf.Lerp(0.9f, 1.35f, MashProgress / MashNeeded);
                sfx.PlayOneShot(grabClip, 0.4f);
                MashPressed?.Invoke(bl);
            }
            MashProgress = Mathf.Max(0f, MashProgress - mashDrain * Time.deltaTime);
            if (MashProgress < MashNeeded) return;

            // Out: both caps fly off like a finished sequence.
            Mashing = false;
            foreach (var bl in balloons) bl.state = BalloonState.Released;
            sfx.pitch = 1f;
            var done = mashDone;
            mashDone = null;
            done?.Invoke();
        }

        // ---------- Keyboard ghosting ----------

        /// <summary>
        /// A letter timed out without ever being pressed while 3+ other letters were down: most
        /// likely the keyboard couldn't report it (ghosting), not the player. Remember the
        /// combination (never asked again on this machine) and, the first time per attempt, move the
        /// balloon to a different letter with a fresh timer instead of failing: no pop, no lost
        /// tension, no used retry. Returns true when the fail was forgiven.
        /// </summary>
        bool ForgiveGhost(Balloon missed, Step step, double beat)
        {
            if (missed.patient) return false;

            // What the keyboard actually reports as down right now (held caps, a swap's old key...).
            var held = new List<Key>();
            foreach (var k in keyX.Keys)
                if (kbNow[k].isPressed) held.Add(k);
            if (held.Count < KeyGhosting.MinHeldForGhost) return false;

            KeyGhosting.Suspect(held, missed.key); // saved for good only if it happens again
            var used = new List<Key>();
            foreach (var b in balloons) { used.Add(b.originalKey); used.Add(b.key); }
            var chord = new List<Key>(held);
            foreach (var b in balloons)
                if (b != missed && b.kind == BalloonKind.Normal && !chord.Contains(b.key)) chord.Add(b.key);
            var alt = ReplacementKey(missed.key, held, used, chord);
            if (!alt.HasValue) return false;

            if (missed.ghostRerolled)
            {
                // Already forgave this one: a real fail now, but the retry gets the safe letter.
                if (step.type == StepType.Grab) missed.originalKey = alt.Value; // StartAttempt resets key = originalKey
                else step.swapTo = alt.Value;
                return false;
            }

            missed.ghostRerolled = true;
            missed.taps = 0;
            double duration = missed.popBeat - missed.spawnBeat;
            missed.key = alt.Value;
            missed.spawnBeat = beat;
            missed.popBeat = beat + duration;
            shownAt = Time.unscaledTime;
            sfx.pitch = 1f;
            sfx.PlayOneShot(swapClip);
            if (step.type == StepType.Swap)
            {
                step.swapTo = alt.Value;
                SwapStarted?.Invoke(missed);
            }
            else
            {
                missed.originalKey = alt.Value; // retries keep the safe letter too
                BalloonSpawned?.Invoke(missed);
            }
            return true;
        }

        /// <summary>A key close to <paramref name="original"/> (keeps the hand shape) that isn't used and
        /// isn't known to ghost with <paramref name="held"/>. With <paramref name="chord"/> (every key that
        /// will be down together with it), it must also keep that whole chord pressable in any order.</summary>
        static Key? ReplacementKey(Key original, List<Key> held, List<Key> used, List<Key> chord = null)
        {
            EnsureKeyX();
            var options = new List<Key>();
            var test = new List<Key>();
            foreach (var k in keyX.Keys)
            {
                if (k == original || used.Contains(k) || held.Contains(k) || KeyGhosting.IsBlocked(held, k)) continue;
                options.Add(k);
            }
            if (chord != null)
            {
                var safe = new List<Key>();
                foreach (var k in options)
                {
                    test.Clear();
                    foreach (var c in chord) if (c != original) test.Add(c);
                    test.Add(k);
                    if (KeyGhosting.IsSafeChord(test)) safe.Add(k);
                }
                if (safe.Count > 0) options = safe;
            }
            if (options.Count == 0) return null;
            float x0 = keyX.TryGetValue(original, out var ox) ? ox : 0f;
            options.Sort((a, b) => Mathf.Abs(keyX[a] - x0).CompareTo(Mathf.Abs(keyX[b] - x0)));
            return options[UnityEngine.Random.Range(0, Mathf.Min(4, options.Count))];
        }

        /// <summary>
        /// The letters to hold (everything but the cursed ones) end up down together, so they must work
        /// as one chord in any press order. Swap out any letter the others would block.
        /// </summary>
        public static void MakeChordSafe(List<Key> keys, int[] cursedIndices)
        {
            bool Cursed(int i) => cursedIndices != null && Array.IndexOf(cursedIndices, i) >= 0;
            var chord = new List<Key>();
            for (int pass = 0; pass < 4; pass++)
            {
                chord.Clear();
                for (int i = 0; i < keys.Count; i++) if (!Cursed(i)) chord.Add(keys[i]);
                if (KeyGhosting.IsSafeChord(chord)) return;
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    if (Cursed(i)) continue;
                    var rest = new List<Key>();
                    for (int j = 0; j < keys.Count; j++) if (j != i && !Cursed(j)) rest.Add(keys[j]);
                    if (!KeyGhosting.IsBlocked(rest, keys[i])) continue;
                    var alt = ReplacementKey(keys[i], new List<Key>(), keys, chord);
                    if (alt.HasValue) { keys[i] = alt.Value; break; }
                }
            }
        }

        bool IsHeldOrSwapping(Key k)
        {
            foreach (var b in balloons)
            {
                if (b.state == BalloonState.Held && b.key == k) return true;
                if (b.state == BalloonState.Swapping && b.swapFrom == k) return true;
            }
            return false;
        }

        void Fail(Balloon culprit, string reason)
        {
            FailReason = reason;
            foreach (var b in balloons)
                if (b.state is BalloonState.Held or BalloonState.Inflating or BalloonState.Swapping)
                    b.state = BalloonState.Popped;
            culprit.state = BalloonState.Popped;

            sfx.pitch = 1f;
            sfx.PlayOneShot(popClip);
            ScreenShake.Add(0.35f);
            BalloonPopped?.Invoke(culprit);
            GameEvents.Raise(Judgement.Miss);
            NextStartBeat = Math.Ceiling(Beat) + pauseBeatsAfterFail;
            CurrentPhase = Phase.Failed;
            if (task != null) TaskFailed?.Invoke(task);
            if (task != null && Lesson == 0 && (task.keys == null || task.keys.Length == 0))
            {
                // Same letters again... unless it keeps failing: then fresh ones (never stuck, even
                // where Esc isn't an option, like the final duel).
                if (++taskFailsInARow >= Mathf.Max(1, freshLettersAfterFails)) { taskFailsInARow = 0; pendingFreshTask = true; }
            }
            if (Lesson > 0 || task != null) return; // lessons & tasks: same letters again, as often as needed

            Tension = Mathf.Max(0f, Tension - failPenalty);
            if (Attempt >= MaxAttempts)
            {
                Abandoned++;
                pendingNewSequence = true; // new letters
            }
            else
            {
                Attempt++;
            }
        }

        // ---------- Generation ----------

        void DealNewSequence()
        {
            pendingNewSequence = false;
            SequenceNumber++;
            Attempt = 1;
            balloons.Clear();
            steps.Clear();

            if (Lesson == 2)
            {
                // Plain letters only: the new thing to learn is "they can pop".
                foreach (var k in ZigZag(lessonTwoLength))
                {
                    balloons.Add(new Balloon { key = k, originalKey = k, state = BalloonState.Hidden });
                    steps.Add(new Step { type = StepType.Grab, balloon = balloons.Count - 1 });
                }
                return;
            }

            var stage = Stage;
            float t = Tension;
            int len = Mathf.Clamp(currentLength,
                Mathf.Min(stage.lengthStart, stage.lengthEnd), Mathf.Max(stage.lengthStart, stage.lengthEnd));
            currentLength = len;
            float cursedP = Mathf.Lerp(stage.cursedChanceStart, stage.cursedChanceEnd, t);
            float swapP = Mathf.Lerp(stage.swapChanceStart, stage.swapChanceEnd, t);

            var keys = ZigZag(len);
            var kinds = new BalloonKind[len];
            for (int i = 1; i < len; i++)
                if (UnityEngine.Random.value < cursedP) kinds[i] = BalloonKind.Cursed;

            if (firstSequenceOfStage && stage.introduceCursed && Array.IndexOf(kinds, BalloonKind.Cursed) < 0 && len > 2)
                kinds[UnityEngine.Random.Range(1, len)] = BalloonKind.Cursed;

            // At least 2 to hold, never more than maxHeld.
            int normals = 0;
            foreach (var k in kinds) if (k == BalloonKind.Normal) normals++;
            for (int i = len - 1; i >= 1 && normals < 2; i--)
                if (kinds[i] == BalloonKind.Cursed) { kinds[i] = BalloonKind.Normal; normals++; }
            for (int i = len - 1; i >= 1 && normals > maxHeld; i--)
                if (kinds[i] == BalloonKind.Normal) { kinds[i] = BalloonKind.Cursed; normals--; }

            for (int i = 0; i < len; i++)
            {
                balloons.Add(new Balloon { key = keys[i], originalKey = keys[i], kind = kinds[i], state = BalloonState.Hidden });
                steps.Add(new Step { type = kinds[i] == BalloonKind.Cursed ? StepType.Resist : StepType.Grab, balloon = i });
            }

            bool wantSwap = UnityEngine.Random.value < swapP || (firstSequenceOfStage && stage.introduceSwap);
            if (wantSwap) InsertSwap(keys);
        }

        void InsertSwap(List<Key> used)
        {
            // Insert after a random step that has at least one grab before (or at) it.
            var options = new List<int>();
            for (int s = 0; s < steps.Count; s++)
            {
                bool grabbedBefore = false;
                for (int p = 0; p <= s; p++) grabbedBefore |= steps[p].type == StepType.Grab;
                if (grabbedBefore) options.Add(s + 1);
            }
            if (options.Count == 0) return;
            int at = options[UnityEngine.Random.Range(0, options.Count)];

            var held = new List<int>();
            for (int p = 0; p < at; p++) if (steps[p].type == StepType.Grab) held.Add(steps[p].balloon);
            int target = held[UnityEngine.Random.Range(0, held.Count)];
            Key from = balloons[target].originalKey;

            // Every letter that gets held in this sequence, the old one included (players overlap
            // the swap): the new letter must keep that whole chord pressable.
            var chord = new List<Key>();
            foreach (var b in balloons) if (b.kind == BalloonKind.Normal) chord.Add(b.originalKey);

            var swapTo = PickSwapKey(from, chord, used, minJump, PressedNow());
            if (!swapTo.HasValue) return;
            steps.Insert(at, new Step { type = StepType.Swap, balloon = target, swapTo = swapTo.Value });
        }

        List<Key> PressedNow()
        {
            var down = new List<Key>();
            if (kbNow == null) return down;
            foreach (var k in keyX.Keys) if (kbNow[k].isPressed) down.Add(k);
            return down;
        }

        /// <summary>A far letter to move <paramref name="from"/> to, safe with the whole <paramref name="chord"/>.</summary>
        public static Key? PickSwapKey(Key from, List<Key> chord, List<Key> used, float minJump, ICollection<Key> down)
        {
            EnsureKeyX();
            var far = new List<Key>();
            var any = new List<Key>();
            var test = new List<Key>(chord) { from };
            foreach (var k in keyX.Keys)
            {
                if (used.Contains(k) || chord.Contains(k) || (down != null && down.Contains(k))) continue;
                test.Add(k);
                bool safe = KeyGhosting.IsSafeChord(test);
                test.RemoveAt(test.Count - 1);
                if (!safe) continue;
                any.Add(k);
                if (Mathf.Abs(keyX[k] - keyX[from]) >= minJump) far.Add(k);
            }
            var pool = far.Count > 0 ? far : any;
            if (pool.Count == 0) return null;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        List<Key> ZigZag(int length) => ZigZagKeys(length, minJump, PressedNow());

        /// <summary>
        /// Zig-zag across the physical keyboard: each letter is on the opposite side of the
        /// previous one, at least <paramref name="minJump"/> key-widths away, so hands cross.
        /// The whole set must work as one chord (any press order), also with the keys in
        /// <paramref name="down"/> that the player is still holding from before.
        /// </summary>
        public static List<Key> ZigZagKeys(int length, float minJump, ICollection<Key> down)
        {
            EnsureKeyX();
            // Skip keys the player is still holding from the previous sequence.
            var all = new List<Key>();
            foreach (var k in keyX.Keys)
                if (down == null || !down.Contains(k)) all.Add(k);
            if (all.Count < length) all = new List<Key>(keyX.Keys);

            List<Key> best = null;
            var withDown = new List<Key>();
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var result = ZigZagOnce(all, length, minJump, down);
                if (result.Count < length || !KeyGhosting.IsSafeChord(result)) { if (best == null || result.Count > best.Count) best = result; continue; }
                withDown.Clear();
                withDown.AddRange(result);
                if (down != null) foreach (var k in down) if (!withDown.Contains(k)) withDown.Add(k);
                if (KeyGhosting.IsSafeChord(withDown)) return result;
                best = result; // safe on its own: fine once the old keys are let go
            }
            return best;
        }

        static List<Key> ZigZagOnce(List<Key> all, int length, float minJump, ICollection<Key> down)
        {
            var result = new List<Key>();
            var context = new List<Key>(); // result + keys still down
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var x in keyX.Values) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
            float mid = (minX + maxX) * 0.5f;

            var first = all[UnityEngine.Random.Range(0, all.Count)];
            result.Add(first);
            int dir = keyX[first] > mid ? -1 : 1;

            var candidates = new List<Key>();
            int guard = 0;
            while (result.Count < length && guard++ < 50)
            {
                context.Clear();
                context.AddRange(result);
                if (down != null) foreach (var k in down) if (!context.Contains(k)) context.Add(k);
                float prev = keyX[result[^1]];
                for (float jump = minJump; jump >= 0f; jump -= 1f)
                {
                    candidates.Clear();
                    foreach (var k in all)
                    {
                        if (result.Contains(k) || KeyGhosting.IsBlocked(context, k)) continue;
                        float dx = (keyX[k] - prev) * dir;
                        if (dx >= jump && dx > 0f) candidates.Add(k);
                    }
                    if (candidates.Count > 0) break;
                }
                if (candidates.Count == 0) { dir = -dir; continue; }

                result.Add(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
                dir = -dir;
            }
            return result;
        }
    }
}

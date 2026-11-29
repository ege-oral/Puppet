using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Puppet.Apartment
{
    /// <summary>
    /// The morning routine on the side-view stage, in free order:
    ///  - walk up to a task: Edmund says something in a speech bubble with an Up key hint;
    ///    press Up to do it, or keep walking to leave it for later;
    ///  - the task you stand at glows bright, the hand's preferred next task pulses softly (Guide);
    ///  - starting a task blends the camera in and slides the keyboard up on the same curve;
    ///  - timed tasks (coffee, breakfast) are started, cook in the background with a timer badge,
    ///    and are finished when you come back; too late = a harder finishing sequence;
    ///  - Esc walks away from the task you're in (try again later, nothing lost);
    ///  - when every task is done the front door glows; walk to it to leave.
    /// </summary>
    public class ApartmentRoutine : MonoBehaviour
    {
        [Header("Scene refs")]
        public BalloonGame game;
        public StageWalker walker;
        public PuppetRig edmund;
        public StageCamera stageCam;
        public ApartmentSet set;
        public RectTransform keyboardRect;
        public SpeechBubble bubble;
        public StageDirector director;
        public AudioSource sfx;

        [Header("Tasks (list order = the hand's preferred order)")]
        public List<Station> stations = new();
        [Tooltip("Bedtime (night only): the let-go minigame, then sleep into the next morning.")]
        public Station bedStation;

        [Header("Starting a task")]
        [Tooltip("First balloon appears this long after the camera starts moving in (share of the blend).")]
        [Range(0f, 1f)] public float startAtBlend = 0.55f;

        [Header("Keyboard (canvas y)")]
        public float keyboardShownY = -260f, keyboardHiddenY = -820f;

        public string startFace = "Sleepy";

        [System.Serializable]
        public class DayDifficulty
        {
            public int day = 2;
            [Tooltip("Extra keys to hold, on top of the task's own (capped at Max Held Keys).")]
            public int extraKeys = 1;
            [Tooltip("Extra DON'T keys mixed into the sequence.")]
            public int extraDonts = 1;
            [Tooltip("Beats per letter are multiplied by this (lower = less time before a pop).")]
            [Range(0.3f, 1f)] public float beatsScale = 0.85f;
            [Tooltip("Never less time per letter than this.")]
            public float minBeats = 1.8f;
            [Tooltip("Fixed letters (the shower's H C S) become random, spread-out letters.")]
            public bool randomLetters = true;
            [Tooltip("Letters that must be pressed twice (tap, then press and hold), on top of the task's own.")]
            public int doubles = 1;
        }

        [Header("Harder mornings (Day 2+): applied on top of each station's own task")]
        public bool harderMornings = true;
        [Tooltip("Never more keys held at once than this (keyboard ghosting).")]
        public int maxHeldKeys = 4;
        public List<DayDifficulty> dayDifficulty = new()
        {
            new DayDifficulty { day = 2, extraKeys = 1, extraDonts = 1, beatsScale = 0.85f, minBeats = 1.8f, doubles = 1 },
            new DayDifficulty { day = 3, extraKeys = 2, extraDonts = 2, beatsScale = 0.7f, minBeats = 1.4f, doubles = 2 },
        };

        [Header("Tutorial (first task of Day 1)")]
        [Tooltip("The first task you start teaches press-and-hold: each letter waits (never pops), letting go steps back.")]
        public bool tutorial = true;
        public string firstHint = "press and hold";
        public string nextHint = "hold, and press";
        public BalloonView view;
        [Tooltip("The first night: bedtime waits for you, and the key to let go of is marked.")]
        public string releaseHint = "release the key";
        public bool BedLessonDone { get; private set; }
        TaskSpec bedLesson;
        public bool TutorialDone { get; private set; }
        TaskSpec lesson;
        [Tooltip("What Edmund says at the front door before the morning routine is done; the unfinished tasks follow.")]
        public string closedDoorLine = "Still need:";
        [Tooltip("What Edmund says at the front door at night.")]
        public string nightDoorLine = "Time for bed.";
        [Tooltip("Seconds to fade to black / back when he falls asleep.")]
        public float sleepFade = 1.2f;

        /// <summary>Evening at home: only bedtime is available.</summary>
        public bool Night { get; private set; }
        UnityEngine.UI.Image fade;

        Station current;
        bool upWasDown, escWasDown;
        float keyboardT; // 0 hidden .. 1 shown, eased with SmoothStep (same feel as the camera blend)
        Transform heldAccordion;

        public bool AllDone => AllStationsDone();
        /// <summary>The task the hand wants next (its Guide), or null.</summary>
        public Station GuideStation => Night ? bedStation : NextStation();
        /// <summary>A task is in progress.</summary>
        public bool Busy => current != null || externalTask;
        /// <summary>The accordion Edmund carries (after cleaning it), or null.</summary>
        public Transform HeldAccordion => heldAccordion;
        /// <summary>Something else (the street performance) is using the keyboard: keep it up.</summary>
        [System.NonSerialized] public bool externalTask;

        /// <summary>The accordion is out in his hands (while he plays it); otherwise it's put away and
        /// shown as an icon at the top right of the screen.</summary>
        [System.NonSerialized] public bool accordionOut;
        [Header("Carried accordion icon (top right, under the coins)")]
        public Vector2 accordionIconSize = new(130f, 90f);
        UnityEngine.UI.Image accordionIcon;
        float accordionIconPop;

        void Start()
        {
            game.externalControl = true;
            foreach (var s in stations) s.Bind(game);
            if (bedStation != null) bedStation.Bind(game);
            game.TaskSucceeded += OnTaskSucceeded;
            game.TaskFailed += OnTaskFailed;
            edmund.SetFace(startFace);
            ApplyKeyboard();

            var canvasRoot = keyboardRect != null ? (RectTransform)keyboardRect.parent : null;
            foreach (var s in stations)
            {
                if (!s.timed || canvasRoot == null) continue;
                var go = new GameObject($"Timer Badge ({s.kind})");
                go.SetActive(false); // Awake builds the UI: set refs first
                go.transform.SetParent(transform, false);
                var badge = go.AddComponent<TaskTimerBadge>();
                badge.station = s;
                badge.canvasRoot = canvasRoot;
                badge.cam = Camera.main;
                go.SetActive(true);
                s.BecameReady += OnReady;
                s.BurntOver += OnBurnt;
            }
            if (director != null)
            {
                director.NewDay += StartNewDay;
                director.NightFall += StartNight;
            }
            if (canvasRoot != null)
            {
                // Full-screen black for falling asleep (on top of everything, never blocks input).
                fade = new GameObject("Sleep Fade", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                fade.rectTransform.SetParent(canvasRoot, false);
                fade.rectTransform.anchorMin = Vector2.zero;
                fade.rectTransform.anchorMax = Vector2.one;
                fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
                fade.color = new Color(0f, 0f, 0f, 0f);
                fade.raycastTarget = false;
                fade.transform.SetAsLastSibling();
            }
            if (sfx == null) sfx = gameObject.AddComponent<AudioSource>();
            ding = ProceduralAudio.Arpeggio(880f, 0.35f);
            fizzle = ProceduralAudio.Blip(110f, 0.35f, 0.5f);
        }

        AudioClip ding, fizzle;

        void OnReady(Station s) => sfx.PlayOneShot(ding);

        void OnBurnt(Station s)
        {
            sfx.PlayOneShot(fizzle);
            ScreenShake.Add(0.2f);
        }

        /// <summary>Carried home from the street: evening in the apartment, only bedtime is left.</summary>
        void StartNight()
        {
            Night = true;
            set.night = true;
            foreach (var s in stations) if (s.kind == StationKind.Accordion) s.ReturnProp();
            PutAccordionDown(); // he puts the accordion back on its chair
            bedStation?.ResetForNewDay();
            set.exitOpen = false;
            edmund.SetFace(startFace);
        }

        /// <summary>He fell asleep: fade out, next morning, fade in on his bed.</summary>
        IEnumerator Sleep()
        {
            walker.inputEnabled = false;
            edmund.SetFace("Sleepy");
            // Tucked in: the blanket comes up over him, then the lights go out.
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f) { set.ShowBlanket(t); yield return null; }
            set.ShowBlanket(1f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / sleepFade) { SetFade(Mathf.SmoothStep(0f, 1f, t)); yield return null; }
            SetFade(1f);

            Night = false;
            set.night = false;
            director.AdvanceDay(); // -> StartNewDay: tasks reset, calendar flips
            set.ApplyLighting(director.sun, director.cam);
            walker.Teleport(set.LandingX);
            yield return new WaitForSeconds(0.5f);

            for (float t = 0f; t < 1f; t += Time.deltaTime / sleepFade) { SetFade(1f - Mathf.SmoothStep(0f, 1f, t)); yield return null; }
            SetFade(0f);
            walker.inputEnabled = true;
        }

        void SetFade(float a)
        {
            if (fade != null) fade.color = new Color(0f, 0f, 0f, a);
        }

        /// <summary>A new morning: the routine starts over.</summary>
        void StartNewDay(int day)
        {
            foreach (var s in stations) s.ResetForNewDay();
            PutAccordionDown(); // back on its chair
            set.ShowBlanket(0f); // out of bed
            set.SetDay(day);
            set.exitOpen = false;
            edmund.SetFace(startFace);
        }

        void OnDestroy()
        {
            if (director != null)
            {
                director.NewDay -= StartNewDay;
                director.NightFall -= StartNight;
            }
            if (game == null) return;
            game.TaskSucceeded -= OnTaskSucceeded;
            game.TaskFailed -= OnTaskFailed;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float x = walker.transform.position.x;

            // Which task is Edmund standing at?
            Station here = null;
            float best = float.MaxValue;
            if (current == null && walker.set == set && walker.inputEnabled)
            {
                if (Night)
                {
                    if (bedStation != null && bedStation.Available && Mathf.Abs(x - bedStation.StandX) < bedStation.triggerRange) here = bedStation;
                }
                else
                    foreach (var s in stations)
                    {
                        if (!s.Available) continue;
                        float d = Mathf.Abs(x - s.StandX);
                        if (d < s.triggerRange && d < best) { best = d; here = s; }
                    }
            }

            var guide = Night ? bedStation : NextStation();
            foreach (var s in stations)
                s.SetHighlight(current != null || Night ? 0f : s == here ? 1f : s == guide ? 0.5f : 0f);
            bedStation?.SetHighlight(current != null || !Night ? 0f : here == bedStation ? 1f : 0.5f);

            // At a task: Edmund says his line; Up starts it. Walking on leaves it for later.
            // At the front door before the routine is done: he says so (the Guide shows what's left).
            float doorX = set.exitOnLeft ? set.WalkMinX : set.WalkMaxX;
            bool atClosedDoor = (Night || !AllDone) && current == null && walker.set == set && Mathf.Abs(x - doorX) < 0.8f;
            if (walker.set != set) { } // other sets drive the bubble themselves
            else if (here != null && walker.inputEnabled) bubble?.Show(edmund.transform, here.CurrentLine, upKeyHint: true);
            else if (atClosedDoor && walker.inputEnabled) bubble?.Show(edmund.transform, Night ? nightDoorLine : StillToDo(), upKeyHint: false);
            else bubble?.Hide();
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool upDown = kb != null && kb.upArrowKey.isPressed;
            if (upDown && !upWasDown && here != null && walker.inputEnabled) StartStation(here);
            upWasDown = upDown;

            // Esc: leave the task unfinished.
            bool escDown = kb != null && kb.escapeKey.isPressed;
            if (escDown && !escWasDown && current != null) CancelCurrent();
            escWasDown = escDown;

            // Once everything is done the front door opens (StageDirector carries him out).
            set.exitOpen = !Night && AllDone;
            UpdateDoor();

            // Keyboard rides the same ease-in-out as the camera blend.
            float blend = Mathf.Max(0.05f, stageCam.BlendTime);
            keyboardT = Mathf.MoveTowards(keyboardT, current != null || externalTask ? 1f : 0f, dt / blend);
            ApplyKeyboard();

            // The tutorial hint floats over the waiting letter: "press and hold", then "hold, and press".
            if (view != null)
            {
                string h = null;
                if (lesson != null && current != null && game.CurrentStep != null)
                    h = game.CurrentStep.balloon == 0 ? firstHint : nextHint;
                else if (bedLesson != null && current != null && game.CurrentStep != null && game.CurrentStep.type == StepType.Release)
                    h = releaseHint; // pressing is known by now: only the new part, letting go, is marked
                view.hint = h;
            }

            if (heldAccordion != null)
            {
                // Put away while he walks (it's in the top-right icon); in front of his chest while he plays.
                var target = edmund.transform.position + new Vector3(0f, 1.25f * edmund.transform.lossyScale.y, -0.35f);
                if (heldAccordion.gameObject.activeSelf != accordionOut)
                {
                    heldAccordion.gameObject.SetActive(accordionOut);
                    heldAccordion.position = target; // comes out right at his chest
                    heldAccordion.rotation = Quaternion.identity;
                }
                heldAccordion.position = Vector3.Lerp(heldAccordion.position, target, 1f - Mathf.Exp(-10f * dt));
                heldAccordion.rotation = Quaternion.Slerp(heldAccordion.rotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
            }
            UpdateAccordionIcon(dt);
        }

        // The hand's Guide: something ready or burning comes first, then the next untouched task
        // in list order (so it starts the cooking first and showers while it cooks).
        Station NextStation()
        {
            Station urgent = null;
            foreach (var s in stations)
                if (s.Phase is StationPhase.Ready or StationPhase.Burnt && (urgent == null || s.Phase == StationPhase.Burnt)) urgent = s;
            if (urgent != null) return urgent;
            foreach (var s in stations) if (s.Phase == StationPhase.Idle) return s;
            return null;
        }

        public bool AllStationsDone()
        {
            foreach (var s in stations) if (!s.Done) return false;
            return true;
        }

        void StartStation(Station s)
        {
            current = s;
            bubble?.Hide();
            s.Begin();
            walker.inputEnabled = false;
            walker.holdAtX = s.StandX;
            stageCam.FrameTask(new Vector3(s.StandX, 0f, 0f));
            StartCoroutine(RunWhenFramed(s));
        }

        IEnumerator RunWhenFramed(Station s)
        {
            yield return new WaitForSeconds(stageCam.BlendTime * startAtBlend);
            if (current != s) yield break;
            if (tutorial && s == bedStation && !BedLessonDone && director != null && director.Day == 1)
            {
                // The first bedtime: letting go is new. Nothing times out, the key to release is marked,
                // and letting go of the wrong one steps back instead of failing.
                var t = s.CurrentTask;
                bedLesson = new TaskSpec
                {
                    name = t.name + " (lesson)", keys = t.keys, length = t.length, patient = true,
                    releaseAfter = true, waitForRelease = t.waitForRelease, beatsPerBalloon = t.beatsPerBalloon,
                };
                game.RunTask(bedLesson);
                yield break;
            }
            if (tutorial && !TutorialDone && s != bedStation && director != null && director.Day == 1)
            {
                // The lesson: this task's letters, but each one waits for you, and letting go of a held
                // letter takes the sequence back to it. No DON'Ts yet.
                var t = s.CurrentTask;
                lesson = new TaskSpec
                {
                    name = t.name + " (lesson)", keys = t.keys, length = Mathf.Clamp(t.length, 2, 3),
                    patient = true, waitForRelease = t.waitForRelease, beatsPerBalloon = t.beatsPerBalloon,
                };
                game.RunTask(lesson);
                yield break;
            }
            game.RunTask(Harden(s.CurrentTask, s));
        }

        /// <summary>Today's version of a morning task: more keys, more DON'Ts, less time, no waiting letters.</summary>
        TaskSpec Harden(TaskSpec t, Station s)
        {
            int day = director != null ? director.Day : 1;
            if (!harderMornings || s == bedStation || s.nightOnly) return t;
            DayDifficulty d = null;
            foreach (var dd in dayDifficulty) if (dd.day <= day && (d == null || dd.day > d.day)) d = dd;
            if (d == null) return t;

            int cursed = t.cursedIndices?.Length ?? 0;
            int baseLength = t.keys != null && t.keys.Length > 0 ? t.keys.Length : t.length;
            int normal = Mathf.Clamp(baseLength - cursed + d.extraKeys, 1, Mathf.Max(1, maxHeldKeys));
            cursed += d.extraDonts;
            cursed = Mathf.Clamp(cursed, 0, normal); // every DON'T sits after a key to hold
            // Interleave: hold, DON'T, hold, DON'T... then the remaining holds.
            var cursedIdx = new int[cursed];
            for (int i = 0; i < cursed; i++) cursedIdx[i] = i * 2 + 1;

            // Double-press letters: picked among the letters to hold (not the first one, if there's a choice).
            var holdIdx = new List<int>();
            for (int i = 0; i < normal + cursed; i++) if (System.Array.IndexOf(cursedIdx, i) < 0) holdIdx.Add(i);
            if (holdIdx.Count > 1) holdIdx.RemoveAt(0);
            for (int i = holdIdx.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (holdIdx[i], holdIdx[j]) = (holdIdx[j], holdIdx[i]); }
            int doubleCount = Mathf.Clamp((t.doubleIndices?.Length ?? 0) + d.doubles, 0, t.allAtOnce ? 0 : holdIdx.Count);
            var doubleIdx = holdIdx.GetRange(0, doubleCount).ToArray();

            float beats = t.patient ? 3f : t.beatsPerBalloon;
            return new TaskSpec
            {
                name = $"{t.name} (Day {day})",
                // Fixed letters only survive if they still fit the new length.
                keys = d.randomLetters || t.keys == null || t.keys.Length != normal + cursed ? System.Array.Empty<string>() : t.keys,
                length = normal + cursed,
                cursedIndices = cursedIdx,
                doubleIndices = doubleIdx,
                patient = false, // from Day 2 letters pop: no more waiting
                beatsPerBalloon = Mathf.Max(d.minBeats, beats * d.beatsScale),
                waitForRelease = t.waitForRelease,
                releaseAfter = t.releaseAfter,
                allAtOnce = t.allAtOnce,
                wordBeats = t.wordBeats,
            };
        }

        // "Still need: coffee, shower." (list order)
        string StillToDo()
        {
            var left = new List<string>();
            foreach (var s in stations)
                if (!s.Done) left.Add(string.IsNullOrEmpty(s.todoName) ? s.kind.ToString().ToLower() : s.todoName);
            return $"{closedDoorLine} {string.Join(", ", left)}.";
        }

        /// <summary>Dev skip: stop any task, count the whole morning as done (lesson included).</summary>
        public void DevFinishAll()
        {
            if (current != null) CancelCurrent();
            externalTask = false;
            TutorialDone = true;
            lesson = null;
            foreach (var s in stations) s.DevComplete();
        }

        /// <summary>Dev skip from the evening: the next morning right away (no bedtime, no fade).</summary>
        public void DevMorning()
        {
            if (current != null) CancelCurrent();
            Night = false;
            set.night = false;
            director.AdvanceDay();
            set.ApplyLighting(director.sun, director.cam);
        }

        void CancelCurrent()
        {
            var s = current;
            current = null;
            StopAllCoroutines(); // a task still waiting for the camera must not start later
            game.CancelTask();
            s.Cancel();
            lesson = null; // walked off mid-lesson: the next task you start teaches it again
            bedLesson = null;
            walker.holdAtX = null;
            walker.inputEnabled = true;
            stageCam.EndTask();
        }

        void OnTaskFailed(TaskSpec t)
        {
            if (current == null) return;
            current.Fail();
            edmund.SetFace("Worried");
        }

        void OnTaskSucceeded(TaskSpec t)
        {
            if (current == null) return;
            if (t == lesson) { TutorialDone = true; lesson = null; }
            if (t == bedLesson) { BedLessonDone = true; bedLesson = null; }
            var s = current;
            current = null;
            s.Succeed();
            if (s.Done) edmund.SetFace(s.faceOnDone);
            if (s == bedStation)
            {
                walker.holdAtX = null;
                stageCam.EndTask();
                StartCoroutine(Sleep());
                return;
            }
            walker.holdAtX = null;
            walker.inputEnabled = true;
            stageCam.EndTask();

            if (s.kind == StationKind.Accordion && s.Prop != null)
            {
                heldAccordion = s.Prop;
                heldAccordion.SetParent(null, true);
                var drawn = heldAccordion.GetComponent<HeldAccordion>() ?? heldAccordion.gameObject.AddComponent<HeldAccordion>();
                drawn.Carry(); // in front of him, bellows that squeeze
            }
        }

        void PutAccordionDown()
        {
            if (heldAccordion != null)
            {
                heldAccordion.gameObject.SetActive(true); // back on its chair
                heldAccordion.GetComponent<HeldAccordion>()?.PutDown();
            }
            heldAccordion = null;
        }

        // The carried accordion as a HUD icon at the top right (under the coin counter when that shows).
        void UpdateAccordionIcon(float dt)
        {
            bool show = heldAccordion != null && !accordionOut;
            if (accordionIcon == null)
            {
                if (!show) return;
                var canvasRoot = keyboardRect != null ? (RectTransform)keyboardRect.parent : null;
                var body = heldAccordion.Find("Body")?.GetComponent<SpriteRenderer>();
                if (canvasRoot == null || body == null || body.sprite == null) return;
                accordionIcon = new GameObject("Accordion Icon", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                var rt = accordionIcon.rectTransform;
                rt.SetParent(canvasRoot, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                rt.sizeDelta = accordionIconSize;
                accordionIcon.sprite = body.sprite;
                accordionIcon.preserveAspect = true;
                accordionIcon.raycastTarget = false;
                var o = accordionIcon.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                o.effectColor = new Color(0f, 0f, 0f, 0.5f);
                o.effectDistance = new Vector2(3f, -3f);
                accordionIcon.gameObject.SetActive(false);
            }
            if (show && !accordionIcon.gameObject.activeSelf) accordionIconPop = 1f; // pops in when it's put away
            accordionIcon.gameObject.SetActive(show);
            if (!show) return;
            var coins = accordionIcon.rectTransform.parent.Find("Coins");
            bool coinsShown = coins != null && coins.gameObject.activeSelf;
            accordionIconPop = Mathf.MoveTowards(accordionIconPop, 0f, dt * 3f);
            var r = accordionIcon.rectTransform;
            r.anchoredPosition = new Vector2(-40f, coinsShown ? -110f : -36f);
            r.localScale = Vector3.one * (1f + 0.35f * accordionIconPop * accordionIconPop);
        }

        void ApplyKeyboard()
        {
            if (keyboardRect == null) return;
            var p = keyboardRect.anchoredPosition;
            p.y = Mathf.Lerp(keyboardHiddenY, keyboardShownY, Mathf.SmoothStep(0f, 1f, keyboardT));
            keyboardRect.anchoredPosition = p;
        }

        void UpdateDoor()
        {
            var door = set.FrontDoor;
            var glow = door != null ? door.Find("Glow")?.GetComponent<SpriteRenderer>() : null;
            if (glow == null) return;
            var c = glow.color;
            c.a = !Night && AllDone ? 0.35f + 0.15f * Mathf.Sin(Time.time * 4f) : 0f;
            glow.color = c;
        }
    }
}

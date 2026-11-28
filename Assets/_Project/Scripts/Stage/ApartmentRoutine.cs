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

        [Header("Tasks (list order = the hand's preferred order)")]
        public List<Station> stations = new();

        [Header("Starting a task")]
        [Tooltip("First balloon appears this long after the camera starts moving in (share of the blend).")]
        [Range(0f, 1f)] public float startAtBlend = 0.55f;

        [Header("Keyboard (canvas y)")]
        public float keyboardShownY = -260f, keyboardHiddenY = -820f;

        [Header("Exit")]
        public string streetScene = "Efe's Scene Puppet";
        public string startFace = "Sleepy";

        Station current;
        bool upWasDown;
        float keyboardT; // 0 hidden .. 1 shown, eased with SmoothStep (same feel as the camera blend)
        Transform heldAccordion;
        bool leaving;
        float leaveT;

        public bool AllDone => NextStation() == null;

        void Start()
        {
            game.externalControl = true;
            foreach (var s in stations) s.Bind(game);
            game.TaskSucceeded += OnTaskSucceeded;
            game.TaskFailed += OnTaskFailed;
            edmund.SetFace(startFace);
            ApplyKeyboard();
        }

        void OnDestroy()
        {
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
            if (current == null && !leaving)
                foreach (var s in stations)
                {
                    if (s.Done) continue;
                    float d = Mathf.Abs(x - s.StandX);
                    if (d < s.triggerRange && d < best) { best = d; here = s; }
                }

            var guide = NextStation();
            foreach (var s in stations)
                s.SetHighlight(current != null ? 0f : s == here ? 1f : s == guide ? 0.5f : 0f);

            // At a task: Edmund says his line; Up starts it. Walking on leaves it for later.
            if (here != null && walker.inputEnabled) bubble?.Show(edmund.transform, here.line, upKeyHint: true);
            else bubble?.Hide();
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool upDown = kb != null && kb.upArrowKey.isPressed;
            if (upDown && !upWasDown && here != null && walker.inputEnabled) StartStation(here);
            upWasDown = upDown;

            // Leaving: once everything is done, the far-left wall is the front door.
            if (AllDone && !leaving && x <= set.WalkMinX + 0.3f) Leave();
            if (leaving)
            {
                leaveT += dt;
                if (leaveT > 1.0f) SceneManager.LoadScene(streetScene);
            }
            UpdateDoor();

            // Keyboard rides the same ease-in-out as the camera blend.
            float blend = Mathf.Max(0.05f, stageCam.BlendTime);
            keyboardT = Mathf.MoveTowards(keyboardT, current != null ? 1f : 0f, dt / blend);
            ApplyKeyboard();

            if (heldAccordion != null)
            {
                // He carries it in front of his chest.
                var target = edmund.transform.position + new Vector3(0f, 1.25f * edmund.transform.lossyScale.y, -0.35f);
                heldAccordion.position = Vector3.Lerp(heldAccordion.position, target, 1f - Mathf.Exp(-10f * dt));
                heldAccordion.rotation = Quaternion.Slerp(heldAccordion.rotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
            }
        }

        Station NextStation()
        {
            foreach (var s in stations) if (!s.Done) return s;
            return null;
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
            if (current == s) game.RunTask(s.task);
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
            var s = current;
            current = null;
            s.Succeed();
            edmund.SetFace(s.faceOnDone);
            walker.holdAtX = null;
            walker.inputEnabled = true;
            stageCam.EndTask();

            if (s.kind == StationKind.Accordion && s.Prop != null)
            {
                heldAccordion = s.Prop;
                heldAccordion.SetParent(null, true);
            }
        }

        void Leave()
        {
            leaving = true;
            walker.inputEnabled = false;
            GameFlow.SkipLessons = true; // the apartment already taught everything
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
            c.a = AllDone ? 0.35f + 0.15f * Mathf.Sin(Time.time * 4f) : 0f;
            glow.color = c;
        }
    }
}

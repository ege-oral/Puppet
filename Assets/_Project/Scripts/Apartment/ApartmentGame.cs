using System.Collections.Generic;
using Puppet.Prototype;
using PuppetGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Puppet.Apartment
{
    /// <summary>
    /// The morning in Edmund's apartment = the onboarding. Side-scroll with the arrow keys
    /// (every letter belongs to the puppet). Walking up to a task starts its balloon sequence;
    /// each task teaches one mechanic: shower = hold &amp; let go, coffee = pops, breakfast =
    /// DON'T, accordion = on the beat. Then out of the door to the street. No text.
    /// </summary>
    public class ApartmentGame : MonoBehaviour
    {
        [Header("Scene refs")]
        public BalloonGame game;
        public PuppetRig edmund;
        public Camera cam;
        public RectTransform keyboardRect;
        public List<Station> stations = new();
        public Transform door;
        public SpriteRenderer arrowHint;

        [Header("Walking")]
        public float walkSpeed = 4.5f;
        public float minX = 1.5f, maxX = 41.5f;

        [Header("Camera")]
        [Tooltip("Camera height while walking / during a task (floor is y=0; lower = room rises above the keyboard).")]
        public float walkCamY = 3.4f, taskCamY = 0.8f;
        [Tooltip("During a task Edmund moves to the right third so the balloons have the middle.")]
        public float taskCamOffsetX = -5.2f;
        public float camMinX = 9.6f, camMaxX = 33.4f;

        [Header("Perspective camera (Deniz's 2.5D rig)")]
        [Tooltip("On: perspective like Deniz's CameraRig (camera at y = cam Y, z = -distance, looking at look Y).")]
        public bool perspective;
        public float camDistance = 11f;
        public float walkLookY = 2.1f, taskLookY = 0.9f;

        [Header("Keyboard (canvas y)")]
        public float keyboardShownY = -260f, keyboardHiddenY = -820f;

        [Header("Exit")]
        public string streetScene = "Efe's Scene Puppet";
        public string startFace = "Sleepy";

        Station current;
        Transform heldAccordion;
        bool leaving;
        float idleTime, fade;
        Keyboard kb;

        void Start()
        {
            game.externalControl = true;
            foreach (var s in stations) s.Bind(game);
            game.TaskSucceeded += OnTaskSucceeded;
            game.TaskFailed += OnTaskFailed;
            edmund.SetFace(startFace);
            if (arrowHint == null)
                arrowHint = InkArt.Add("ArrowHint", transform, InkArt.Arrow(), Vector3.zero, 20, new Color(1f, 1f, 1f, 0f));
            if (keyboardRect != null) keyboardRect.anchoredPosition = new Vector2(keyboardRect.anchoredPosition.x, keyboardHiddenY);
            SnapCamera();
        }

        void OnDestroy()
        {
            if (game == null) return;
            game.TaskSucceeded -= OnTaskSucceeded;
            game.TaskFailed -= OnTaskFailed;
        }

        void Update()
        {
            kb = Keyboard.current;
            if (kb == null) return;
            float dt = Time.deltaTime;
            var pos = edmund.transform.position;

            if (current == null && !leaving)
            {
                // ----- Walking -----
                float dir = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                pos.x = Mathf.Clamp(pos.x + dir * walkSpeed * dt, minX, maxX);
                edmund.walk = Mathf.MoveTowards(edmund.walk, Mathf.Abs(dir), dt * 6f);
                idleTime = dir == 0f ? idleTime + dt : 0f;

                // A task starts as soon as you reach it (in order: you can't walk past an open one).
                var next = NextStation();
                if (next != null)
                {
                    foreach (var s in stations) s.SetHighlight(s == next && Mathf.Abs(pos.x - next.StandX) < 4f);
                    pos.x = Mathf.Min(pos.x, next.StandX + 0.01f); // the next task blocks the way
                    if (Mathf.Abs(pos.x - next.StandX) < next.triggerRange) StartStation(next);
                }
                else
                {
                    foreach (var s in stations) s.SetHighlight(false);
                    if (door != null && pos.x >= door.position.x - 0.6f) Leave();
                }
            }
            else
            {
                edmund.walk = Mathf.MoveTowards(edmund.walk, 0f, dt * 6f);
                if (current != null) pos.x = Mathf.Lerp(pos.x, current.StandX, 1f - Mathf.Exp(-8f * dt));
            }
            edmund.transform.position = pos;

            UpdateArrowHint(dt);
            UpdateDoor();
            UpdateKeyboard(dt);
            UpdateCamera(dt);

            if (leaving)
            {
                fade += dt;
                edmund.transform.position += new Vector3(walkSpeed * dt, 0f, 0f);
                edmund.walk = 1f;
                if (fade > 1.2f) SceneManager.LoadScene(streetScene);
            }

            // Accordion follows Edmund once he picked it up.
            if (heldAccordion != null)
                heldAccordion.position = Vector3.Lerp(heldAccordion.position,
                    edmund.transform.position + new Vector3(0f, 1.25f * edmund.transform.lossyScale.y, -0.6f * edmund.transform.lossyScale.y), 1f - Mathf.Exp(-10f * dt));
        }

        Station NextStation()
        {
            foreach (var s in stations) if (!s.Done) return s;
            return null;
        }

        void StartStation(Station s)
        {
            current = s;
            s.Begin();
            edmund.walk = 0f;
            game.RunTask(s.task);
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

            if (s.kind == StationKind.Accordion && s.Prop != null)
            {
                // He takes his accordion along.
                heldAccordion = s.Prop;
                heldAccordion.SetParent(null, true);
                foreach (var sr in heldAccordion.GetComponentsInChildren<SpriteRenderer>(true)) sr.sortingOrder += 14; // in front of Edmund
            }
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            GameFlow.SkipLessons = true; // the apartment already taught everything
        }

        // ---------- Presentation ----------

        void UpdateKeyboard(float dt)
        {
            if (keyboardRect == null) return;
            float y = current != null ? keyboardShownY : keyboardHiddenY;
            var p = keyboardRect.anchoredPosition;
            p.y = Mathf.Lerp(p.y, y, 1f - Mathf.Exp(-9f * dt));
            keyboardRect.anchoredPosition = p;
        }

        void UpdateCamera(float dt)
        {
            float k = 1f - Mathf.Exp(-5f * dt);
            cam.transform.position = Vector3.Lerp(cam.transform.position, CameraTarget(), k);
            if (perspective) cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, CameraRotation(), k);
        }

        void SnapCamera()
        {
            cam.transform.position = CameraTarget();
            if (perspective) cam.transform.rotation = CameraRotation();
        }

        Vector3 CameraTarget()
        {
            // During a task the camera sits left of Edmund, so he's on the right and the balloons own the middle.
            float offset = current != null ? taskCamOffsetX : 0f;
            float x = Mathf.Clamp(edmund.transform.position.x + offset, camMinX + offset, camMaxX);
            float y = current != null ? taskCamY : walkCamY;
            return new Vector3(x, y, perspective ? -camDistance : cam.transform.position.z);
        }

        Quaternion CameraRotation()
        {
            var pos = CameraTarget();
            float look = current != null ? taskLookY : walkLookY;
            return Quaternion.LookRotation(new Vector3(pos.x, look, 0f) - pos);
        }

        // "Go right" arrow that appears if the player stands still at the start. A shape, not text.
        void UpdateArrowHint(float dt)
        {
            if (arrowHint == null) return;
            bool show = current == null && !leaving && idleTime > 1.5f;
            var c = arrowHint.color;
            c.a = Mathf.MoveTowards(c.a, show ? 0.85f : 0f, dt * 3f);
            arrowHint.color = c;
            float s = edmund.transform.lossyScale.y / 0.85f; // tuned for the sprite apartment's Edmund
            arrowHint.transform.localScale = Vector3.one * s;
            arrowHint.transform.position = edmund.transform.position + new Vector3(1.6f + Mathf.Sin(Time.time * 5f) * 0.15f, 1.6f, -1f) * s;
        }

        void UpdateDoor()
        {
            if (door == null) return;
            bool open = NextStation() == null;
            var glow = door.Find("Glow")?.GetComponent<SpriteRenderer>();
            if (glow != null)
            {
                var c = glow.color;
                c.a = open ? 0.35f + 0.15f * Mathf.Sin(Time.time * 4f) : 0f;
                glow.color = c;
            }
        }
    }
}

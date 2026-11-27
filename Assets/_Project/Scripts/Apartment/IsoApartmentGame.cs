using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Puppet.Apartment
{
    /// <summary>
    /// The morning routine in the Habbo-style isometric apartment.
    /// Arrow keys move Edmund tile by tile along the iso axes (letters belong to the puppet).
    /// The next task glows; stepping onto the tile in front of it starts its balloon sequence.
    /// Tasks unlock in order (shower, coffee, breakfast, accordion), then the front door opens.
    /// Camera: fixed isometric view of the whole apartment; zooms onto Edmund during a task so
    /// the balloons, Edmund and the keyboard all fit.
    /// </summary>
    public class IsoApartmentGame : MonoBehaviour
    {
        [Header("Scene refs")]
        public BalloonGame game;
        public PuppetRig edmund;
        public Camera cam;
        public IsoApartment apartment;
        public RectTransform keyboardRect;

        [Header("Tasks (in order) and the tile Edmund stands on for each")]
        public List<Station> stations = new();
        public List<Vector2Int> standTiles = new();
        public Vector2Int startTile = new(3, 6);
        public Vector2Int doorTile = new(13, 1);
        [Tooltip("Solid areas the task props stand on (world x0, z0, x1, z1).")]
        public List<Vector4> blockedRects = new();

        [Header("Walking")]
        [Tooltip("Seconds per tile.")]
        public float stepSeconds = 0.2f;

        [Header("Camera (isometric, orthographic)")]
        public Vector3 isoEuler = new(30f, 45f, 0f);
        public Vector3 viewCenter = new(7f, 0.6f, 5f);
        public float viewSize = 6.4f;
        public float taskSize = 3.4f;
        [Tooltip("Where Edmund's feet sit on screen during a task (-1..1): right third, just above the keyboard.")]
        public Vector2 taskScreenPos = new(0.5f, -0.1f);

        [Header("Keyboard (canvas y)")]
        public float keyboardShownY = -260f, keyboardHiddenY = -820f;

        [Header("Exit")]
        public string streetScene = "Efe's Scene Puppet";
        public string startFace = "Sleepy";

        Vector2Int tile;
        Vector3 stepFrom, stepTo;
        float stepT = 1f;
        Station current;
        Transform heldAccordion;
        bool leaving;
        float leaveT;

        // Arrow → iso axis. On screen: Up = up-right, Right = down-right, Down = down-left, Left = up-left.
        static readonly Vector2Int Up = new(1, 0), Right = new(0, -1), Down = new(-1, 0), Left = new(0, 1);

        void Start()
        {
            game.externalControl = true;
            foreach (var s in stations) s.Bind(game);
            game.TaskSucceeded += OnTaskSucceeded;
            game.TaskFailed += OnTaskFailed;
            foreach (var r in blockedRects) apartment.Block(r.x, r.y, r.z, r.w);

            tile = startTile;
            edmund.transform.position = IsoApartment.TileCenter(tile);
            edmund.transform.rotation = Quaternion.Euler(0f, isoEuler.y, 0f); // flat puppet faces the camera
            edmund.SetFace(startFace);

            cam.orthographic = true;
            cam.transform.rotation = Quaternion.Euler(isoEuler);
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
            var kb = Keyboard.current;
            if (kb == null) return;
            float dt = Time.deltaTime;
            var next = NextStation();

            // Only the next task glows (that's the "go here", no text).
            for (int i = 0; i < stations.Count; i++) stations[i].SetHighlight(current == null && stations[i] == next);

            if (leaving)
            {
                leaveT += dt;
                edmund.walk = 1f;
                edmund.transform.position += new Vector3(1f, 0f, 0f) * (dt / stepSeconds);
                if (leaveT > 1.1f) SceneManager.LoadScene(streetScene);
            }
            else if (stepT < 1f)
            {
                // Mid-step: slide to the next tile with a little marionette hop.
                stepT = Mathf.Min(1f, stepT + dt / stepSeconds);
                edmund.transform.position = Vector3.Lerp(stepFrom, stepTo, stepT);
                edmund.walk = 1f;
                if (stepT >= 1f) Arrived(next);
            }
            else if (current == null)
            {
                Vector2Int dir = kb.upArrowKey.isPressed ? Up : kb.rightArrowKey.isPressed ? Right
                               : kb.downArrowKey.isPressed ? Down : kb.leftArrowKey.isPressed ? Left : Vector2Int.zero;
                if (dir != Vector2Int.zero && apartment.CanStep(tile, tile + dir))
                {
                    stepFrom = IsoApartment.TileCenter(tile);
                    tile += dir;
                    stepTo = IsoApartment.TileCenter(tile);
                    stepT = 0f;
                }
                else edmund.walk = Mathf.MoveTowards(edmund.walk, 0f, dt * 6f);
            }
            else edmund.walk = Mathf.MoveTowards(edmund.walk, 0f, dt * 6f);

            UpdateCamera(dt);
            UpdateKeyboard(dt);
            UpdateDoor(next == null);

            if (heldAccordion != null)
            {
                // Carried in front of his chest, towards the camera.
                var toCam = -new Vector3(cam.transform.forward.x, 0f, cam.transform.forward.z).normalized;
                var target = edmund.transform.position + Vector3.up * 1.25f * edmund.transform.lossyScale.y + toCam * 0.35f;
                heldAccordion.position = Vector3.Lerp(heldAccordion.position, target, 1f - Mathf.Exp(-10f * dt));
                heldAccordion.rotation = Quaternion.Slerp(heldAccordion.rotation, edmund.transform.rotation, 1f - Mathf.Exp(-10f * dt));
            }
        }

        void Arrived(Station next)
        {
            if (next == null)
            {
                if (tile == doorTile) { leaving = true; GameFlow.SkipLessons = true; }
                return;
            }
            int i = stations.IndexOf(next);
            if (i >= 0 && i < standTiles.Count && tile == standTiles[i]) StartStation(next);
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
                heldAccordion = s.Prop;
                heldAccordion.SetParent(null, true);
            }
        }

        // ---------- Presentation ----------

        void UpdateKeyboard(float dt)
        {
            if (keyboardRect == null) return;
            var p = keyboardRect.anchoredPosition;
            p.y = Mathf.Lerp(p.y, current != null ? keyboardShownY : keyboardHiddenY, 1f - Mathf.Exp(-9f * dt));
            keyboardRect.anchoredPosition = p;
        }

        void UpdateCamera(float dt)
        {
            float k = 1f - Mathf.Exp(-5f * dt);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, current != null ? taskSize : viewSize, k);
            cam.transform.position = Vector3.Lerp(cam.transform.position, CameraPos(cam.orthographicSize), k);
        }

        void SnapCamera()
        {
            cam.orthographicSize = current != null ? taskSize : viewSize;
            cam.transform.position = CameraPos(cam.orthographicSize);
        }

        Vector3 CameraPos(float size)
        {
            var rot = Quaternion.Euler(isoEuler);
            Vector3 fwd = rot * Vector3.forward, right = rot * Vector3.right, up = rot * Vector3.up;
            Vector3 focus;
            if (current != null)
            {
                // Put Edmund's feet at taskScreenPos: shift the view centre away from him.
                float halfH = size, halfW = size * cam.aspect;
                focus = edmund.transform.position - right * (taskScreenPos.x * halfW) - up * (taskScreenPos.y * halfH);
            }
            else focus = viewCenter;
            return focus - fwd * 40f;
        }

        void UpdateDoor(bool open)
        {
            var glow = apartment.frontDoor != null ? apartment.frontDoor.Find("Glow")?.GetComponent<SpriteRenderer>() : null;
            if (glow == null) return;
            var c = glow.color;
            c.a = open ? 0.35f + 0.15f * Mathf.Sin(Time.time * 4f) : 0f;
            glow.color = c;
        }
    }
}

using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Drives the stage's Cinemachine cameras.
    ///
    /// Walk camera: follows an invisible focus point, not Edmund:
    ///  - vertical lock: the focus stays at a fixed height, so marionette hops never bob the view;
    ///  - lookahead: the focus leads in the direction he walks (critically damped, so turning
    ///    around eases the lead across instead of snapping).
    /// Task camera: frames Edmund's feet on the right third, just above the keyboard, so the
    /// balloons own the middle. Going in and out is one brain blend (ease in-out); the keyboard
    /// slides on the same curve and duration (<see cref="BlendTime"/>).
    /// Both: soft walls, a confiner box sized from each lens so no frame shows past the set.
    /// Dead zone and damping live on each vcam's Position Composer.
    /// </summary>
    [DefaultExecutionOrder(100)] // after StageWalker moves Edmund, before the brain's LateUpdate
    public class StageCamera : MonoBehaviour
    {
        public StageWalker walker;
        public StageSet set;
        public CinemachineCamera walkCam;
        public CinemachineCamera taskCam;

        [Header("Walk framing")]
        [Tooltip("World height the camera looks at while walking (floor = 0).")]
        public float focusHeight = 2.0f;
        [Tooltip("How far ahead of Edmund the frame leads at full speed (world units).")]
        public float lookAhead = 1.8f;
        [Tooltip("Share of the lead kept while standing still, so stopping doesn't drift the frame back.")]
        [Range(0f, 1f)] public float idleLead = 0.45f;
        [Tooltip("Seconds for the lead to settle (higher = lazier turnarounds).")]
        public float leadTime = 0.7f;

        public const int LivePriority = 20, IdlePriority = 0;

        /// <summary>Seconds the camera takes to move between walking and a task.</summary>
        public float BlendTime
        {
            get
            {
                var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
                return brain != null ? brain.DefaultBlend.Time : 0.8f;
            }
        }

        public bool InTask { get; private set; }

        /// <summary>How high the hand has lifted Edmund (set changes): the walk focus rises with him.</summary>
        [System.NonSerialized] public float liftY;

        Transform walkFocus, taskFocus;
        readonly List<(CinemachineCamera cam, CinemachinePositionComposer composer, BoxCollider box)> confined = new();
        float lead, leadRef;

        void Awake()
        {
            walkFocus = MakeFocus("Walk Focus");
            walkCam.Follow = walkFocus;
            walkCam.Priority = 10;
            Confine(walkCam);

            if (taskCam != null)
            {
                taskFocus = MakeFocus("Task Focus");
                taskCam.Follow = taskFocus;
                taskCam.Priority = IdlePriority;
                Confine(taskCam);
            }
        }

        Transform MakeFocus(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        void Confine(CinemachineCamera vcam)
        {
            var confiner = vcam.GetComponent<CinemachineConfiner3D>();
            if (confiner == null) return;
            var b = new GameObject($"Bounds ({vcam.name})");
            b.transform.SetParent(transform, false);
            b.layer = 2; // Ignore Raycast
            var box = b.AddComponent<BoxCollider>();
            box.isTrigger = true;
            confiner.BoundingVolume = box;
            confined.Add((vcam, vcam.GetComponent<CinemachinePositionComposer>(), box));
        }

        void Start()
        {
            UpdateWalkFocus(snap: true);
            UpdateBounds();
            var comp = walkCam.GetComponent<CinemachinePositionComposer>();
            float dist = comp != null ? comp.CameraDistance : 13f;
            walkCam.ForceCameraPosition(walkFocus.position - walkCam.transform.forward * dist, walkCam.transform.rotation);
        }

        void Update()
        {
            UpdateWalkFocus(snap: false);
            UpdateBounds();
            UnstickConfined();
        }

        /// <summary>Blend to the task framing: Edmund's feet at <paramref name="feet"/>.</summary>
        public void FrameTask(Vector3 feet)
        {
            if (taskCam == null) return;
            taskFocus.position = feet;
            // Snap the task camera onto this spot first: otherwise it starts from wherever the last
            // task was (maybe the other end of the set) and damps across, swinging Edmund out of frame.
            if (taskCam.Priority < LivePriority) taskCam.PreviousStateIsValid = false;
            taskCam.Priority = LivePriority;
            InTask = true;
        }

        /// <summary>Blend back to walking.</summary>
        public void EndTask()
        {
            if (taskCam == null) return;
            taskCam.Priority = IdlePriority;
            InTask = false;
        }

        /// <summary>Edmund was moved to another set (out of sight): move the frame with him, no damping.</summary>
        public void SwitchSet(StageSet to, Vector3 delta)
        {
            set = to;
            UpdateBounds();
            walkFocus.position += delta;
            CinemachineCore.OnTargetObjectWarped(walkFocus, delta);
            if (taskFocus != null)
            {
                taskFocus.position += delta;
                CinemachineCore.OnTargetObjectWarped(taskFocus, delta);
            }
            // The warp keeps the camera's old offset from Edmund. Near a wall (the old set's exit, or a
            // landing at the far end of the new one) that offset leaves the camera outside the new
            // set's bounds, and the confiner then drags it in slowly while it's still up at the hand:
            // the street never comes into view. Put it straight on its framed, in-bounds spot instead.
            SnapWalkCam();
        }

        /// <summary>Place the walk camera exactly where it frames the walk focus, inside the set's bounds.</summary>
        void SnapWalkCam()
        {
            var comp = walkCam.GetComponent<CinemachinePositionComposer>();
            float dist = comp != null ? comp.CameraDistance : 13f;
            var pos = walkFocus.position - walkCam.transform.forward * dist;
            if (set != null)
            {
                float halfW = HalfWidth(walkCam, comp);
                float lo = set.WorldMinX + halfW, hi = set.WorldMaxX - halfW;
                pos.x = lo > hi ? (set.WorldMinX + set.WorldMaxX) * 0.5f : Mathf.Clamp(pos.x, lo, hi);
            }
            walkCam.ForceCameraPosition(pos, walkCam.transform.rotation);
            // ForceCameraPosition doesn't reach the confiner's own memory of last frame's position
            // (it was warped along with Edmund and can sit far outside the new set). Start clean.
            walkCam.PreviousStateIsValid = false;
        }

        /// <summary>
        /// Safety net for the confiner's "slowing distance": it limits each move by how close the
        /// camera was to the edge last frame, and from outside the bounds that works out to no movement
        /// at all, every frame. The camera then freezes outside the set and stops following Edmund.
        /// If a live camera is ever found outside its bounds, drop its history so it re-enters at once.
        /// </summary>
        void UnstickConfined()
        {
            if (set == null) return;
            foreach (var (cam, composer, _) in confined)
            {
                if (cam == null || !CinemachineCore.IsLive(cam)) continue;
                float halfW = HalfWidth(cam, composer);
                float lo = set.WorldMinX + halfW, hi = set.WorldMaxX - halfW;
                if (lo > hi) continue;
                float x = cam.State.GetCorrectedPosition().x;
                if (x < lo - OutsideTolerance || x > hi + OutsideTolerance) cam.PreviousStateIsValid = false;
            }
        }

        const float OutsideTolerance = 0.25f;

        /// <summary>Half the visible width at the walk plane, for this camera's lens.</summary>
        static float HalfWidth(CinemachineCamera cam, CinemachinePositionComposer composer)
        {
            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            float dist = composer != null ? composer.CameraDistance : 13f;
            return dist * Mathf.Tan(cam.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
        }

        void UpdateWalkFocus(bool snap)
        {
            float target = walker.Facing * lookAhead * Mathf.Lerp(idleLead, 1f, walker.Speed01);
            if (InTask) target = 0f; // come back out centred on him, not on a stale lead
            lead = snap ? target : Mathf.SmoothDamp(lead, target, ref leadRef, leadTime);
            var p = walker.transform.position;
            walkFocus.position = new Vector3(p.x + lead, focusHeight + liftY, p.z);
        }

        // A confiner limits the camera's *position*. Shrink the set's extents by half the visible
        // width at the walk plane, so each frame's edge stops exactly at the set's walls.
        void UpdateBounds()
        {
            if (set == null) return;
            foreach (var (cam, composer, box) in confined)
            {
                float halfW = HalfWidth(cam, composer);
                float lo = set.WorldMinX + halfW, hi = set.WorldMaxX - halfW;
                if (lo > hi) lo = hi = (set.WorldMinX + set.WorldMaxX) * 0.5f;
                box.center = new Vector3((lo + hi) * 0.5f, 0f, 0f);
                box.size = new Vector3(Mathf.Max(0.01f, hi - lo), 1000f, 1000f);
            }
        }
    }
}

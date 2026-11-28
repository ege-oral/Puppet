using Unity.Cinemachine;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Drives the Cinemachine walk camera. The vcam follows an invisible focus point, not Edmund:
    ///  - vertical lock: the focus stays at a fixed height, so marionette hops never bob the view;
    ///  - lookahead: the focus leads in the direction he walks (critically damped, so turning
    ///    around eases the lead across instead of snapping);
    ///  - soft walls: a confiner box sized from the lens so the frame never shows past the set.
    /// Dead zone and damping live on the vcam's Position Composer.
    /// </summary>
    [DefaultExecutionOrder(100)] // after StageWalker moves Edmund, before the brain's LateUpdate
    public class StageCamera : MonoBehaviour
    {
        public StageWalker walker;
        public StageSet set;
        public CinemachineCamera walkCam;

        [Header("Framing")]
        [Tooltip("World height the camera looks at while walking (floor = 0).")]
        public float focusHeight = 2.0f;
        [Tooltip("How far ahead of Edmund the frame leads at full speed (world units).")]
        public float lookAhead = 1.8f;
        [Tooltip("Share of the lead kept while standing still, so stopping doesn't drift the frame back.")]
        [Range(0f, 1f)] public float idleLead = 0.45f;
        [Tooltip("Seconds for the lead to settle (higher = lazier turnarounds).")]
        public float leadTime = 0.7f;

        Transform focus;
        BoxCollider bounds;
        CinemachineConfiner3D confiner;
        CinemachinePositionComposer composer;
        float lead, leadRef;

        void Awake()
        {
            focus = new GameObject("Camera Focus").transform;
            focus.SetParent(transform, false);
            walkCam.Follow = focus;

            composer = walkCam.GetComponent<CinemachinePositionComposer>();
            confiner = walkCam.GetComponent<CinemachineConfiner3D>();
            if (confiner != null)
            {
                var b = new GameObject("Camera Bounds");
                b.transform.SetParent(transform, false);
                b.layer = 2; // Ignore Raycast
                bounds = b.AddComponent<BoxCollider>();
                bounds.isTrigger = true;
                confiner.BoundingVolume = bounds;
            }
        }

        void Start()
        {
            UpdateFocus(snap: true);
            walkCam.ForceCameraPosition(CameraPosFor(focus.position), walkCam.transform.rotation);
        }

        void Update()
        {
            UpdateFocus(snap: false);
            UpdateBounds();
        }

        void UpdateFocus(bool snap)
        {
            float target = walker.Facing * lookAhead * Mathf.Lerp(idleLead, 1f, walker.Speed01);
            lead = snap ? target : Mathf.SmoothDamp(lead, target, ref leadRef, leadTime);
            focus.position = new Vector3(walker.transform.position.x + lead, focusHeight, walker.transform.position.z);
        }

        // The confiner limits the camera's *position*. Shrink the set's extents by half the visible
        // width at the walk plane, so the frame's edge stops exactly at the set's walls.
        void UpdateBounds()
        {
            if (bounds == null || set == null) return;
            float dist = composer != null ? composer.CameraDistance : 13f;
            float halfH = dist * Mathf.Tan(walkCam.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            float halfW = halfH * aspect;
            float lo = set.minX + halfW, hi = set.maxX - halfW;
            if (lo > hi) lo = hi = (set.minX + set.maxX) * 0.5f;
            var camPos = walkCam.transform.position;
            bounds.center = new Vector3((lo + hi) * 0.5f, camPos.y, camPos.z);
            bounds.size = new Vector3(Mathf.Max(0.01f, hi - lo), 100f, 100f);
        }

        Vector3 CameraPosFor(Vector3 target)
        {
            float dist = composer != null ? composer.CameraDistance : 13f;
            return target - walkCam.transform.forward * dist;
        }
    }
}

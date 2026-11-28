using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// Hold Left / Right: the hand drags Edmund along the stage. Eased start and stop (no
    /// instant velocity), a small lean into the walk, and soft walls at the set edges.
    /// Edmund is a front-facing puppet, so he never flips; <see cref="Facing"/> is for the camera.
    /// </summary>
    public class StageWalker : MonoBehaviour
    {
        public PuppetRig rig;
        public StageSet set;

        [Header("Feel")]
        public float maxSpeed = 2.8f;
        [Tooltip("Seconds to reach full speed / to stop.")]
        public float accelTime = 0.18f, decelTime = 0.12f;
        [Tooltip("Degrees Edmund leans into the walk at full speed.")]
        public float leanDegrees = 5f;

        [Tooltip("Off while a task, a cutscene or the hand has him.")]
        public bool inputEnabled = true;

        [Tooltip("While set (during a task) Edmund glides to this x and stays there.")]
        [System.NonSerialized] public float? holdAtX;

        [Tooltip("Tangled strings: Left and Right are swapped.")]
        [System.NonSerialized] public bool reversed;

        public float Velocity { get; private set; }
        /// <summary>An arrow key is being held (and input is on).</summary>
        public bool HasInput { get; private set; }
        /// <summary>Last direction walked: -1 left, +1 right.</summary>
        public int Facing { get; private set; } = 1;
        public float Speed01 => Mathf.Clamp01(Mathf.Abs(Velocity) / maxSpeed);

        float accelRef, lean, leanRef, glideRef;

        void Update()
        {
            float dt = Time.deltaTime;
            float input = 0f;
            var kb = Keyboard.current;
            if (inputEnabled && kb != null)
            {
                if (kb.rightArrowKey.isPressed) input += 1f;
                if (kb.leftArrowKey.isPressed) input -= 1f;
            }
            if (reversed) input = -input;
            HasInput = input != 0f;
            if (input != 0f) Facing = input > 0f ? 1 : -1;

            var p = transform.position;
            if (holdAtX.HasValue)
            {
                // Glide onto the task spot (critically damped, no overshoot).
                float x = Mathf.SmoothDamp(p.x, holdAtX.Value, ref glideRef, 0.25f);
                Velocity = (x - p.x) / Mathf.Max(dt, 0.0001f);
                p.x = x;
            }
            else
            {
                Velocity = Mathf.SmoothDamp(Velocity, input * maxSpeed, ref accelRef, input != 0f ? accelTime : decelTime);
                if (Mathf.Abs(Velocity) < 0.01f && input == 0f) Velocity = 0f;
                p.x += Velocity * dt;
            }
            if (set != null)
            {
                if (p.x < set.WalkMinX) { p.x = set.WalkMinX; if (Velocity < 0f) Velocity = 0f; }
                if (p.x > set.WalkMaxX) { p.x = set.WalkMaxX; if (Velocity > 0f) Velocity = 0f; }
            }
            transform.position = p;

            if (rig != null) rig.walk = Speed01;
            lean = Mathf.SmoothDamp(lean, -Velocity / maxSpeed * leanDegrees, ref leanRef, 0.12f);
            transform.rotation = Quaternion.Euler(0f, 0f, lean);
        }

        /// <summary>Put Edmund somewhere without walking there (landing, cutscenes).</summary>
        public void Teleport(float x)
        {
            var p = transform.position;
            p.x = x;
            transform.position = p;
            Velocity = 0f;
            accelRef = 0f;
        }
    }
}

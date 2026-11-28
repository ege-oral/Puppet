using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// Trauma-based screen shake. Offsets the camera's projection (not its transform), so
    /// Screen Space - Camera UI shakes together with the 3D scene.
    /// Call <see cref="Add"/> from anywhere.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after CameraPunch changes the ortho size
    [RequireComponent(typeof(Camera))]
    public class ScreenShake : MonoBehaviour
    {
        [Tooltip("Max offset in screen halves (0.03 = 3% of half the screen).")]
        public float maxOffset = 0.035f;
        [Tooltip("Trauma lost per second.")]
        public float decay = 2.5f;
        public float frequency = 28f;

        static float trauma;

        /// <summary>Add shake. 0.3 = nudge, 0.6 = hit, 1 = big.</summary>
        public static void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        Camera cam;
        float seed;

        void Awake()
        {
            cam = GetComponent<Camera>();
            seed = Random.value * 100f;
            trauma = 0f;
        }

        void LateUpdate()
        {
            cam.ResetProjectionMatrix();
            if (trauma <= 0f) return;

            trauma = Mathf.MoveTowards(trauma, 0f, decay * Time.unscaledDeltaTime);
            float strength = trauma * trauma * maxOffset;
            float t = Time.unscaledTime * frequency;
            float dx = (Mathf.PerlinNoise(seed, t) * 2f - 1f) * strength;
            float dy = (Mathf.PerlinNoise(seed + 13.7f, t) * 2f - 1f) * strength;

            cam.projectionMatrix = Matrix4x4.Translate(new Vector3(dx, dy, 0f)) * cam.projectionMatrix;
        }

        void OnDisable()
        {
            if (cam != null) cam.ResetProjectionMatrix();
        }
    }
}

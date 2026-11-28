using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Keeps the close-up foreground layer at the same height relative to the camera, so when
    /// the camera dips or rises (task framing) the silhouettes stay hugging the frame's top and
    /// bottom edges instead of rising into the middle. Sideways they still parallax normally.
    /// </summary>
    [DefaultExecutionOrder(10000)] // after the Cinemachine brain has placed the camera
    public class ForegroundFollow : MonoBehaviour
    {
        float referenceCamY = float.NaN;
        float baseY;

        void Start() => baseY = transform.position.y;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (float.IsNaN(referenceCamY)) referenceCamY = cam.transform.position.y; // the walk height
            var p = transform.position;
            // Only small dips/rises (task framing). When the hand lifts Edmund and the camera cranes
            // up into the fly space, the silhouettes stay behind and slide out of the frame.
            p.y = baseY + Mathf.Clamp(cam.transform.position.y - referenceCamY, -2.5f, 0.5f);
            transform.position = p;
        }
    }
}

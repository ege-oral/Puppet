using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>Ortografik kamera: sabit ekran, kaçışta takip, sarsıntı ve noktaya yakınlaşma.</summary>
    public class StoryCamera : MonoBehaviour
    {
        public Camera cam;
        public float baseSize = 5.4f;
        public Transform follow;
        public float minX, maxX, leadX;

        bool zooming;
        Vector3 zoomTarget;
        float zoomSize, shakeT, shakeDur, shakeMag;
        Vector3 basePos = new Vector3(0, 0, -10f);
        float size;

        void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
            size = baseSize;
        }

        void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
            Vector3 target;
            float targetSize;
            if (zooming)
            {
                target = new Vector3(zoomTarget.x, zoomTarget.y, -10f);
                targetSize = zoomSize;
                k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            }
            else
            {
                float x = follow != null ? Mathf.Clamp(follow.position.x + leadX, minX, maxX) : 0f;
                target = new Vector3(x, 0f, -10f);
                targetSize = baseSize;
            }
            basePos = Vector3.Lerp(basePos, target, k);
            size = Mathf.Lerp(size, targetSize, k);

            Vector3 shake = Vector3.zero;
            if (shakeT > 0f)
            {
                shakeT -= Time.deltaTime;
                shake = (Vector3)(Random.insideUnitCircle * shakeMag * Mathf.Clamp01(shakeT / shakeDur));
            }
            transform.position = basePos + shake;
            cam.orthographicSize = size;
        }

        /// <summary>Sabit ekran (0,0) ya da sınırlı takip.</summary>
        public void Frame(Transform followTarget, float min, float max, bool snap)
        {
            follow = followTarget;
            minX = min;
            maxX = max;
            leadX = 0f;
            zooming = false;
            if (snap) Snap();
        }

        public void Snap()
        {
            float x = follow != null ? Mathf.Clamp(follow.position.x + leadX, minX, maxX) : 0f;
            basePos = zooming ? new Vector3(zoomTarget.x, zoomTarget.y, -10f) : new Vector3(x, 0f, -10f);
            size = zooming ? zoomSize : baseSize;
            transform.position = basePos;
            cam.orthographicSize = size;
        }

        public void ZoomTo(Vector3 point, float orthoSize)
        {
            zooming = true;
            zoomTarget = point;
            zoomSize = orthoSize;
        }

        public void ReleaseZoom() => zooming = false;

        public void Shake(float dur, float mag)
        {
            if (shakeT > 0f && mag < shakeMag) return;
            shakeDur = shakeT = dur;
            shakeMag = mag;
        }
    }
}

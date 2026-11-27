using System.Collections;
using UnityEngine;

namespace Kukla
{
    /// <summary>2.5D takip kamerası: hafif perspektif, sahne sınırları, odak (monitör) ve sarsıntı.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Transform Follow;
        public float MinX = -100f, MaxX = 100f;
        public float Height = 2.7f, LookHeight = 2.1f, Distance = 11f, LeadX;
        public float Sharpness = 4f;

        bool hasOverride;
        Vector3 overridePos, overrideLook;
        Vector3 basePos;
        Quaternion baseRot;
        float shakeT, shakeDur, shakeMag;

        void Awake()
        {
            basePos = transform.position;
            baseRot = transform.rotation;
        }

        void Desired(out Vector3 pos, out Quaternion rot)
        {
            if (hasOverride)
            {
                pos = overridePos;
                rot = Quaternion.LookRotation(overrideLook - overridePos);
                return;
            }
            float x = Follow != null ? Follow.position.x + LeadX : (MinX + MaxX) * 0.5f;
            x = Mathf.Clamp(x, MinX, MaxX);
            pos = new Vector3(x, Height, -Distance);
            rot = Quaternion.LookRotation(new Vector3(x, LookHeight, 0f) - pos);
        }

        void LateUpdate()
        {
            Desired(out var pos, out var rot);
            float k = 1f - Mathf.Exp(-Sharpness * Time.deltaTime);
            basePos = Vector3.Lerp(basePos, pos, k);
            baseRot = Quaternion.Slerp(baseRot, rot, k);

            Vector3 shake = Vector3.zero;
            if (shakeT > 0f)
            {
                shakeT -= Time.deltaTime;
                shake = Random.insideUnitSphere * shakeMag * Mathf.Clamp01(shakeT / shakeDur);
            }
            transform.SetPositionAndRotation(basePos + shake, baseRot);
        }

        public void Snap()
        {
            Desired(out basePos, out baseRot);
            transform.SetPositionAndRotation(basePos, baseRot);
        }

        public void SetOverride(Vector3 pos, Vector3 lookAt, float sharpness = 4f)
        {
            hasOverride = true;
            overridePos = pos;
            overrideLook = lookAt;
            Sharpness = sharpness;
        }

        public void Release()
        {
            hasOverride = false;
            Sharpness = 4f;
        }

        public IEnumerator MoveTo(Vector3 pos, Vector3 lookAt, float dur)
        {
            SetOverride(pos, lookAt, 6f);
            yield return new WaitForSeconds(dur);
        }

        public void Shake(float dur, float mag)
        {
            if (shakeT > 0f && mag < shakeMag) return;
            shakeDur = shakeT = dur;
            shakeMag = mag;
        }
    }
}

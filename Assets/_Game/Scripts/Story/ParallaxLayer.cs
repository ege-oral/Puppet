using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>
    /// 2.5D derinlik: kamera yaklaşınca (ortografik boyut küçülünce) bu katman arka plandan daha hızlı büyür,
    /// kamera kayınca daha hızlı kayar. Ön plandaki masalar gibi nesnelere konur (depth > 0 = öne yakın).
    /// </summary>
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("0 = arka planla aynı, 0.3 = belirgin derinlik.")]
        public float depth = 0.15f;
        public float baseSize = 5.4f;

        Vector3 basePos, baseScale;
        Camera cam;

        void Awake()
        {
            basePos = transform.position;
            baseScale = transform.localScale;
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || !cam.orthographic) return;
            Vector3 c = cam.transform.position;
            c.z = basePos.z;
            // Yakınlaşma oranı (1 = normal). Katman kameranın merkezine göre fazladan ölçeklenir.
            float zoom = baseSize / Mathf.Max(0.01f, cam.orthographicSize);
            float s = 1f + (zoom - 1f) * depth;
            Vector3 p = c + (basePos - c) * s;
            // Yatay kayma: öndeki katman kameraya ters yönde biraz daha kayar
            p.x -= c.x * depth * 0.5f;
            transform.position = p;
            transform.localScale = baseScale * s;
        }
    }
}

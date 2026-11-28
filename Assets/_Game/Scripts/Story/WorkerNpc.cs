using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>Çalışan kukla: hafif salınır. Gün 1'de ipleri tavana gider, Gün 2'de ucunda dev el görünür.</summary>
    public class WorkerNpc : MonoBehaviour
    {
        public Transform visual;
        public GameObject hand;            // Gün 2
        public GameObject ceilingStrings;  // Gün 1
        public float sway = 0.05f;
        float seed;
        Vector3 basePos;

        void Start()
        {
            seed = Random.value * 10f;
            if (visual != null) basePos = visual.localPosition;
        }

        void Update()
        {
            if (visual == null) return;
            float t = Time.time + seed;
            visual.localPosition = basePos + new Vector3(Mathf.Sin(t * 0.9f) * sway, Mathf.Sin(t * 1.7f) * sway * 0.6f, 0f);
            visual.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.3f) * 1.2f);
        }

        public void SetHandVisible(bool v)
        {
            if (hand != null) hand.SetActive(v);
            if (ceilingStrings != null) ceilingStrings.SetActive(!v);
        }
    }
}

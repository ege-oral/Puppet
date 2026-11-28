using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>
    /// Bir mekân: arka plan, "Points" altındaki noktalar (Edmund'un yürüdüğü yerler),
    /// "Props" altındaki objeler ve "Npcs" altındaki karakterler. Hepsi sahnede düzenlenebilir.
    /// </summary>
    public class Location : MonoBehaviour
    {
        public LocationId id;
        public Transform points, props, npcs;
        [Tooltip("Kaçış koridoru gibi kayan mekânlarda kamera sınırları (dünya x). Sabit ekranda ikisi de 0.")]
        public float cameraMinX, cameraMaxX;
        [Tooltip("Bu mekânda karakterlerin ölçeği (derin odalarda küçük).")]
        public float characterScale = 1f;

        public Vector3 Point(string n)
        {
            var t = points != null ? points.Find(n) : null;
            if (t == null)
            {
                Debug.LogWarning("[Story] " + id + " mekânında '" + n + "' noktası yok.");
                return transform.position;
            }
            return t.position;
        }

        public Transform Prop(string n) => props != null ? props.Find(n) : null;

        public T Npc<T>(string n) where T : Component
        {
            var t = npcs != null ? npcs.Find(n) : null;
            return t != null ? t.GetComponent<T>() : null;
        }

        /// <summary>Gün 2'de çalışanların tepesinde el görünür.</summary>
        public void SetDay(int day)
        {
            if (npcs == null) return;
            foreach (var w in npcs.GetComponentsInChildren<WorkerNpc>(true)) w.SetHandVisible(day >= 2);
        }
    }
}

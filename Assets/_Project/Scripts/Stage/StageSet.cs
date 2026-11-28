using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// One stage set (apartment, office, street). Knows its walkable width and where the hand
    /// lowers Edmund. Builds its art at runtime (placeholders until Ege's art arrives).
    /// </summary>
    public abstract class StageSet : MonoBehaviour
    {
        [Header("Stage extents (world x)")]
        [Tooltip("Left / right edge of the set: the walls. The camera never shows past these.")]
        public float minX = -10f, maxX = 10f;
        [Tooltip("How close to the walls Edmund can walk (his strings stick out past his body).")]
        public float wallPadding = 1.6f;
        [Tooltip("Where the hand lowers Edmund into this set.")]
        public float landingX;

        public float WalkMinX => minX + wallPadding;
        public float WalkMaxX => maxX - wallPadding;

        bool built;

        protected virtual void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            Build();
        }

        protected abstract void Build();
    }
}

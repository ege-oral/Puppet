using System.Collections;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Puppet.Apartment
{
    /// <summary>
    /// Moves Edmund between sets the way a puppeteer would: walk into an open exit and the hand
    /// yanks him up out of the set into the dark fly space (the camera cranes up with him), the
    /// next set is swapped in out of sight, and he is lowered into its middle with a little bump.
    /// One continuous camera move, never a cut.
    /// </summary>
    public class StageDirector : MonoBehaviour
    {
        public StageWalker walker;
        public StageCamera stageCam;
        public StageSet current;
        public Light sun;
        public Camera cam;

        [Header("Lift")]
        [Tooltip("How high the hand lifts him (world units) before the set is swapped.")]
        public float liftHeight = 9f;
        public float liftSeconds = 1.0f, lowerSeconds = 1.3f;
        [Tooltip("Pause in the dark at the top while the set is swapped.")]
        public float hangSeconds = 0.25f;

        [Header("Exit")]
        [Tooltip("How close to the exit edge (world units) Edmund has to be: walking toward the exit anywhere in this range takes him to the next set.")]
        public float exitRange = 1.5f;

        public bool Busy { get; private set; }
        /// <summary>Day 1 = Monday. Goes up when Edmund leaves a set that ends the day.</summary>
        public int Day { get; private set; } = 1;
        /// <summary>Fired when a new day starts (after he slept).</summary>
        public event System.Action<int> NewDay;
        /// <summary>Fired while Edmund is up in the dark on his way home in the evening.</summary>
        public event System.Action NightFall;

        /// <summary>Next morning (called once Edmund has fallen asleep).</summary>
        public void AdvanceDay()
        {
            Day++;
            NewDay?.Invoke(Day);
        }
        /// <summary>Fired when Edmund has landed in a new set.</summary>
        public event System.Action<StageSet> Arrived;

        void Start()
        {
            current.ApplyLighting(sun, cam);
            walker.set = current;
            stageCam.set = current;
        }

        void Update()
        {
            if (Busy || current == null || !current.exitOpen || !walker.inputEnabled) return;
            if (current.exitTo == null && string.IsNullOrEmpty(current.exitScene)) return;
            float x = walker.transform.position.x;
            bool atExit = current.exitOnLeft ? x <= current.WalkMinX + exitRange : x >= current.WalkMaxX - exitRange;
            bool pushing = walker.HasInput && (current.exitOnLeft ? walker.Facing < 0 : walker.Facing > 0);
            if (atExit && pushing) StartCoroutine(Change(current.exitTo, current.exitScene));
        }

        /// <summary>Swap to a set instantly (someone else animates the move, e.g. the finale grab).
        /// The caller moves Edmund and the camera.</summary>
        public void Place(StageSet to)
        {
            walker.set = to;
            current = to;
            to.ApplyLighting(sun, cam);
            Arrived?.Invoke(to);
        }

        /// <summary>Dev skip: put Edmund in a set instantly (no lift), camera and lighting included.</summary>
        public void DevJump(StageSet to)
        {
            if (Busy || to == null) return;
            float x = walker.transform.position.x;
            float newX = to.LandingX;
            walker.holdAtX = null;
            walker.inputEnabled = true;
            walker.Teleport(newX);
            var p = walker.transform.position; p.y = 0f; walker.transform.position = p;
            stageCam.liftY = 0f;
            walker.set = to;
            current = to;
            to.ApplyLighting(sun, cam);
            stageCam.SwitchSet(to, new Vector3(newX - x, 0f, 0f));
            Arrived?.Invoke(to);
        }

        /// <summary>Carry Edmund to <paramref name="to"/> (or, if null, lift him and load <paramref name="scene"/>).</summary>
        public void GoTo(StageSet to) { if (!Busy) StartCoroutine(Change(to, null)); }

        IEnumerator Change(StageSet to, string scene)
        {
            Busy = true;
            walker.inputEnabled = false;
            float x = walker.transform.position.x;
            walker.holdAtX = x;

            // Yank up: a quick ease-in (the hand takes him), legs dangling.
            for (float t = 0f; t < 1f; t += Time.deltaTime / liftSeconds)
            {
                SetLift(liftHeight * EaseInCubic(t));
                yield return null;
            }
            SetLift(liftHeight);
            yield return new WaitForSeconds(hangSeconds);

            if (to == null)
            {
                GameFlow.SkipLessons = true; // the apartment already taught everything
                if (!string.IsNullOrEmpty(scene)) SceneManager.LoadScene(scene);
                yield break;
            }

            // Out of sight above the sets: swap (coming home in the evening, it's night there).
            bool evening = current.endsDay;
            if (evening) NightFall?.Invoke();
            float newX = evening ? to.EveningLandingX : to.LandingX;
            float delta = newX - x;
            walker.holdAtX = null;
            walker.Teleport(newX);
            walker.holdAtX = newX;
            walker.set = to;
            current = to;
            to.ApplyLighting(sun, cam);
            stageCam.SwitchSet(to, new Vector3(delta, 0f, 0f));
            yield return null;

            // Lower him in: ease-out, then a small bump on landing.
            for (float t = 0f; t < 1f; t += Time.deltaTime / lowerSeconds)
            {
                SetLift(liftHeight * (1f - EaseOutCubic(t)));
                yield return null;
            }
            SetLift(0f);
            ScreenShake.Add(0.15f);

            walker.holdAtX = null;
            walker.inputEnabled = true;
            Busy = false;
            Arrived?.Invoke(to);
        }

        void SetLift(float y)
        {
            var p = walker.transform.position;
            p.y = y;
            walker.transform.position = p;
            stageCam.liftY = y;
        }

        static float EaseInCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }
    }
}

using System.Collections;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The hand stops just guiding. Each move is a toggle (playtests decide what stays).
    ///  - Escalating look: from Day 2 the hand is angrier every day (redder, trembling, a bigger shadow).
    ///  - Yank (Day 2+): wander away from the task the hand wants for a moment, and it yanks
    ///    Edmund up by his strings and drops him a few steps back toward it. Free order still
    ///    works: it's a nudge with a cooldown, never a wall.
    /// </summary>
    public class HandInterference : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public PuppeteerHand hand;
        public ApartmentRoutine routine;
        public StageDirector director;

        [Header("Escalating look")]
        public bool escalateLook = true;
        [Tooltip("Hand anger per day (index 0 = Day 1).")]
        public float[] angerByDay = { 0f, 0.5f, 1f };

        [Header("Yank")]
        public bool yank = true;
        public int yankFromDay = 2;
        [Tooltip("Seconds walking away from the hand's task before it yanks.")]
        public float awayGrace = 0.7f;
        [Tooltip("Only when the task is at least this far away.")]
        public float minDistance = 2f;
        [Tooltip("How far back toward the task it drags him.")]
        public float pull = 1.8f;
        public float cooldown = 7f;

        int Day => director != null ? director.Day : 1;
        float away, lastYank = -99f;
        bool yanking;
        AudioSource sfx;
        AudioClip whip;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            whip = ProceduralAudio.Blip(220f, 0.4f, 0.12f);
        }

        void Update()
        {
            if (hand != null)
            {
                float target = escalateLook && angerByDay.Length > 0 ? angerByDay[Mathf.Clamp(Day - 1, 0, angerByDay.Length - 1)] : 0f;
                hand.anger = Mathf.MoveTowards(hand.anger, target, Time.deltaTime * 0.5f);
            }

            if (!yank || yanking || Day < yankFromDay || routine == null) { away = 0f; return; }
            bool inApartment = walker.set == routine.set;
            var guide = routine.GuideStation;
            if (!inApartment || routine.Night || routine.Busy || !walker.inputEnabled || guide == null) { away = 0f; return; }

            float x = walker.transform.position.x;
            float toTask = guide.StandX - x;
            bool walkingAway = walker.HasInput && Mathf.Abs(walker.Velocity) > 0.8f && Mathf.Sign(walker.Velocity) != Mathf.Sign(toTask);
            away = walkingAway && Mathf.Abs(toTask) > minDistance ? away + Time.deltaTime : 0f;

            if (away > awayGrace && Time.time - lastYank > cooldown) StartCoroutine(Yank(Mathf.Sign(toTask)));
        }

        IEnumerator Yank(float dir)
        {
            yanking = true;
            away = 0f;
            lastYank = Time.time;
            walker.inputEnabled = false;
            hand?.Jerk();
            sfx.PlayOneShot(whip);
            ScreenShake.Add(0.35f);
            edmund.SetFace("Dizzy");

            // Up by the strings, a few steps back toward the task, and dropped.
            float x0 = walker.transform.position.x;
            float y0 = walker.transform.position.y;
            walker.holdAtX = Mathf.Clamp(x0 + dir * pull, walker.set.WalkMinX, walker.set.WalkMaxX);
            const float up = 0.55f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                var p = walker.transform.position;
                p.y = y0 + Mathf.Sin(t * Mathf.PI) * up * (1f - t * 0.3f);
                walker.transform.position = p;
                yield return null;
            }
            var q = walker.transform.position;
            q.y = y0;
            walker.transform.position = q;
            ScreenShake.Add(0.15f); // lands
            yield return new WaitForSeconds(0.1f);
            walker.holdAtX = null;
            walker.inputEnabled = true;
            yanking = false;
        }
    }
}

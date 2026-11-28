using System.Collections;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// The hand stops just guiding. Each move is a toggle (playtests decide what stays).
    ///  - Escalating look: from Day 2 the hand is angrier every day (redder, trembling, a bigger shadow).
    ///  - Yank (Day 2+): wander away from the task the hand wants for a moment, and it yanks
    ///    Edmund up by his strings and drops him a few steps back toward it. Free order still
    ///    works: it's a nudge with a cooldown, never a wall.
    ///  - Shadow (Day 3): during a task its huge shadow sweeps across the screen, darkening the
    ///    balloons and keys for a moment.
    ///  - Tangle (Day 3): while he walks, the strings twist (the bar spins round) and Left/Right
    ///    swap for a few seconds.
    ///  - Poke (Day 3): stand around and the finger jabs him a step toward its task.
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

        [Header("Shadow (during tasks)")]
        public bool shadow = true;
        public int shadowFromDay = 3;
        public float shadowEvery = 7f;
        public float shadowSeconds = 2.4f;
        [Range(0f, 1f)] public float shadowDarkness = 0.72f;
        public RectTransform canvasRoot;

        [Header("Tangle (while walking)")]
        public bool tangle = true;
        public int tangleFromDay = 3;
        [Tooltip("Seconds of walking between tangles.")]
        public float tangleEvery = 10f;
        public float tangleSeconds = 3f;

        [Header("Poke (standing around)")]
        public bool poke = true;
        public int pokeFromDay = 3;
        public float pokeIdle = 2.5f;
        public float pokeStep = 0.9f;
        public float pokeCooldown = 6f;

        int Day => director != null ? director.Day : 1;
        float taskTime, walkTime, idleTime, lastPoke = -99f;
        bool tangled;
        Image shadowImg;
        AudioClip jab, twist;
        float away, lastYank = -99f;
        bool yanking;
        AudioSource sfx;
        AudioClip whip;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            whip = ProceduralAudio.Blip(220f, 0.4f, 0.12f);
            jab = ProceduralAudio.Blip(330f, 0.35f, 0.06f);
            twist = ProceduralAudio.Blip(180f, 0.3f, 0.4f);
        }

        void Update()
        {
            if (hand != null)
            {
                float target = escalateLook && angerByDay.Length > 0 ? angerByDay[Mathf.Clamp(Day - 1, 0, angerByDay.Length - 1)] : 0f;
                hand.anger = Mathf.MoveTowards(hand.anger, target, Time.deltaTime * 0.5f);
            }

            if (routine == null) return;
            bool inApartment = walker.set == routine.set && !routine.Night;
            UpdateShadow(inApartment && routine.Busy);

            var guide = routine.GuideStation;
            bool free = inApartment && !routine.Busy && walker.inputEnabled && guide != null && !yanking;
            UpdateTangle(free);
            UpdatePoke(free, guide);

            if (!yank || yanking || Day < yankFromDay || !free) { away = 0f; return; }

            float x = walker.transform.position.x;
            float toTask = guide.StandX - x;
            bool walkingAway = walker.HasInput && Mathf.Abs(walker.Velocity) > 0.8f && Mathf.Sign(walker.Velocity) != Mathf.Sign(toTask);
            away = walkingAway && Mathf.Abs(toTask) > minDistance ? away + Time.deltaTime : 0f;

            if (away > awayGrace && Time.time - lastYank > cooldown) StartCoroutine(Yank(Mathf.Sign(toTask)));
        }

        // ---------- Shadow ----------

        void UpdateShadow(bool inTask)
        {
            if (!shadow || Day < shadowFromDay || !inTask) { taskTime = 0f; return; }
            taskTime += Time.deltaTime;
            if (taskTime > shadowEvery * 0.45f && shadowImg == null && !sweeping) StartCoroutine(ShadowSweep());
            if (taskTime > shadowEvery) taskTime = 0f;
        }

        bool sweeping;

        IEnumerator ShadowSweep()
        {
            var sprite = hand != null ? hand.ShadowSprite : null;
            if (canvasRoot == null || sprite == null) yield break;
            sweeping = true;
            shadowImg = new GameObject("Hand Shadow (screen)", typeof(RectTransform)).AddComponent<Image>();
            var r = shadowImg.rectTransform;
            r.SetParent(canvasRoot, false);
            r.SetAsLastSibling();
            shadowImg.sprite = sprite;
            shadowImg.raycastTarget = false;
            float h = 1700f, w = h * sprite.rect.width / sprite.rect.height;
            r.sizeDelta = new Vector2(w, h);
            r.localRotation = Quaternion.Euler(0f, 0f, 12f);
            sfx.PlayOneShot(twist, 0.5f);
            float dir = Random.value < 0.5f ? 1f : -1f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / shadowSeconds)
            {
                // Glides across, darkest in the middle of its pass.
                r.anchoredPosition = new Vector2(Mathf.Lerp(-1300f, 1300f, dir > 0 ? t : 1f - t), 250f);
                shadowImg.color = new Color(0f, 0f, 0f, shadowDarkness * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            Destroy(shadowImg.gameObject);
            shadowImg = null;
            sweeping = false;
        }

        // ---------- Tangle ----------

        void UpdateTangle(bool free)
        {
            if (!tangle || Day < tangleFromDay || tangled) return;
            if (free && walker.HasInput) walkTime += Time.deltaTime;
            if (walkTime > tangleEvery) { walkTime = 0f; StartCoroutine(Tangle()); }
        }

        IEnumerator Tangle()
        {
            tangled = true;
            sfx.PlayOneShot(twist);
            hand?.Jerk();
            edmund.SetFace("Dizzy");
            // The bar spins round: the strings cross, and so do his directions.
            yield return StringSnip.Animate(0.35f, t => edmund.barSpin = 180f * StringSnip.Ease(t));
            walker.reversed = true;
            for (float t = 0f; t < tangleSeconds; t += Time.deltaTime)
            {
                if (routine.Busy || walker.set != routine.set) break; // a task or a set change untangles him
                yield return null;
            }
            walker.reversed = false;
            yield return StringSnip.Animate(0.35f, t => edmund.barSpin = 180f * (1f - StringSnip.Ease(t)));
            edmund.barSpin = 0f;
            tangled = false;
        }

        // ---------- Poke ----------

        void UpdatePoke(bool free, Station guide)
        {
            if (!poke || Day < pokeFromDay || !free || tangled) { idleTime = 0f; return; }
            bool idle = !walker.HasInput && Mathf.Abs(walker.Velocity) < 0.1f;
            float toTask = guide.StandX - walker.transform.position.x;
            idleTime = idle && Mathf.Abs(toTask) > guide.triggerRange ? idleTime + Time.deltaTime : 0f;
            if (idleTime > pokeIdle && Time.time - lastPoke > pokeCooldown) StartCoroutine(Poke(Mathf.Sign(toTask)));
        }

        IEnumerator Poke(float dir)
        {
            idleTime = 0f;
            lastPoke = Time.time;
            yanking = true; // shares the lock: the hand has him
            walker.inputEnabled = false;
            hand?.Poke();
            sfx.PlayOneShot(jab);
            ScreenShake.Add(0.2f);
            edmund.SetFace("Surprised");
            float x0 = walker.transform.position.x;
            walker.holdAtX = Mathf.Clamp(x0 + dir * pokeStep, walker.set.WalkMinX, walker.set.WalkMaxX);
            yield return new WaitForSeconds(0.35f);
            walker.holdAtX = null;
            walker.inputEnabled = true;
            yanking = false;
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

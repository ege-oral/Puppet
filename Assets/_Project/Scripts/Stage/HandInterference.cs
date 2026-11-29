using System.Collections;
using DG.Tweening;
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
        [Tooltip("Rises partway with Edmund when the hand lifts him, so the squeezing hand stays in shot.")]
        public StageCamera stageCam;
        [Range(0f, 1f)] public float cameraFollowsLift = 1f;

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
        [Tooltip("Seconds the hand clenches and rears back before it yanks (the tell).")]
        public float yankWindup = 0.2f;
        [Tooltip("Seconds of being hauled through the air.")]
        public float yankDuration = 0.6f;
        [Tooltip("How high he's hauled off the floor (world units).")]
        public float yankHeight = 0.7f;
        [Tooltip("Flare at the hand, dust at his feet, speed lines while he's dragged.")]
        public bool yankFX = true;
        public Color flareColor = new(0.85f, 0.18f, 0.12f, 0.95f);
        public Color ringColor = new(0.16f, 0.11f, 0.09f, 0.8f);
        public Color dustColor = new(0.62f, 0.55f, 0.47f, 0.7f);
        public Color streakColor = new(0.16f, 0.11f, 0.09f, 0.55f);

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

        [Header("Squeeze & lift (grows with the hand's anger)")]
        public bool squeezeLift = true;
        [Tooltip("Below this anger the hand never does it (Day 1 is calm).")]
        [Range(0f, 1f)] public float squeezeFromAnger = 0.3f;
        [Tooltip("Seconds between squeezes at the lowest / full anger.")]
        public float squeezeEveryCalm = 10f, squeezeEveryFurious = 6f;
        [Tooltip("How high Edmund is lifted at the lowest / full anger (world units).")]
        public float liftCalm = 0.35f, liftFurious = 1.1f;
        [Tooltip("How long he dangles up there at the lowest / full anger.")]
        public float holdCalm = 0.35f, holdFurious = 1.1f;
        float squeezeT = 4f;
        bool squeezing;
        AudioClip creak, thump;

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
            creak = ProceduralAudio.Blip(95f, 0.35f, 0.5f);
            thump = ProceduralAudio.Blip(60f, 0.6f, 0.2f);
            twist = ProceduralAudio.Blip(180f, 0.3f, 0.4f);
        }

        void Update()
        {
            if (hand != null)
            {
                float target = escalateLook && angerByDay.Length > 0 ? angerByDay[Mathf.Clamp(Day - 1, 0, angerByDay.Length - 1)] : 0f;
                hand.anger = Mathf.MoveTowards(hand.anger, target, Time.deltaTime * 0.5f);
            }

            UpdateSqueeze();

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

        // ---------- Squeeze & lift ----------

        void UpdateSqueeze()
        {
            float anger = hand != null ? hand.anger : 0f;
            bool canAct = squeezeLift && !squeezing && !yanking && !tangled && anger >= squeezeFromAnger
                && walker.inputEnabled && director != null && !director.Busy
                && !(routine != null && (routine.Busy || (walker.set == routine.set && routine.Night)))
                && !(walker.set is FinaleSet);
            if (!canAct) return;
            squeezeT -= Time.deltaTime;
            if (squeezeT > 0f) return;
            float k = Mathf.InverseLerp(squeezeFromAnger, 1f, anger);
            squeezeT = Mathf.Lerp(squeezeEveryCalm, squeezeEveryFurious, k) * Random.Range(0.8f, 1.2f);
            StartCoroutine(SqueezeLift(k));
        }

        IEnumerator SqueezeLift(float k)
        {
            squeezing = true;
            yanking = true; // the hand has him: no yank/poke at the same time
            float height = Mathf.Lerp(liftCalm, liftFurious, k), hold = Mathf.Lerp(holdCalm, holdFurious, k);
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            sfx.PlayOneShot(creak, 0.6f + 0.4f * k);
            edmund.SetFace("Worried");

            // Clench...
            yield return StringSnip.Animate(0.3f, t => { if (hand != null) hand.squeeze = t; });
            // ...and up he goes, legs dangling.
            float y0 = walker.transform.position.y;
            edmund.SetFace("Surprised");
            yield return StringSnip.Animate(0.35f, t => SetY(y0 + height * StringSnip.Ease(t)));
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                SetY(y0 + height + Mathf.Sin(t * 9f) * 0.04f * (0.5f + k)); // he jiggles up there
                yield return null;
            }
            // Dropped.
            yield return StringSnip.Animate(0.18f, t => SetY(y0 + height * (1f - t * t)));
            SetY(y0);
            sfx.PlayOneShot(thump, 0.5f + 0.5f * k);
            ScreenShake.Add(0.15f + 0.25f * k);
            edmund.SetFace(k > 0.6f ? "Dizzy" : "Sad");
            yield return StringSnip.Animate(0.25f, t => { if (hand != null) hand.squeeze = 1f - t; });
            if (hand != null) hand.squeeze = 0f;

            walker.holdAtX = null;
            walker.inputEnabled = true;
            yanking = false;
            squeezing = false;
        }

        void SetY(float y)
        {
            var p = walker.transform.position;
            p.y = y;
            walker.transform.position = p;
            if (stageCam != null) stageCam.liftY = Mathf.Max(0f, y) * cameraFollowsLift;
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
            walker.holdAtX = null;

            var tr = walker.transform;
            float x0 = tr.position.x, y0 = tr.position.y;
            float x1 = Mathf.Clamp(x0 + dir * pull, walker.set.WalkMinX, walker.set.WalkMaxX);
            float scale = Mathf.Abs(edmund.transform.lossyScale.y);
            float x = x0, lift = 0f, tilt = 0f, squeeze = 0f;
            Vector3 offset = Vector3.zero;
            bool dragging = false;
            edmund.SetFace("Surprised");

            // The whole move is one DOTween sequence; the loop below applies its values after the
            // walker's Update each frame, so nothing fights it.
            var seq = DOTween.Sequence().SetLink(gameObject);

            // 1. Wind-up: the hand clenches on the bar (fist drawing) and rears back away from the task.
            seq.Append(DOTween.To(() => squeeze, v => squeeze = v, 1f, yankWindup).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => offset, v => offset = v, new Vector3(-dir * 0.3f, -0.15f, 0f), yankWindup).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => tilt, v => tilt = v, dir * 6f, yankWindup).SetEase(Ease.OutQuad)); // he leans back against it

            // 2. The yank: the hand whips up and over toward the task, AHEAD of him; he follows a beat
            //    late, dangling from taut strings, his feet trailing.
            seq.AppendCallback(() =>
            {
                hand?.Jerk();
                sfx.PlayOneShot(whip);
                ScreenShake.Add(0.4f);
                if (yankFX && hand != null) HandFX.Flare(hand.GripPosition, dir, flareColor, ringColor);
                if (yankFX) HandFX.Dust(tr.position, dir, 12, dustColor);
                edmund.SetFace("Dizzy");
                dragging = true;
            });
            float pullT = yankDuration;
            seq.Append(DOTween.To(() => offset, v => offset = v, new Vector3(dir * 0.9f, 0.85f, 0f), pullT * 0.45f).SetEase(Ease.OutBack, 2.2f));
            seq.Join(DOTween.To(() => lift, v => lift = v, yankHeight, pullT * 0.5f).SetEase(Ease.OutCubic).SetDelay(0.05f));
            seq.Join(DOTween.To(() => x, v => x = v, x1, pullT).SetEase(Ease.InOutCubic).SetDelay(0.08f));
            seq.Join(DOTween.To(() => tilt, v => tilt = v, -dir * 22f, pullT * 0.45f).SetEase(Ease.OutQuad)); // swung toward the hand
            // The hand eases back over him as he catches up; he swings past and back.
            seq.Insert(seq.Duration() - pullT * 0.5f, DOTween.To(() => offset, v => offset = v, new Vector3(dir * 0.25f, 0.6f, 0f), pullT * 0.5f).SetEase(Ease.InOutSine));
            seq.Insert(seq.Duration() - pullT * 0.5f, DOTween.To(() => tilt, v => tilt = v, dir * 8f, pullT * 0.5f).SetEase(Ease.InOutSine));

            // 3. Dropped.
            seq.AppendCallback(() => dragging = false);
            seq.Append(DOTween.To(() => lift, v => lift = v, 0f, 0.17f).SetEase(Ease.InQuad));
            seq.Join(DOTween.To(() => offset, v => offset = v, new Vector3(0f, 0.25f, 0f), 0.17f).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => tilt, v => tilt = v, 0f, 0.17f));
            seq.AppendCallback(() =>
            {
                sfx.PlayOneShot(thump, 0.8f);
                ScreenShake.Add(0.2f);
                if (yankFX) HandFX.Dust(tr.position, -dir, 10, dustColor);
            });
            // 4. The hand lets go of its grip and settles, springy.
            seq.Append(DOTween.To(() => squeeze, v => squeeze = v, 0f, 0.3f).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => offset, v => offset = v, Vector3.zero, 0.45f).SetEase(Ease.OutElastic, 1f, 0.35f));

            float streakT = 0f;
            while (seq.IsActive() && !seq.IsComplete())
            {
                walker.Teleport(x);
                SetY(y0 + lift);
                tr.rotation = Quaternion.Euler(0f, 0f, tilt);
                if (hand != null) { hand.squeeze = squeeze; hand.pullOffset = offset; }

                // Speed lines streaming off him while he's hauled along.
                if (dragging && yankFX && (streakT -= Time.deltaTime) <= 0f)
                {
                    streakT = 0.025f;
                    var at = tr.position + new Vector3(-dir * Random.Range(0.1f, 0.4f), Random.Range(0.15f, 2.1f) * scale, -0.2f);
                    HandFX.Streak(at, new Vector3(-dir * Random.Range(3f, 5f), Random.Range(-0.3f, 0.3f), 0f), streakColor);
                }
                yield return null;
            }

            walker.Teleport(x1);
            SetY(y0);
            if (hand != null) { hand.squeeze = 0f; hand.pullOffset = Vector3.zero; }
            yield return new WaitForSeconds(0.05f);
            walker.inputEnabled = true;
            yanking = false;
        }
    }
}

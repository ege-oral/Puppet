using System.Collections;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// The finale. After the gold cut, the hand comes back: it grabs Edmund, carries him up into
    /// the dark and drops him on a bare puppet-theatre stage.
    ///  Phase 1 (here): run right while shadow fists rain from above. A dark disc on the floor
    ///  warns where a fist will land; go back and forth to dodge. Caught under the cage: two
    ///  neighbouring letters come up (the usual letter caps and keyboard), mash them in turn to
    ///  break out (a few seconds; no knock-back). (Without the cage art, a hit knocks him a few steps back
    ///  (no death, no restart). Reaching the door ends the phase.
    ///  Phase 2 (FinaleDuel): the real hand waits at the door, an accordion duel (Tame the Hand).
    /// </summary>
    public class FinaleBoss : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public PuppeteerHand hand;
        public StageCamera stageCam;
        public StageDirector director;
        public FinaleSet finale;

        [Header("The grab")]
        public float grabLift = 10f;
        public float handScale = 2.2f;

        [Header("Phase 1: shadow fists")]
        [Tooltip("Seconds between fists at the start / near the door.")]
        public float fistEveryStart = 1.4f, fistEveryEnd = 0.6f;
        [Tooltip("Warning time: the shadow on the floor grows, then the fist lands.")]
        public float telegraph = 0.85f;
        public float hitRadius = 0.8f;
        [Tooltip("How far a hit knocks him back (to the left).")]
        public float knockback = 1.6f;
        [Tooltip("The falling fists: the hand drawing, tinted to a shadow that still reads on the dark stage.")]
        public Color fistTint = new(0.24f, 0.17f, 0.27f);
        public float invulnerable = 1.0f;

        [Header("Drawn hand (no control bar): grabs him directly, then brings the iron cage")]
        [Tooltip("The hand coming down, fingers open like a claw.")]
        public Sprite grabOpenSprite;
        [Tooltip("The hand closed around his waist; the gap in the grip is where Edmund goes.")]
        public Sprite grabClosedSprite;
        [Tooltip("Phase 1: the hand holding the iron cage it slams down over him (instead of the shadow fists).")]
        public Sprite cageHandSprite;
        [Tooltip("World units per drawing pixel for the cage hand.")]
        public float artScale = 0.0065f;
        [Tooltip("World units per drawing pixel for the grabbing hand (a little smaller than the cage hand).")]
        public float grabArtScale = 0.0054f;
        [Tooltip("How long the cage takes to slam down once it starts falling.")]
        public float slamSeconds = 0.35f;
        [Tooltip("Caught under the cage: he's stuck this long before it lifts and he stumbles back (only without the break-out).")]
        public float trapHold = 0.9f;

        [Header("Caught: break out of the cage")]
        [Tooltip("Mash two neighbouring keys in turn to get out (instead of being knocked back).")]
        public bool mashToEscape = true;
        [Tooltip("Alternating presses needed to break out.")]
        public int escapePresses = 14;
        [Tooltip("Presses' worth the bar loses per second when he stops (keep pressing!).")]
        public float escapeDrain = 2f;
        // Measured on the drawings (pixels, top-left origin).
        static readonly Vector2 GripGapPx = new(281f, 616f);   // HandGrab_Closed: centre of the grip
        const float CageBottomPx = 855f, CageCentrePx = 234f;  // HandCage_*: bottom ring, cage axis
        const float TorsoAboveFeet = 1.3f;
        bool Drawn => grabOpenSprite != null && grabClosedSprite != null;

        public enum Phase { None, Grab, Run, AtDoor }
        public Phase Current { get; private set; }
        public int Hits { get; private set; }
        public event System.Action Phase1Done;

        float spawnT, invulnT;
        Light spot;
        bool knocked;
        Transform trapCage;          // the cage that has him (rattles with every press)
        Vector3 trapCageRest;
        bool brokeOut;
        AudioClip rattle;
        AudioSource sfx;
        AudioClip thud, whoosh, ouch;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            thud = ProceduralAudio.Blip(70f, 0.6f, 0.25f);
            whoosh = ProceduralAudio.Blip(260f, 0.3f, 0.2f);
            ouch = ProceduralAudio.Blip(180f, 0.4f, 0.15f);
            rattle = ProceduralAudio.Blip(520f, 0.3f, 0.05f);
        }

        /// <summary>The hand grabs Edmund and drops him on the bare stage; Phase 1 begins.</summary>
        public void Begin()
        {
            if (Current != Phase.None) return;
            StartCoroutine(Grab());
        }

        IEnumerator Grab()
        {
            Current = Phase.Grab;
            walker.inputEnabled = false;
            float x = walker.transform.position.x;
            walker.holdAtX = x;
            yield return new WaitForSeconds(0.6f);

            // The hand comes back down, bigger and angrier, and closes on him.
            var big = BigHand();
            var t = big.transform;
            sfx.PlayOneShot(whoosh);
            // The drawn hand comes down open, like a claw, and closes around his waist.
            yield return StringSnip.Animate(0.55f, u => t.position = HandAt(x, 0f) + Vector3.up * Mathf.Lerp(10f, 0f, 1f - (1f - u) * (1f - u)));
            if (Drawn) SetHandSprite(big, grabClosedSprite);
            ScreenShake.Add(0.4f);
            edmund.SetFace("Surprised");
            yield return new WaitForSeconds(0.25f);

            // Up into the dark with him.
            yield return StringSnip.Animate(0.9f, u =>
            {
                float y = grabLift * u * u * u;
                Lift(y);
                t.position = HandAt(x, y);
            });
            yield return new WaitForSeconds(0.3f);

            // Out of sight: the bare stage.
            float newX = finale.LandingX;
            walker.holdAtX = null;
            walker.Teleport(newX);
            walker.holdAtX = newX;
            director.Place(finale);
            stageCam.SwitchSet(finale, new Vector3(newX - x, 0f, 0f));
            x = newX;
            yield return null;

            // Dropped on stage, then the hand lets go and rises out of frame.
            yield return StringSnip.Animate(1.1f, u =>
            {
                float y = grabLift * (1f - (1f - Mathf.Pow(1f - u, 3f)));
                Lift(y);
                t.position = HandAt(x, y);
            });
            Lift(0f);
            ScreenShake.Add(0.3f);
            edmund.SetFace("Dizzy");
            if (Drawn) SetHandSprite(big, grabOpenSprite); // lets go
            var letGo = t.position;
            yield return StringSnip.Animate(0.6f, u => t.position = letGo + Vector3.up * (u * u * 12f));
            Destroy(big.gameObject);

            walker.holdAtX = null;
            walker.inputEnabled = true;
            Current = Phase.Run;
            spawnT = 1.0f; // a breath before the first fist
            Hits = 0;
        }

        /// <summary>Dev skip: Phase 1 done, Edmund at the door.</summary>
        public void DevSkipRun()
        {
            if (Current != Phase.Run) return;
            walker.Teleport(finale.EndDoor.position.x - 0.9f);
        }

        /// <summary>Dev cheat: back to the start of the run (the fists start over).</summary>
        public bool DevRestartRun()
        {
            if (Current != Phase.Run) return false;
            walker.Teleport(finale.LandingX);
            Hits = 0;
            spawnT = 1.0f;
            return true;
        }

        /// <summary>Scale that makes <paramref name="sp"/> this many world units wide.</summary>
        static float FitWidth(Sprite sp, float width) =>
            sp == null ? 1f : width / (sp.rect.width / sp.pixelsPerUnit);

        void Lift(float y)
        {
            var p = walker.transform.position;
            p.y = y;
            walker.transform.position = p;
            stageCam.liftY = y;
        }

        /// <summary>Where the grabbing hand sits with Edmund's feet at <paramref name="feetY"/>: the grip
        /// gap on his waist (drawn hand), or above his head (the old hand with the bar).</summary>
        Vector3 HandAt(float x, float feetY)
        {
            if (!Drawn) return new Vector3(x, feetY + 2.1f, -0.1f);
            var r = grabClosedSprite.rect;
            float dx = (GripGapPx.x - r.width * 0.5f) * grabArtScale, dy = (r.height * 0.5f - GripGapPx.y) * grabArtScale;
            return new Vector3(x - dx, feetY + TorsoAboveFeet - dy, -0.1f);
        }

        void SetHandSprite(SpriteRenderer sr, Sprite sp)
        {
            sr.sprite = sp;
            sr.transform.localScale = Vector3.one * (grabArtScale * sp.pixelsPerUnit);
        }

        SpriteRenderer BigHand()
        {
            if (Drawn)
            {
                var d = new GameObject("The Hand (grab)").AddComponent<SpriteRenderer>();
                d.sortingOrder = 30; // in front of him: he's in its fist
                SetHandSprite(d, grabOpenSprite);
                return d;
            }
            var sr = new GameObject("The Hand (grab)").AddComponent<SpriteRenderer>();
            sr.sprite = hand != null ? hand.HandSprite : null;
            sr.color = hand != null ? Color.Lerp(Color.white, hand.angrySkin, 1f) : Color.white;
            sr.sortingOrder = 30;
            sr.transform.localScale = Vector3.one * FitWidth(sr.sprite, handScale * 1.5f); // world width
            return sr;
        }

        void LateUpdate()
        {
            // A follow spot from the front of house while he's on the bare stage.
            bool onStage = walker.set == finale;
            if (onStage && spot == null)
            {
                spot = new GameObject("Follow Spot").AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.88f, 0.7f);
                spot.intensity = 60f;
                spot.range = 30f;
                spot.spotAngle = 32f;
                spot.innerSpotAngle = 18f;
                spot.shadows = LightShadows.Soft;
            }
            if (spot != null)
            {
                spot.enabled = onStage;
                var p = walker.transform.position;
                var target = new Vector3(p.x, 1.2f, 0.5f);
                spot.transform.position = Vector3.Lerp(spot.transform.position == Vector3.zero ? target : spot.transform.position,
                    new Vector3(p.x - 1.5f, 7f, -9f), 1f - Mathf.Exp(-6f * Time.deltaTime));
                spot.transform.rotation = Quaternion.LookRotation(target - spot.transform.position);
            }
        }

        void Update()
        {
            if (Current != Phase.Run) return;
            float x = walker.transform.position.x;
            invulnT -= Time.deltaTime;

            // Reached the door: the fists stop. (Phase 2 takes it from here.)
            if (x >= finale.EndDoor.position.x - 1.0f)
            {
                Current = Phase.AtDoor;
                edmund.SetFace("Happy");
                Phase1Done?.Invoke();
                return;
            }

            float progress = Mathf.InverseLerp(finale.LandingX, finale.EndDoor.position.x, x);
            if (knocked) return; // trapped: no new cages until he's out
            spawnT -= Time.deltaTime;
            if (spawnT <= 0f)
            {
                spawnT = Mathf.Lerp(fistEveryStart, fistEveryEnd, progress) * Random.Range(0.85f, 1.15f);
                float r = Random.value;
                if (r < 0.55f) Fist(x + Random.Range(1.2f, 3.6f));        // ahead: stop or step back
                else if (r < 0.8f) Fist(x + Random.Range(-0.3f, 0.3f));   // on him: move!
                else if (progress > 0.5f) { Fist(x + 1.6f); Fist(x + 3.8f); } // a pair (second half only): find the gap
                else Fist(x + Random.Range(1.5f, 3.2f));
            }
        }

        void Fist(float x)
        {
            x = Mathf.Clamp(x, finale.WalkMinX, finale.EndDoor.position.x - 1.6f);
            StartCoroutine(FistFall(x));
        }

        IEnumerator FistFall(float x)
        {
            // Warning: a shadow disc grows on the floor where it will land.
            var disc = Prims.GlowBox(null, "Fist Shadow", new Vector3(x, 0.02f, 0f), new Vector3(0.2f, 0.004f, 0.15f), new Color(0.02f, 0.01f, 0.02f), PrimitiveType.Cylinder);
            var fist = new GameObject(cageHandSprite != null ? "Cage Hand" : "Shadow Fist").AddComponent<SpriteRenderer>();
            bool cage = cageHandSprite != null;
            fist.sprite = cage ? cageHandSprite : hand != null ? hand.HandSprite : null;
            var tint = cage ? Color.white : fistTint; // the cage keeps its drawn colours
            fist.color = new Color(tint.r, tint.g, tint.b, 0f);
            fist.sortingOrder = 25; // in front of him: caught, he's behind the bars
            fist.transform.localScale = Vector3.one * (cage ? artScale * fist.sprite.pixelsPerUnit : FitWidth(fist.sprite, 2.4f));
            // Cage: its bottom ring lands on the floor, its axis over the mark.
            float landY = cage ? (CageBottomPx - fist.sprite.rect.height * 0.5f) * artScale : 0.9f;
            float axisX = cage ? x + (fist.sprite.rect.width * 0.5f - CageCentrePx) * artScale : x;
            float hoverLow = cage ? landY + 3.2f : 4.3f;
            float fall = cage ? Mathf.Min(slamSeconds, telegraph * 0.5f) : 0.2f;
            for (float t = 0f; t < telegraph; t += Time.deltaTime)
            {
                float k = t / telegraph;
                disc.localScale = new Vector3(Mathf.Lerp(0.2f, 1.7f, k), 0.004f, Mathf.Lerp(0.15f, 1.1f, k));
                // The fist sinks into view above its target (you see it coming), then slams down.
                float f = Mathf.Clamp01((t - (telegraph - fall)) / fall);
                float hover = Mathf.Lerp(hoverLow + 4.7f, hoverLow, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / (telegraph - fall)), 3f));
                fist.transform.position = new Vector3(axisX, Mathf.Lerp(hover, landY, f * f), -0.3f);
                fist.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(k * 2f) * (cage ? 1f : 0.95f));
                yield return null;
            }
            fist.transform.position = new Vector3(axisX, landY, -0.3f);

            // Impact.
            ScreenShake.Add(0.3f);
            sfx.pitch = Random.Range(0.85f, 1.05f);
            sfx.PlayOneShot(thud);
            bool caught = false;
            if (Current == Phase.Run && invulnT <= 0f && !knocked && Mathf.Abs(walker.transform.position.x - x) < hitRadius)
            {
                caught = true;
                if (cage) { trapCage = fist.transform; trapCageRest = fist.transform.position; brokeOut = false; }
                StartCoroutine(Knocked());
            }
            // Caught under the cage: it stays down until he breaks out (or a moment, without the break-out).
            if (cage && caught)
            {
                if (mashToEscape) { while (!brokeOut && Current == Phase.Run) yield return null; }
                else yield return new WaitForSeconds(trapHold);
                trapCage = null;
            }

            var down = fist.transform.position;
            bool burst = cage && caught && mashToEscape;
            for (float t = 0f; t < 1f; t += Time.deltaTime / (burst ? 0.3f : 0.35f))
            {
                var c = fist.color; c.a = (cage ? 1f : 0.95f) * (1f - t); fist.color = c;
                if (cage) fist.transform.position = down + Vector3.up * (t * (burst ? 9f : t * 4f));
                disc.localScale *= 0.96f;
                yield return null;
            }
            Destroy(fist.gameObject);
            Destroy(disc.gameObject);
        }

        // Break out with the letter game itself: two neighbouring letters come up as the usual caps (the
        // keyboard slides up, those keys shake), pressed in turn, fast; the gold dots under them fill.
        // Every press rattles the cage and jolts it higher. Full: the caps fly off and the cage lifts.
        IEnumerator BreakOut(float x)
        {
            var perf = FindFirstObjectByType<StreetPerformance>();
            var game = perf != null ? perf.game : null;
            if (game == null) { yield return new WaitForSeconds(trapHold); yield break; }
            var routine = perf.routine;

            // A random neighbouring pair of letters (single presses: keyboard ghosting can't bite here).
            int row = Random.Range(0, 3);
            int letters = row == 0 ? 10 : row == 1 ? 9 : 7; // (letters only: no ; , . /)
            int c = Random.Range(0, letters - 1);
            var a = KeyLayout.Rows[row][c];
            var b = KeyLayout.Rows[row][c + 1];

            bool done = false;
            float shake = 0f;
            System.Action<Balloon> onPress = _ => { shake = 1f; sfx.pitch = Random.Range(0.9f, 1.15f); sfx.PlayOneShot(rattle, 0.5f); };
            game.MashPressed += onPress;
            if (routine != null) routine.externalTask = true; // the keyboard slides up, as for any letters
            if (stageCam != null) stageCam.FrameTask(new Vector3(x, 0f, 0f)); // framed like any task: he stays above the keyboard
            var view = FindFirstObjectByType<BalloonView>();
            if (view != null) view.mashBeside = null; // centred on screen (beside him they ran off the right edge)
            game.RunMash(a, b, escapePresses, escapeDrain, () => done = true);

            while (!done && Current == Phase.Run)
            {
                float k = game.MashProgress / Mathf.Max(1, game.MashNeeded);
                shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 6f);
                // The cage rattles with each press, and jolts a little higher the closer he is to getting out.
                if (trapCage != null)
                    trapCage.position = trapCageRest + new Vector3(Mathf.Sin(Time.time * 70f) * 0.06f * shake, 0.18f * k * k + 0.05f * shake, 0f);
                // He shakes the bars with it.
                walker.transform.position = new Vector3(x + Mathf.Sin(Time.time * 60f) * 0.03f * shake, walker.transform.position.y, walker.transform.position.z);
                yield return null;
            }
            if (!done) game.CancelMash();
            if (view != null) view.mashBeside = null;
            game.MashPressed -= onPress;
            if (routine != null) routine.externalTask = false;
            if (stageCam != null) stageCam.EndTask();
            sfx.pitch = 1f;
            sfx.PlayOneShot(whoosh);
        }

        IEnumerator Knocked()
        {
            knocked = true;
            Hits++;
            invulnT = invulnerable;
            sfx.pitch = 1f;
            sfx.PlayOneShot(ouch);
            ScreenShake.Add(0.4f);
            edmund.SetFace("Dizzy");
            walker.inputEnabled = false;
            float x = walker.transform.position.x;
            if (cageHandSprite != null && mashToEscape)
            {
                // Trapped: he breaks out himself (two neighbouring keys, in turn, fast). No knock-back.
                walker.holdAtX = x;
                edmund.SetFace("Worried");
                yield return BreakOut(x);
                brokeOut = true;
                edmund.SetFace("Happy");
                ScreenShake.Add(0.25f);
                walker.holdAtX = null;
                walker.inputEnabled = true;
                invulnT = invulnerable; // a moment to step away
                knocked = false;
                yield break;
            }
            if (cageHandSprite != null)
            {
                // Stuck under the cage first: he rattles the bars until it lifts.
                walker.holdAtX = x;
                for (float t = 0f; t < trapHold; t += Time.deltaTime)
                {
                    walker.transform.position = new Vector3(x + Mathf.Sin(t * 60f) * 0.04f, walker.transform.position.y, walker.transform.position.z);
                    yield return null;
                }
            }
            walker.holdAtX = Mathf.Max(finale.WalkMinX, x - knockback);
            // A little bounce as he's thrown back.
            float y0 = walker.transform.position.y;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                var p = walker.transform.position;
                p.y = y0 + Mathf.Sin(t * Mathf.PI) * 0.5f;
                walker.transform.position = p;
                yield return null;
            }
            var q = walker.transform.position; q.y = y0; walker.transform.position = q;
            walker.holdAtX = null;
            walker.inputEnabled = true;
            knocked = false;
        }
    }
}

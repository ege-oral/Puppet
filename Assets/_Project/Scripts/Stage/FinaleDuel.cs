using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// Finale Phase 2: Tame the Hand, an accordion duel. At the door the real hand comes down.
    /// Each round it plays a call (low sour notes, a finger jab on every beat), then Edmund answers:
    /// bellows + melody, the street show's controls. The hand's fingers are the DON'T keys.
    ///  - While he answers, the hand sinks toward him as the bellows strain; a burst or a pop and
    ///    it lunges (a knock, no death) and the same answer comes back at once.
    ///  - Every answer he finishes ties one of his old strings (bronze, silver, gold) to the hand,
    ///    and from then on his bellows yank it about: the puppeteer becomes the puppet.
    ///  - After the last, it hangs bound in his strings, twitching, then crashes to the floor beside
    ///    the door and an iron cage drops from the flies over it: trapped. The player walks Edmund
    ///    to the door and presses Up to leave: the curtain call.
    /// The cage-trap version (Edmund inside the cage, the hand only holding it) is kept behind
    /// <see cref="cageInDuel"/>; by default Phase 2 is fought against the hand itself.
    /// </summary>
    public class FinaleDuel : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public PuppeteerHand hand;
        public StageCamera stageCam;
        public FinaleBoss finale;
        public FinaleSet finaleSet;
        public StreetPerformance performance;
        public Bellows bellows;
        public SpeechBubble bubble;

        [Header("Duel")]
        public string startLine = "Not anymore.";
        [Tooltip("The final boss: Edmund's answers, one per round, longer, faster and with more DON'Ts each time. Its DON'T keys are the hand's fingers.")]
        public List<TaskSpec> bossRounds = new()
        {
            new TaskSpec { name = "Boss 1", length = 4, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 2f, waitForRelease = false },
            new TaskSpec { name = "Boss 2", length = 5, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 1.75f, waitForRelease = false },
            new TaskSpec { name = "Boss 3", length = 5, cursedIndices = new[] { 0, 2, 4 }, beatsPerBalloon = 1.5f, waitForRelease = false },
            new TaskSpec { name = "Boss 4", length = 6, cursedIndices = new[] { 1, 2, 4 }, beatsPerBalloon = 1.5f, waitForRelease = false },
        };
        [Tooltip("Bellows beats per stroke in each round (quicker as it goes).")]
        public float[] bossStrokeBeats = { 1.5f, 1.5f, 1f, 1f };
        [Tooltip("Beats before the bellows can strain after the call (time to start pumping).")]
        public float bossGraceBeats = 1f;

        [Header("The hand")]
        [Tooltip("Width of the duel hand (a little smaller than its first entrance, so it fits the duel camera).")]
        public float duelHandWidth = 2.0f;
        [Tooltip("Where its centre hovers, relative to Edmund's feet: up to his right, above the door, clear of the letters and inside the duel camera.")]
        public Vector2 handHover = new(1.55f, 2.05f);
        [Tooltip("Lunging at him (a sour note, or the bellows straining): its centre comes down to this height...")]
        public float handLowY = 1.35f;
        [Tooltip("...and this close beside him (x from his feet).")]
        public float handReachX = 0.75f;
        [Tooltip("Once on strings, how far his bellows yank it up and down.")]
        public float puppetYank = 0.45f;

        [Header("Phase 2 opponent")]
        [Tooltip("Off: the duel is against the hand itself (it ends bound in his strings, caged). On: the cage-trap version (he plays inside the cage the hand holds).")]
        public bool cageInDuel = false;
        [Tooltip("The empty iron cage (Art/Characters/Cage.png): at the end it drops over the bound hand.")]
        public Sprite cageAlone;
        [Tooltip("Seconds the beaten hand hangs bound and twitching before it crashes down.")]
        public float boundSeconds = 1.2f;
        [Tooltip("Trapped: the beaten hand's cage stands this far right of the door's edge (full size, in front). The camera is let a little further right to keep it all in view.")]
        public float cageGapFromDoor = 0.06f;
        [Tooltip("The cage around it: this much wider than the hand.")]
        public float cageAroundHand = 1.05f;
        [Tooltip("Free: within this distance of the door, Up leaves through it.")]
        public float doorRange = 0.9f;
        [Tooltip("The sign over the door once he's free (Up at the door leaves).")]
        public string exitSign = "Escape";

        [Header("The iron cage (drawn hand holding it)")]
        [Tooltip("The hand with the cage: intact, 1 bar bent, 2 bars bent, broken. Every answer bends one more.")]
        public Sprite[] cageStates = new Sprite[0];
        public float artScale = 0.0065f;
        [Tooltip("While it waits, the cage hangs beside him (to his right), bottom this high off the floor.")]
        public float cageWaitBottom = 0.9f;
        public float cageWaitSide = 1.6f;
        [Tooltip("Straining bellows / a sour note bring it over him and down to this height (0 = on the floor).")]
        public float cageTrapBottom = 0.05f;
        [Tooltip("At the door he thinks he's free... then the cage comes down over him and stays; he plays his way out.")]
        public bool trapInside = true;
        public string freeLine = "Free...?";

        [Header("Ending: a happy salute, then the curtain closes (like the main menu's)")]
        [Tooltip("Curtain panels (same art as the main menu's). Empty = the placeholder velvet.")]
        public Sprite curtainLeft, curtainRight;
        [Tooltip("Seconds he holds the salute before the curtains start to close.")]
        public float saluteHold = 0.6f;
        [Tooltip("Seconds the closed curtain holds before a key press goes back to the menu.")]
        public float curtainHoldSeconds = 3f;
        [Tooltip("Scene a key press loads once the curtain has closed. Empty = stay on the closed curtain.")]
        public string menuScene = "MainMenu";
        [Tooltip("Card the curtains reopen onto after the salute (Art/UI/UI_ToBeContinued). Empty = the curtains stay shut.")]
        public Sprite endCard;
        [Tooltip("The theatre the card and credits play in (Art/UI/Menu/UI_MenuBackdrop: arched proscenium, red curtains). Empty = a dark stage, no credits.")]
        public Sprite creditsBackdrop;
        [Tooltip("Rolled up after the card, in this order.")]
        public string[] credits = { "Unstrung", "team EG2F", "Deniz", "Ege", "Efe" };
        [Tooltip("After the credits Edmund walks to the middle of the stage, stops dead and says this. Empty = no walk-on.")]
        public string endingLine = "It was all you... wasn't it?";
        [Tooltip("Out of the broken cage he steps this far (negative = back to the left, into the light, clear of the cage that drops on the hand).")]
        public float stepOut = -2.6f;
        const float CageBottomPx = 855f, CageCentrePx = 234f; // on the HandCage drawings
        bool CageMode => cageInDuel && cageStates != null && cageStates.Length >= 4 && cageStates[0] != null;
        bool Trapped => CageMode && trapInside && Current is State.Intro or State.Call or State.Answer;
        float trapX;
        int cageState;

        static readonly Color[] StringColors =
        {
            new(0.8f, 0.5f, 0.25f),   // bronze
            new(0.8f, 0.83f, 0.88f),  // silver
            new(1f, 0.8f, 0.3f),      // gold
            new(0.92f, 0.88f, 0.78f), // a plain string: the last one
        };
        static readonly float[] CallRoots = { 110f, 87.31f, 65.41f, 98f }; // Am F C G, an octave down

        public enum State { None, Intro, Call, Answer, Won, Done }
        public State Current { get; private set; }
        public bool Active => Current is not State.None and not State.Done;
        public int Lunges { get; private set; }
        /// <summary>The hand is gone: Edmund is free (the ending takes it from here).</summary>
        public event System.Action Phase2Done;

        SpriteRenderer big;
        readonly List<LineRenderer> strings = new();
        readonly List<LineRenderer> wraps = new(); // the loops tied round the hand
        float twitch, twitchK;
        Vector3? grounded;          // the beaten hand lies here (on the floor, beside the door)
        Transform sign, signKey;    // "Escape" over the door
        float signShow, keyBounce;
        SpriteRenderer floorCage;
        bool atDoorShown, leaving, upWasDown;
        float dip, jab, enter, haul;
        float baseStroke;
        Vector3 handPos;
        AudioSource sfx;
        AudioClip thud, whoosh, snap;
        readonly Dictionary<int, AudioClip> callNotes = new();
        BalloonGame Game => performance.game;
        float Spb => bellows.clock != null ? bellows.clock.SecondsPerBeat : 0.8f;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            thud = ProceduralAudio.Blip(70f, 0.6f, 0.25f);
            whoosh = ProceduralAudio.Blip(260f, 0.3f, 0.2f);
            snap = ProceduralAudio.Blip(1500f, 0.35f, 0.08f);
            if (finale != null) finale.Phase1Done += Begin;
            if (Game != null) Game.BalloonPopped += OnPopped;
        }

        void OnDestroy()
        {
            if (finale != null) finale.Phase1Done -= Begin;
            if (Game != null) Game.BalloonPopped -= OnPopped;
        }

        public void Begin()
        {
            if (Current != State.None) return;
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Current = State.Intro;
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            baseStroke = bellows.beatsPerStroke;

            if (!CageMode || trapInside)
            {
                // He made it to the door. Free...?
                edmund.SetFace("Happy");
                bubble.Show(edmund.transform, freeLine, upKeyHint: false);
                yield return new WaitForSeconds(1.2f);
                bubble.Hide();
                trapX = walker.transform.position.x;
            }

            // The real hand comes down in front of the door.
            big = new GameObject("The Hand (duel)").AddComponent<SpriteRenderer>();
            big.sortingOrder = 30;
            if (CageMode)
            {
                // It comes back with the iron cage, to put him in it for good.
                cageState = 0;
                big.sprite = cageStates[0];
                big.color = Color.white;
                big.transform.localScale = Vector3.one * (artScale * big.sprite.pixelsPerUnit);
            }
            else
            {
                big.sprite = hand != null ? hand.HandSprite : null;
                big.color = hand != null ? hand.angrySkin : Color.white;
                big.transform.localScale = Vector3.one * FitWidth(big.sprite, duelHandWidth);
                // Its sleeve runs up into the dark (no floating cuff); the skin tint stays on the hand only.
                if (hand != null) hand.AddSleeveTo(big, big.sortingOrder);
            }
            handPos = HoverPoint() + Vector3.up * 9f;
            big.transform.position = handPos;
            sfx.PlayOneShot(whoosh);
            // Trapped: no warning, it just slams down over him.
            bool slam = !CageMode || trapInside; // no warning: it just comes down at him
            yield return StringSnip.Animate(slam ? 0.35f : 0.6f, u => enter = slam ? u * u : StringSnip.Ease(u));
            enter = 1f;
            ScreenShake.Add(slam ? 0.6f : 0.35f);
            sfx.PlayOneShot(thud);
            edmund.SetFace(slam ? "Surprised" : "Worried");
            yield return new WaitForSeconds(0.5f);

            // He doesn't run this time.
            bubble.Show(edmund.transform, startLine, upKeyHint: false);
            yield return new WaitForSeconds(1.3f);
            bubble.Hide();
            edmund.SetFace("Happy");
            walker.holdAtX = null;
            StartShow();
        }

        void StartShow()
        {
            Current = State.Call;
            performance.StartContest(walker.transform.position.x, bossRounds, OnShowDone, Call, OnAnswered, duel: true);
        }

        // ---------- each round ----------

        // The hand's call: the bellows rest, it jabs a sour note on every beat.
        IEnumerator Call(int round)
        {
            Current = State.Call;
            bellows.End();
            yield return new WaitForSeconds(Spb * 0.5f);
            int notes = bossRounds[round].length;
            float root = CallRoots[round % CallRoots.Length];
            for (int i = 0; i < notes; i++)
            {
                if (!performance.Playing) yield break;
                float f = root * Mathf.Pow(2f, (i % 2 == 0 ? 0 : (i % 4 == 1 ? 6 : 1)) / 12f); // tritones and semitones
                sfx.pitch = 1f;
                sfx.PlayOneShot(CallNote(f), 0.7f);
                jab = 1f;
                ScreenShake.Add(0.12f);
                yield return new WaitForSeconds(Spb);
            }
            // His turn.
            bellows.beatsPerStroke = round < bossStrokeBeats.Length ? bossStrokeBeats[round] : baseStroke;
            bellows.Begin(bossGraceBeats);
            Current = State.Answer;
        }

        void OnAnswered(int round, float score)
        {
            // His music ties one of his old strings to the hand.
            if (round < StringColors.Length) StartCoroutine(TieString(StringColors[round]));
            // ...and bends one more bar of the cage; the third answer breaks it open.
            if (CageMode && big != null)
            {
                cageState = Mathf.Min(cageState + 1, cageStates.Length - 1);
                if (cageStates[cageState] != null) big.sprite = cageStates[cageState];
                sfx.PlayOneShot(thud, 0.8f);
            }
            sfx.PlayOneShot(snap);
            ScreenShake.Add(0.25f);
            dip = 1.2f; // knocked up and back
            edmund.SetFace("Laughing");
        }

        void OnPopped(Balloon b)
        {
            if (Current != State.Answer) return;
            // A sour note: the hand lunges at him. No death; the same answer comes back.
            Lunges++;
            // Inside the cage: the hand jerks it up and slams it down again around him.
            dip = Trapped ? 0.55f : -(HoverPoint().y - LowestY + (CageMode ? 0f : 0.6f));
            sfx.PlayOneShot(thud);
            ScreenShake.Add(0.35f);
            edmund.SetFace("Dizzy");
        }

        void OnShowDone(float score)
        {
            if (Current is not (State.Call or State.Answer)) return; // dev skip already took over
            bellows.beatsPerStroke = baseStroke;
            if (score < 0f) { StartShow(); return; } // (no walking off a duel, but just in case)
            StartCoroutine(Won());
        }

        IEnumerator Won()
        {
            Current = State.Won;
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            edmund.SetFace("Laughing");

            if (CageMode && trapInside)
            {
                // The cage is broken: he steps out through the bent bars.
                yield return new WaitForSeconds(0.4f);
                walker.holdAtX = walker.transform.position.x + stepOut;
                yield return new WaitForSeconds(0.9f);
            }
            // It jerks to his chord on its new strings...
            for (int i = 0; i < 2; i++)
            {
                dip = i % 2 == 0 ? 0.6f : -0.4f;
                sfx.PlayOneShot(snap, 0.5f);
                yield return new WaitForSeconds(Spb);
            }

            if (!CageMode && big != null)
            {
                // ...hangs bound, twitching, unable to get free...
                for (float t = 0f; t < boundSeconds; t += Time.deltaTime)
                {
                    if (Random.value < Time.deltaTime * 3f) { twitch = Random.Range(-1f, 1f); sfx.PlayOneShot(snap, 0.25f); }
                    yield return null;
                }
                twitch = 0f;
                // ...crashes to the floor right of the door (full size, in front: it still reads over the curtains)...
                grounded = FloorSpot();
                LetCameraSee(grounded.Value.x + big.bounds.extents.x * cageAroundHand);
                sfx.PlayOneShot(whoosh);
                yield return new WaitForSeconds(0.35f);
                ScreenShake.Add(0.5f);
                sfx.PlayOneShot(thud);
                yield return new WaitForSeconds(0.3f);
                // ...and the iron cage drops from the flies over it. Trapped.
                if (cageAlone != null) yield return CageOnTheFloor();
            }
            else
            {
                // (cage-trap version: the strings haul it up into the dark)
                sfx.PlayOneShot(whoosh);
                yield return StringSnip.Animate(0.9f, u => haul = u * u * 14f);
                foreach (var s in strings) Destroy(s.gameObject);
                strings.Clear();
                if (big != null) Destroy(big.gameObject);
                big = null;
            }

            // Free. His to walk now: to the door, Up to leave.
            BuildExitSign();
            edmund.SetFace("Happy");
            Current = State.Done;
            Phase2Done?.Invoke();
            KeepOffTheCage();
            walker.holdAtX = null;
            walker.inputEnabled = true;
        }

        // The door drawing (Finale_Door_Closed): opaque from x 122 to 901 and y 117 to 1483 of 1024 x 1536.
        const float DoorOpaqueRight = 901f / 1024f, DoorOpaqueBottom = 1483f / 1536f;

        SpriteRenderer DoorArt()
        {
            var door = finaleSet != null ? finaleSet.EndDoor : null;
            return door != null ? door.Find("DoorArt")?.GetComponent<SpriteRenderer>() : null;
        }

        // The beaten hand lands on the stage floor in front (the plane it fought in), full size, its cage
        // just right of the door: over the dark side wing, not the busy curtains.
        Vector3 FloorSpot()
        {
            var hb = big.bounds;
            float z = big.transform.position.z;
            float cageHalf = hb.extents.x * cageAroundHand;
            float doorRight = walker.transform.position.x + 1f;
            var art = DoorArt();
            if (art != null)
            {
                var b = art.bounds;
                doorRight = OnPlane(new Vector3(b.min.x + b.size.x * DoorOpaqueRight, b.center.y, art.transform.position.z), z).x;
            }
            return new Vector3(doorRight + cageGapFromDoor + cageHalf, hb.extents.y * 1.02f, z);
        }

        // The stage's right end (and with it the camera's) moves out just enough to frame the cage.
        void LetCameraSee(float rightX)
        {
            if (finaleSet == null) return;
            float need = rightX + 0.35f - finaleSet.WorldMaxX;
            if (need > 0f) finaleSet.maxX += need;
        }

        float FloorY()
        {
            var art = DoorArt();
            if (art == null) return 0f;
            var b = art.bounds;
            return b.max.y - b.size.y * DoorOpaqueBottom;
        }

        // A point seen through the camera, moved onto the plane at depth z (where Edmund walks: z = 0).
        static Vector3 OnPlane(Vector3 p, float z)
        {
            var cam = Camera.main;
            if (cam == null) return new Vector3(p.x, p.y, z);
            var r = cam.ViewportPointToRay(cam.WorldToViewportPoint(p));
            float t = (z - r.origin.z) / r.direction.z;
            return r.origin + r.direction * t;
        }

        // Where the door is for Edmund (his depth): its middle, and its right edge.
        float DoorXForHim()
        {
            var art = DoorArt();
            if (art == null) return finaleSet != null && finaleSet.EndDoor != null ? finaleSet.EndDoor.position.x : walker.transform.position.x;
            var b = art.bounds;
            float mid = b.min.x + b.size.x * (122f + 901f) * 0.5f / 1024f;
            return OnPlane(new Vector3(mid, 0.5f, art.transform.position.z), walker.transform.position.z).x;
        }

        // "Escape" on a little plaque on the wall over the door (in the door's depth, so it stays on
        // the door as the camera moves), with an Up key that hops when he's in front of the door.
        void BuildExitSign()
        {
            var art = DoorArt();
            if (art == null || sign != null) return;
            var b = art.bounds;
            float top = b.max.y - b.size.y * (117f / 1536f); // the door drawing's opaque top
            sign = new GameObject("Exit Sign").transform;
            sign.position = new Vector3(b.min.x + b.size.x * 0.5f * (122f + 901f) / 1024f, top + 0.42f, art.transform.position.z - 0.2f);
            var cream = new Color(0.97f, 0.9f, 0.78f);
            var ink = new Color(0.16f, 0.11f, 0.09f);
            InkArt.Add("Plaque", sign, InkArt.Blob(1.75f, 0.58f, cream, 0.05f), Vector3.zero, 40);
            var label = Prims.Label(sign, exitSign, new Vector3(-0.2f, 0.02f, -0.01f), 0.055f, ink);
            label.GetComponent<MeshRenderer>().sortingOrder = 41;
            signKey = new GameObject("Up Key").transform;
            signKey.SetParent(sign, false);
            signKey.localPosition = new Vector3(0.58f, 0f, -0.01f);
            InkArt.Add("Cap", signKey, InkArt.Blob(0.4f, 0.4f, cream, 0.06f), Vector3.zero, 41);
            var arrow = InkArt.Add("Arrow", signKey, InkArt.Arrow(), new Vector3(0f, 0.01f, -0.01f), 42, ink);
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            arrow.transform.localScale = Vector3.one * (0.24f / Mathf.Max(0.01f, arrow.sprite.bounds.size.x));
            sign.localScale = Vector3.zero;
        }

        void UpdateExitSign(bool atDoor)
        {
            if (sign == null) return;
            signShow = Mathf.MoveTowards(signShow, 1f, Time.deltaTime * 3f);
            float pop = signShow < 1f ? 1f + 0.15f * Mathf.Sin(signShow * Mathf.PI) : 1f;
            sign.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, signShow) * pop;
            // The key hops while he's at the door (press it now).
            keyBounce = atDoor ? keyBounce + Time.deltaTime : 0f;
            if (signKey != null)
            {
                float hop = atDoor ? Mathf.Abs(Mathf.Sin(keyBounce * 6f)) * 0.08f : 0f;
                signKey.localPosition = new Vector3(0.58f, hop, -0.01f);
                signKey.localScale = Vector3.one * (atDoor ? 1.15f : 1f);
            }
        }

        // The cage drops from the flies and lands on the floor around the hand; it stays.
        IEnumerator CageOnTheFloor()
        {
            floorCage = new GameObject("Cage (the hand, trapped)").AddComponent<SpriteRenderer>();
            floorCage.sprite = cageAlone;
            floorCage.sortingOrder = 32; // over the hand and its bindings
            float cw = big.bounds.size.x * cageAroundHand;
            float k = cw / (cageAlone.rect.width / cageAlone.pixelsPerUnit);
            // Tall enough for the hand too.
            float natH = cageAlone.rect.height / cageAlone.pixelsPerUnit;
            k = Mathf.Max(k, big.bounds.size.y * 1.05f / (natH * 0.78f));
            floorCage.transform.localScale = Vector3.one * k;
            float h = natH * k;
            float landY = h * 0.5f - 0.02f; // its foot on the stage floor
            float x = grounded.Value.x, z = grounded.Value.z - 0.05f;
            sfx.PlayOneShot(whoosh);
            yield return StringSnip.Animate(0.4f, u =>
                floorCage.transform.position = new Vector3(x, Mathf.Lerp(landY + 9f, landY, u * u), z));
            ScreenShake.Add(0.6f);
            sfx.PlayOneShot(thud);
            edmund.SetFace("Laughing");
            yield return new WaitForSeconds(0.7f);
        }

        // He can walk up to the door, not over the caged hand. Recomputed every frame (the cage stands
        // on the back wall, so it slides a little against him as the camera follows him: parallax).
        // He's held back directly: shrinking the set's bounds would also stop the camera short and
        // cut the cage off the right edge of the screen.
        float walkLimit = float.PositiveInfinity;
        void KeepOffTheCage()
        {
            if (floorCage == null) { walkLimit = float.PositiveInfinity; return; }
            var cb = floorCage.bounds;
            walkLimit = OnPlane(new Vector3(cb.min.x, cb.min.y, cb.center.z), walker.transform.position.z).x - 0.7f;
        }

        void HoldOffTheCage()
        {
            if (float.IsInfinity(walkLimit) || leaving) return;
            var p = walker.transform.position;
            if (p.x > walkLimit) { p.x = walkLimit; walker.transform.position = p; }
        }

        void Update()
        {
            if (Current != State.Done || leaving || floorCage == null) return;
            KeepOffTheCage();
            // Caged, it still twitches now and then.
            if (Random.value < Time.deltaTime * 1.2f) twitch = Random.Range(-0.6f, 0.6f);
            else twitch = Mathf.MoveTowards(twitch, 0f, Time.deltaTime * 2f);

            float doorX = DoorXForHim();
            bool atDoor = walker.inputEnabled && Mathf.Abs(walker.transform.position.x - doorX) < doorRange;
            atDoorShown = atDoor;
            UpdateExitSign(atDoor);

            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && atDoor)
            {
                leaving = true;
                if (sign != null) sign.gameObject.SetActive(false);
                walker.holdAtX = doorX; // in front of the door
                StartCoroutine(CurtainCall());
            }
            upWasDown = up;
        }

        // Free: he turns to the house with a big happy face, snaps a salute, and the curtains
        // swing shut on him (the same velvet that opened the show from the main menu).
        IEnumerator CurtainCall()
        {
            walker.inputEnabled = false;
            walker.holdAtX = walker.transform.position.x;
            if (finaleSet != null) finaleSet.OpenDoor(); // the little door swings open onto light
            yield return new WaitForSeconds(0.4f);
            // To attention, hand to his brow, held until the curtains have met (closing takes 1.6 s).
            edmund.PlayAction("OBEY", 0.6f + saluteHold + 1.6f + 1.2f);
            edmund.SetFace("Happy");                  // (OBEY's own face is a glum one: not tonight)
            sfx.PlayOneShot(snap, 0.4f);              // heel click
            yield return new WaitForSeconds(0.6f + saluteHold); // the hand is up at his brow
            var final = Puppet.Menu.CurtainTransition.Close(curtainLeft, curtainRight, curtainHoldSeconds, menuScene, card: endCard,
                backdrop: creditsBackdrop, credits: credits);
            // After the credits he walks on one last time (his own art, strings cut), stops dead, and turns it on you.
            if (!string.IsNullOrEmpty(endingLine))
            {
                final.edmundArt = edmund.art;
                final.edmundLine = endingLine;
            }
            yield return new WaitForSeconds(0.9f);
            edmund.SetFace("Happy");
        }


        /// <summary>Dev skip: every round answered.</summary>
        public void DevWin()
        {
            if (Current is State.None or State.Won or State.Done) return;
            StopAllCoroutines();
            Current = State.Won; // before stopping the show, so its report is ignored
            enter = 1f;
            if (performance.Playing) performance.DevStop();
            bellows.End();
            bellows.beatsPerStroke = baseStroke;
            if (big == null) { Current = State.Done; Phase2Done?.Invoke(); walker.holdAtX = null; walker.inputEnabled = true; return; }
            while (strings.Count < StringColors.Length) StartCoroutine(TieString(StringColors[strings.Count]));
            if (CageMode) { cageState = cageStates.Length - 1; big.sprite = cageStates[cageState]; }
            StartCoroutine(Won());
        }

        // ---------- the hand ----------

        Vector3 HoverPoint()
        {
            var p = walker.transform.position;
            if (CageMode && trapInside && Current != State.None) return new Vector3(trapX + CageAxisToCentre(), CageCentreY(0f), -0.1f);
            if (CageMode) return new Vector3(p.x + CageAxisToCentre() + cageWaitSide, CageCentreY(cageWaitBottom), -0.1f);
            return new Vector3(p.x + handHover.x, handHover.y, -0.1f);
        }

        // The cage drawing: sprite centre height for a given cage-bottom height, and the axis offset.
        float CageCentreY(float bottom) => bottom + (CageBottomPx - cageStates[0].rect.height * 0.5f) * artScale;
        float CageAxisToCentre() => (cageStates[0].rect.width * 0.5f - CageCentrePx) * artScale;
        float LowestY => CageMode ? CageCentreY(cageTrapBottom) : handLowY;
        /// <summary>The cage right over him (where it slams down).</summary>
        float OverHimX => walker.transform.position.x + CageAxisToCentre();


        void LateUpdate()
        {
            HoldOffTheCage();
            if (big == null) return;
            float dt = Time.deltaTime;
            var hover = HoverPoint();
            float y = hover.y;

            // Answering: it sinks toward him as the bellows strain.
            if (Current == State.Answer && !Trapped) y = Mathf.Lerp(hover.y, LowestY, bellows.Strain);
            // On his strings: his thumb yanks it (bellows shut = up), and it sways on the beat.
            float tied = strings.Count / (float)StringColors.Length;
            if (bellows.Running) y += tied * puppetYank * (bellows.Position - 0.5f) * 2f;
            if (Trapped) y = Mathf.Max(y, hover.y); // his pumping rattles the cage up, never into the floor
            double beat = bellows.clock != null && bellows.clock.IsRunning ? bellows.clock.Beat : Time.time / Spb;
            float sway = Mathf.Sin((float)beat * Mathf.PI) * tied * 12f;

            dip = Mathf.Lerp(dip, 0f, 1f - Mathf.Exp(-5f * dt));
            jab = Mathf.MoveTowards(jab, 0f, dt * 5f);
            var target = new Vector3(hover.x, y + dip - jab * 0.35f + haul, hover.z);
            if (grounded.HasValue)
            {
                target = grounded.Value;
                sway = 0f;
            }
            // The cage swings across from his side as it comes down on him.
            if (CageMode && !trapInside && Current != State.Won && Current != State.Done)
            {
                float drop = Mathf.Max(0.01f, hover.y - LowestY);
                float reach = Mathf.Clamp01(Mathf.Max(Current == State.Answer ? bellows.Strain : 0f, -dip / drop));
                target.x = Mathf.Lerp(hover.x, OverHimX, reach);
            }
            // The hand itself: straining bellows draw it in at him, a lunge swings it right at him.
            if (!CageMode && Current != State.Won && Current != State.Done)
            {
                float drop = Mathf.Max(0.01f, hover.y - LowestY + 0.6f);
                float reach = Mathf.Clamp01(Mathf.Max(Current == State.Answer ? bellows.Strain * 0.6f : 0f, -dip / drop));
                target.x = Mathf.Lerp(hover.x, walker.transform.position.x + handReachX, reach);
            }
            // Entering: falls in from above.
            target.y += (1f - enter) * 9f;
            handPos = Vector3.Lerp(handPos, target, 1f - Mathf.Exp((grounded.HasValue ? -22f : -14f) * dt));
            float tremble = Current == State.Answer ? bellows.Strain * 0.06f : 0f;
            big.transform.position = handPos + new Vector3(Mathf.Sin(Time.time * 47f), Mathf.Sin(Time.time * 39f), 0f) * tremble;
            twitchK = Mathf.MoveTowards(twitchK, twitch, dt * 20f);
            big.transform.rotation = Quaternion.Euler(0f, 0f, sway - jab * 6f + twitchK * 9f);

            // Strings run from the wrist straight up into the dark.
            for (int i = 0; i < strings.Count; i++)
            {
                var top = big.transform.position + new Vector3((i - 1) * 0.35f, 0.6f, 0f);
                strings[i].SetPosition(0, top);
                var end = strings[i].GetPosition(1);
                strings[i].SetPosition(1, new Vector3(top.x, end.y, top.z));
            }
        }

        IEnumerator TieString(Color c)
        {
            var lr = new GameObject("Duel String").AddComponent<LineRenderer>();
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = c;
            lr.startWidth = lr.endWidth = 0.05f;
            lr.positionCount = 2;
            lr.sortingOrder = 29;
            strings.Add(lr);
            var p = big != null ? big.transform.position : HoverPoint();
            lr.SetPosition(0, p + Vector3.up * 14f);
            lr.SetPosition(1, p + Vector3.up * 14f);
            // A loop of it lashed round the hand: bound a little more with every answer.
            if (big != null && !CageMode) Wrap(c, wraps.Count);
            // It drops from the flies onto the wrist.
            yield return StringSnip.Animate(0.35f, u =>
            {
                if (lr == null) return;
                var root = lr.GetPosition(0);
                lr.SetPosition(1, new Vector3(root.x, root.y + 14f * (1f - u * u), root.z));
            });
            if (lr != null) lr.SetPosition(1, lr.GetPosition(0) + Vector3.up * 14f);
        }

        // A loop of string tied round the hand, a bit lower and more tilted each time.
        void Wrap(Color c, int i)
        {
            var w = new GameObject("Binding").AddComponent<LineRenderer>();
            w.transform.SetParent(big.transform, false);
            w.useWorldSpace = false;
            w.loop = true;
            w.material = new Material(Shader.Find("Sprites/Default"));
            w.startColor = w.endColor = c;
            w.sortingOrder = 31;
            // In the hand's local space (its sprite is centred): a flat ellipse across the back of the hand.
            float halfW = big.sprite.bounds.extents.x, halfH = big.sprite.bounds.extents.y;
            float rx = halfW * 0.62f, ry = halfH * 0.07f, cy = halfH * (0.25f - 0.22f * i);
            float tilt = (i - 1) * 9f * Mathf.Deg2Rad;
            const int n = 28;
            w.positionCount = n;
            for (int k = 0; k < n; k++)
            {
                float a = k / (float)n * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * rx, y = Mathf.Sin(a) * ry;
                w.SetPosition(k, new Vector3(x * Mathf.Cos(tilt) - y * Mathf.Sin(tilt), cy + x * Mathf.Sin(tilt) + y * Mathf.Cos(tilt), -0.02f));
            }
            w.widthMultiplier = 0.05f; // (line widths are world units, not scaled with the hand)
            wraps.Add(w);
            ScreenShake.Add(0.15f);
        }

        // ---------- helpers ----------

        static float FitWidth(Sprite sp, float width) =>
            sp == null ? 1f : width / (sp.rect.width / sp.pixelsPerUnit);

        /// <summary>A low, buzzy, slightly detuned note: the hand's voice.</summary>
        AudioClip CallNote(float freq)
        {
            int key = Mathf.RoundToInt(freq * 10f);
            if (callNotes.TryGetValue(key, out var c)) return c;
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * 0.6f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 5f) * Mathf.Min(1f, t * 200f);
                float s = 0f;
                foreach (float d in new[] { 1f, 1.012f })
                {
                    float ph = 2f * Mathf.PI * freq * d * t;
                    s += Mathf.Sin(ph) + 0.6f * Mathf.Sin(2f * ph) + 0.45f * Mathf.Sin(3f * ph) + 0.3f * Mathf.Sin(5f * ph);
                }
                data[i] = env * s * 0.22f;
            }
            c = AudioClip.Create($"Call{freq:0}", n, 1, rate, false);
            c.SetData(data, 0);
            callNotes[key] = c;
            return c;
        }
    }
}

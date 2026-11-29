using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// Busking on the street: walk to the spot, Up to play. The thumb works the bellows (Space,
    /// on the beat), the fingers play the melody (balloon phrases). Each phrase drops coins in the
    /// hat, more for good bellows. Once per day; Esc stops early and keeps what was earned.
    /// </summary>
    public class StreetPerformance : MonoBehaviour
    {
        [Header("Scene refs")]
        public BalloonGame game;
        public StageWalker walker;
        public PuppetRig edmund;
        public StageCamera stageCam;
        public StageDirector director;
        public ApartmentRoutine routine; // shares the keyboard slide + the carried accordion
        public StreetSet street;
        public SpeechBubble bubble;
        public Bellows bellows;
        public RectTransform canvasRoot;

        [Header("Performance")]
        public string line = "Time to play!";
        public float triggerRange = 1.3f;
        [Tooltip("The melody: phrases played one after another while the bellows run.")]
        public List<TaskSpec> phrases = new()
        {
            new TaskSpec { name = "Phrase 1", length = 3, beatsPerBalloon = 3f, waitForRelease = false },
            new TaskSpec { name = "Phrase 2", length = 3, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Phrase 3", length = 4, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Phrase 4", length = 4, cursedIndices = new[] { 2 }, beatsPerBalloon = 2f, waitForRelease = false },
        };
        [Tooltip("Day 2+: a harder melody (more keys, more DON'Ts).")]
        public List<TaskSpec> phrasesDay2 = new()
        {
            new TaskSpec { name = "Phrase 2.1", length = 4, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Phrase 2.2", length = 4, cursedIndices = new[] { 1 }, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Phrase 2.3", length = 4, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Phrase 2.4", length = 4, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 2f, waitForRelease = false },
        };
        [Tooltip("Shown next to the coins once Edmund knows what he's saving for (the contest fee). 0 = none.")]
        [System.NonSerialized] public int coinGoal;
        [Tooltip("Coins per phrase = min + (max - min) x bellows accuracy.")]
        public int coinsMin = 4, coinsMax = 6; // a full show = 16-24 coins: enough for the bronze pair (12) on Day 1
        [Tooltip("Music volume left when the bellows are choked (pinned at an end).")]
        [Range(0f, 1f)] public float chokedGain = 0.08f;

        [Header("Phrase score (coins + contest)")]
        [Tooltip("Share of the phrase score from the bellows; the rest is the melody (fingers).")]
        [Range(0f, 1f)] public float bellowsWeight = 0.6f;
        [Tooltip("Melody value of an on-time grab that wasn't PERFECT.")]
        [Range(0f, 1f)] public float goodGrabValue = 0.6f;
        [Tooltip("Melody score lost per pop (each pop restarts the phrase).")]
        [Range(0f, 1f)] public float popPenalty = 0.25f;

        public bool Playing { get; private set; }
        public bool PlayedToday { get; private set; }
        /// <summary>A normal busking show ended (finished or walked off).</summary>
        public event System.Action ShowEnded;

        int phraseIndex;
        int phraseGrabs, phrasePops;
        float phraseGrabValue;
        List<TaskSpec> active;
        System.Action<float> contestDone;
        float contestSum;
        int contestCount;
        /// <summary>This show is the Day 3 contest: no coins, an applause score instead.</summary>
        public bool ContestMode { get; private set; }
        /// <summary>The finale duel drives this show (no applause meter, no walking off).</summary>
        public bool DuelMode { get; private set; }
        System.Func<int, IEnumerator> beforePhrase;
        System.Action<int, float> afterPhrase;
        /// <summary>Live contest score 0..1: phrase scores (bellows + melody) over the finished phrases + the current one.</summary>
        public float ContestScore => (contestSum + (Playing ? PhraseScore : 0f)) / Mathf.Max(1, contestCount + (Playing ? 1 : 0));
        /// <summary>The fingers this phrase: grab quality (PERFECT = 1), minus pops. 1 before any grab.</summary>
        public float MelodyAccuracy => Mathf.Clamp01((phraseGrabs > 0 ? phraseGrabValue / phraseGrabs : 1f) - popPenalty * phrasePops);
        /// <summary>This phrase so far, bellows + melody, 0..1.</summary>
        public float PhraseScore => Mathf.Lerp(MelodyAccuracy, bellows.PhraseAccuracy, bellowsWeight);
        List<TaskSpec> Today => director != null && director.Day >= 2 ? phrasesDay2 : phrases;
        Coroutine performing;
        Vector3 accordionBase;
        Transform accordionSeen;
        float accordionSqueeze = 1f;
        bool upWasDown, escWasDown, shownByMe, bellowsCouldFail = true;
        HoldMusic music;
        Text coinText;
        RectTransform coinHud;
        float coinBump;
        AudioSource sfx;
        AudioClip clink, applause;

        void Start()
        {
            game.TaskSucceeded += OnPhraseDone;
            game.BalloonGrabbed += OnGrab;
            game.BalloonPopped += OnPop;
            bellows.Burst += OnBellowsBurst;
            if (director != null) director.NewDay += _ => PlayedToday = false;
            Wallet.Reset();
            Wallet.Changed += OnCoins;
            BuildCoinHud();
            sfx = gameObject.AddComponent<AudioSource>();
            clink = ProceduralAudio.Blip(1320f, 0.25f, 0.08f);
            applause = ProceduralAudio.Arpeggio(523f, 0.3f);
            // Music notes and puffs around the accordion while he plays.
            new GameObject("Accordion FX").AddComponent<AccordionFX>().Init(this, bellows, routine, edmund, game);
        }

        void OnDestroy()
        {
            if (game != null)
            {
                game.TaskSucceeded -= OnPhraseDone;
                game.BalloonGrabbed -= OnGrab;
                game.BalloonPopped -= OnPop;
            }
            if (bellows != null) bellows.Burst -= OnBellowsBurst;
            Wallet.Changed -= OnCoins;
        }

        void Update()
        {
            float x = walker.transform.position.x;
            float spot = street.BuskingSpot.position.x;
            bool onStreet = walker.set == street;
            bool here = onStreet && !Playing && !ContestMode && !PlayedToday && walker.inputEnabled && Mathf.Abs(x - spot) < triggerRange;
            if (here) { bubble.Show(edmund.transform, line, upKeyHint: true); shownByMe = true; }
            else if (shownByMe) { bubble.Hide(); shownByMe = false; }

            var kb = Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && here) performing = StartCoroutine(Perform(spot));
            upWasDown = up;

            bool esc = kb != null && kb.escapeKey.isPressed;
            if (esc && !escWasDown && Playing && !DuelMode) Stop(finished: false);
            escWasDown = esc;

            // The bellows can only burst while a phrase is actually being played.
            bellows.strainArmed = Playing && game.InTask && game.CurrentPhase == BalloonGame.Phase.Playing;

            // The music sounds full only while the bellows are right, and only while air moves.
            if (music == null) music = game.GetComponent<HoldMusic>();
            if (music != null)
                music.externalGain = Playing ? Mathf.Lerp(0.3f, 1f, bellows.Accuracy) * Mathf.Lerp(chokedGain, 1f, bellows.Airflow) : 1f;

            // The accordion only comes out of his pack (the top-right icon) while he plays it.
            if (routine != null) routine.accordionOut = Playing;
            // His accordion squeezes with the bellows.
            var acc = routine != null ? routine.HeldAccordion : null;
            if (acc != null)
            {
                var drawn = acc.GetComponent<HeldAccordion>();
                float sx = Playing ? Mathf.Lerp(1.35f, 0.45f, bellows.Position) : 1f; // same range as the gauge
                if (acc != accordionSeen) { accordionSeen = acc; accordionBase = acc.localScale; accordionSqueeze = 1f; }
                accordionSqueeze = Mathf.Lerp(accordionSqueeze, sx, 1f - Mathf.Exp(-12f * Time.deltaTime));
                if (drawn != null) drawn.SetSqueeze(accordionSqueeze); // only the bellows move
                else acc.localScale = new Vector3(accordionBase.x * accordionSqueeze, accordionBase.y, accordionBase.z);
            }

            // Coin counter: bumps when coins land, only shown when there's something to show.
            coinBump = Mathf.MoveTowards(coinBump, 0f, Time.deltaTime * 3f);
            // (Not on the finale stage: no money there, just the fight.)
            coinHud.gameObject.SetActive((Wallet.Coins > 0 || onStreet) && !(walker.set is FinaleSet));
            coinHud.localScale = Vector3.one * (1f + coinBump * 0.25f);
            coinText.text = coinGoal > 0 ? $"{Wallet.Coins}/{coinGoal}" : Wallet.Coins.ToString();
            coinText.color = coinGoal > 0 && Wallet.Coins >= coinGoal ? new Color(1f, 0.82f, 0.35f) : new Color(0.97f, 0.9f, 0.78f);
        }

        IEnumerator Perform(float spot)
        {
            Playing = true;
            bubble.Hide();
            shownByMe = false;
            walker.inputEnabled = false;
            walker.holdAtX = spot;
            stageCam.FrameTask(new Vector3(spot, 0f, 0f));
            if (routine != null) routine.externalTask = true; // keyboard slides up
            game.EnsureMusic();
            bellows.Begin();
            active = ContestMode ? active : Today;
            yield return new WaitForSeconds(stageCam.BlendTime * 0.6f);
            phraseIndex = 0;
            NextPhrase();
        }

        /// <summary>The Day 3 contest: same show (bellows + melody) at the contest spot, scored, no coins.</summary>
        /// <param name="before">Optional: runs before each phrase (e.g. the hand's call in the duel).</param>
        /// <param name="after">Optional: each finished phrase (index, score).</param>
        public void StartContest(float spot, List<TaskSpec> contestPhrases, System.Action<float> done,
            System.Func<int, IEnumerator> before = null, System.Action<int, float> after = null, bool duel = false)
        {
            if (Playing) return;
            ContestMode = true;
            DuelMode = duel;
            // The contest is about playing it through, not surviving it: the bellows can't fail you there.
            bellowsCouldFail = bellows.canFail;
            if (!duel) bellows.canFail = false;
            beforePhrase = before;
            afterPhrase = after;
            active = contestPhrases;
            contestDone = done;
            contestSum = 0f;
            contestCount = 0;
            performing = StartCoroutine(Perform(spot));
        }

        void NextPhrase()
        {
            if (!Playing) return;
            if (phraseIndex >= active.Count) { Stop(finished: true); return; }
            if (beforePhrase != null) performing = StartCoroutine(GatedPhrase(phraseIndex));
            else StartPhrase();
        }

        IEnumerator GatedPhrase(int i)
        {
            yield return beforePhrase(i);
            if (Playing && phraseIndex == i) StartPhrase();
        }

        void StartPhrase()
        {
            bellows.ResetPhrase();
            bellows.Relax();
            phraseGrabs = phrasePops = 0;
            phraseGrabValue = 0f;
            game.RunTask(active[phraseIndex]);
        }

        void OnPhraseDone(TaskSpec t)
        {
            if (!Playing || phraseIndex >= active.Count || t != active[phraseIndex]) return;
            float score = PhraseScore;
            if (ContestMode) { contestSum += score; contestCount++; afterPhrase?.Invoke(phraseIndex, score); }
            else StartCoroutine(DropCoins(Mathf.RoundToInt(Mathf.Lerp(coinsMin, coinsMax, score))));
            phraseIndex++;
            NextPhrase();
        }

        void OnGrab(Balloon b)
        {
            if (!Playing || !game.InTask) return;
            phraseGrabs++;
            phraseGrabValue += b.perfect ? 1f : goodGrabValue;
        }

        // Out of air: the phrase is lost exactly like a popped letter (same letters again after the pause).
        void OnBellowsBurst()
        {
            if (Playing) game.ForceFail("Out of air!");
        }

        void OnPop(Balloon b)
        {
            if (Playing && game.InTask) phrasePops++;
            bellows.Relax(); // a fresh try for the bellows too
        }

        /// <summary>Dev skip: end any show (counts as today's).</summary>
        public void DevStop()
        {
            if (Playing) Stop(finished: false);
            PlayedToday = true;
        }

        void Stop(bool finished)
        {
            if (!Playing) return;
            Playing = false;
            if (performing != null) StopCoroutine(performing); // coins already in the air still land
            performing = null;
            if (!finished) game.CancelTask();
            bellows.End();
            stageCam.EndTask();
            if (routine != null) routine.externalTask = false;
            walker.holdAtX = null;
            walker.inputEnabled = true;
            if (ContestMode)
            {
                bellows.canFail = bellowsCouldFail;
                // The contest reports back (score, or -1 = walked off) and decides what happens.
                ContestMode = false;
                DuelMode = false;
                beforePhrase = null;
                afterPhrase = null;
                var done = contestDone;
                contestDone = null;
                done?.Invoke(finished ? contestSum / Mathf.Max(1, contestCount) : -1f);
                return;
            }
            PlayedToday = true; // one show a day (walking off mid-song counts too)
            ShowEnded?.Invoke();
            if (finished)
            {
                sfx.PlayOneShot(applause);
                edmund.SetFace("Happy");
            }
        }

        // Coins fly up from the crowd and drop into the hat, one by one.
        IEnumerator DropCoins(int n)
        {
            var hat = street.transform.position + new Vector3(-0.6f, 0.08f, -0.4f);
            for (int i = 0; i < n; i++)
            {
                StartCoroutine(Coin(hat + new Vector3(Random.Range(-0.15f, 0.15f), 0f, 0f)));
                yield return new WaitForSeconds(0.12f);
            }
        }

        IEnumerator Coin(Vector3 hat)
        {
            var c = InkArt.Add("Coin", street.transform, InkArt.Blob(0.16f, 0.16f, new Color(1f, 0.8f, 0.3f)), Vector3.zero, 20);
            var start = hat + new Vector3(Random.Range(-2.5f, 2.5f), 2.6f + Random.Range(0f, 0.8f), 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                // A little arc into the hat.
                var p = Vector3.Lerp(start, hat, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.8f;
                c.transform.position = p;
                c.transform.localScale = Vector3.one * (1f - 0.3f * t);
                yield return null;
            }
            Destroy(c.gameObject);
            sfx.pitch = Random.Range(0.95f, 1.1f);
            sfx.PlayOneShot(clink);
            Wallet.Add(1);
        }

        void OnCoins(int total, int change)
        {
            if (coinText != null) coinText.text = total.ToString();
            if (change > 0) coinBump = 1f;
        }

        void BuildCoinHud()
        {
            coinHud = new GameObject("Coins", typeof(RectTransform)).GetComponent<RectTransform>();
            coinHud.SetParent(canvasRoot, false);
            coinHud.anchorMin = coinHud.anchorMax = coinHud.pivot = new Vector2(1f, 1f);
            coinHud.anchoredPosition = new Vector2(-50f, -40f);
            var coin = new GameObject("Coin", typeof(RectTransform)).AddComponent<Image>();
            coin.rectTransform.SetParent(coinHud, false);
            coin.rectTransform.anchorMin = coin.rectTransform.anchorMax = coin.rectTransform.pivot = new Vector2(1f, 1f);
            coin.rectTransform.sizeDelta = new Vector2(56f, 56f);
            coin.sprite = InkArt.Blob(0.56f, 0.56f, new Color(1f, 0.8f, 0.3f));
            coinText = new GameObject("Count", typeof(RectTransform)).AddComponent<Text>();
            coinText.rectTransform.SetParent(coinHud, false);
            coinText.rectTransform.anchorMin = coinText.rectTransform.anchorMax = coinText.rectTransform.pivot = new Vector2(1f, 1f);
            coinText.rectTransform.anchoredPosition = new Vector2(-70f, 4f);
            coinText.rectTransform.sizeDelta = new Vector2(260f, 64f);
            coinText.font = GameFont.Font;
            coinText.fontSize = 56;
            coinText.alignment = TextAnchor.MiddleRight;
            coinText.verticalOverflow = VerticalWrapMode.Overflow; // PirataOne's line height is taller than the box
            coinText.color = new Color(0.97f, 0.9f, 0.78f);
            coinText.text = "0";
            var shadow = coinText.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0.16f, 0.11f, 0.09f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
    }
}

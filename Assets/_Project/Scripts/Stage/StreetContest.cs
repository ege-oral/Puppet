using System.Collections;
using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// The street contest.
    ///  - Day 2: a poster goes up (prize: the gold scissors, entry 25 coins). Walking past it,
    ///    Edmund reads it out; from then on the coin counter shows the goal (12/25).
    ///  - Day 3: the booth is up at the end of the street. Pay the judge, then the big show
    ///    (bellows + melody) while an applause meter fills. Over the line: the judge hands over
    ///    the gold scissors and they snip the head string - every string falls, the bar flies off.
    ///    Under it: "Again!" and the show restarts at once (no second fee).
    /// </summary>
    public class StreetContest : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public StreetSet street;
        public SpeechBubble bubble;
        public StageDirector director;
        public StreetPerformance performance;
        public StreetShop shop;
        public RectTransform canvasRoot;
        [Tooltip("After the gold cut, the hand grabs him into the finale.")]
        public FinaleBoss finale;

        [Header("Poster (Day 2+)")]
        public int posterFromDay = 2;
        public int entryFee = 25;
        [Tooltip("He reads it from this far away (so it stays in view beside him, not behind his strings).")]
        public float readRange = 1.6f;
        public string posterLine = "The GOLD pair! Entry: {0} coins.";

        [Header("Contest (Day 3)")]
        public int contestDay = 3;
        public float boothRange = 1.1f;
        public string feeLine = "Entry: {0} coins.";
        public string readyLine = "Ready when you are.";
        public string againLine = "Again! With feeling!";
        public string winLine = "Splendid! The prize is yours.";
        [Tooltip("Applause needed to win (average phrase score over the show, bellows + melody, 0..1).")]
        [Range(0f, 1f)] public float passScore = 0.6f;
        public List<TaskSpec> contestPhrases = new()
        {
            new TaskSpec { name = "Contest 1", length = 4, cursedIndices = new[] { 2 }, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Contest 2", length = 4, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 2.5f, waitForRelease = false },
            new TaskSpec { name = "Contest 3", length = 4, beatsPerBalloon = 2f, waitForRelease = false },
        };
        public float cutT = 0.6f;

        public bool PosterSeen { get; private set; }
        public bool Paid { get; private set; }
        public bool ContestWon { get; private set; }
        public bool Busy { get; private set; }

        SpriteRenderer glow, boothGlow;
        Transform judge;
        bool shownByMe, upWasDown;
        RectTransform meter, meterFill;
        Image meterFillImg;
        AudioSource sfx;
        AudioClip bell, cheer;

        int Day => director != null ? director.Day : 1;
        bool PosterUp => Day >= posterFromDay;
        bool BoothUp => Day >= contestDay;

        void Start()
        {
            glow = MakeGlow(street.ContestPoster.position + new Vector3(0f, 0f, -0.15f), 3.2f);
            boothGlow = MakeGlow(street.ContestSpot.position + new Vector3(0f, 1.1f, 1.0f), 2.6f);
            judge = street.Judge;
            sfx = gameObject.AddComponent<AudioSource>();
            bell = ProceduralAudio.Blip(1760f, 0.4f, 0.6f);
            cheer = ProceduralAudio.Arpeggio(523f, 0.4f);
            BuildMeter();
        }

        void Update()
        {
            street.ContestPoster.gameObject.SetActive(PosterUp);
            street.ContestBooth.gameObject.SetActive(BoothUp);

            bool onStreet = walker.set == street;
            float x = walker.transform.position.x;
            bool busy = Busy || performance.Playing || (shop != null && shop.Buying);
            bool free = onStreet && !busy && walker.inputEnabled;

            // Day 3 booth: the judge takes the fee, or is ready to start again.
            bool atBooth = free && BoothUp && !ContestWon && Mathf.Abs(x - street.ContestSpot.position.x) < boothRange;
            bool canStart = atBooth && (Paid || Wallet.Coins >= entryFee);
            bool atPoster = free && PosterUp && !atBooth && Mathf.Abs(x - street.ContestPoster.position.x) < readRange;

            if (atBooth) Say(judge, Paid ? readyLine : string.Format(feeLine, entryFee), canStart);
            else if (atPoster)
            {
                Say(edmund.transform, string.Format(posterLine, entryFee), false);
                if (!PosterSeen) { PosterSeen = true; edmund.SetFace("Amazed"); }
            }
            else if (shownByMe && !Busy) { bubble.Hide(); shownByMe = false; }

            var kb = Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && canStart) StartCoroutine(Enter());
            upWasDown = up;

            // Glows: the new poster until read; the booth on Day 3 (the hand's Guide).
            Pulse(glow, onStreet && PosterUp && !PosterSeen && !BoothUp, atPoster);
            Pulse(boothGlow, onStreet && BoothUp && !ContestWon && !busy, atBooth);

            if (performance != null) performance.coinGoal = (PosterSeen || BoothUp) && !Paid ? entryFee : 0;
            UpdateMeter();
        }

        void Say(Transform who, string line, bool up)
        {
            bubble.Show(who, line, upKeyHint: up);
            shownByMe = true;
        }

        /// <summary>Dev skip: the contest is won, every string is cut, the hand comes for him.</summary>
        public void DevWin()
        {
            if (ContestWon) return;
            Paid = true;
            ContestWon = true;
            street.PrizeScissors.gameObject.SetActive(false);
            GameEvents.RaiseStringCut(0);
            GameEvents.RaiseStringCut(1);
            GameEvents.RaiseStringCut(2);
            if (finale != null) finale.Begin();
        }

        IEnumerator Enter()
        {
            Busy = true;
            bubble.Hide();
            shownByMe = false;
            if (!Paid)
            {
                // The fee hops to the judge.
                walker.inputEnabled = false;
                Wallet.Spend(entryFee);
                Paid = true;
                for (int i = 0; i < entryFee; i += 3)
                {
                    StartCoroutine(Coin(edmund.transform.position + Vector3.up * 0.8f, judge.position + Vector3.up * 1.0f));
                    yield return new WaitForSeconds(0.04f);
                }
                yield return new WaitForSeconds(0.45f);
                sfx.PlayOneShot(bell);
                walker.inputEnabled = true;
            }
            Busy = false;
            performance.StartContest(street.ContestSpot.position.x, contestPhrases, OnShowDone);
        }

        void OnShowDone(float score)
        {
            if (score < 0f) return; // walked off (Esc): already paid, "Ready when you are."
            if (score >= passScore) StartCoroutine(Win());
            else StartCoroutine(Again());
        }

        IEnumerator Again()
        {
            Busy = true;
            walker.inputEnabled = false;
            Say(judge, againLine, false);
            edmund.SetFace("Sad");
            yield return new WaitForSeconds(1.4f);
            bubble.Hide();
            shownByMe = false;
            walker.inputEnabled = true;
            Busy = false;
            performance.StartContest(street.ContestSpot.position.x, contestPhrases, OnShowDone); // instant retry
        }

        IEnumerator Win()
        {
            Busy = true;
            walker.inputEnabled = false;
            walker.holdAtX = street.ContestSpot.position.x;
            sfx.PlayOneShot(bell);
            sfx.PlayOneShot(cheer);
            Say(judge, winLine, false);
            edmund.SetFace("Happy");
            yield return new WaitForSeconds(1.2f);
            bubble.Hide();
            shownByMe = false;

            // The prize rises off the cushion, then the gold scissors cut the head string: free.
            var s = street.PrizeScissors;
            Vector3 p0 = s.position;
            yield return StringSnip.Animate(0.5f, t => s.position = p0 + Vector3.up * (StringSnip.Ease(t) * 0.6f));
            yield return StringSnip.Run(this, s, edmund, 2, cutT, sfx, new Color(1f, 0.8f, 0.3f));
            ContestWon = true;
            edmund.SetFace("Laughing");
            yield return new WaitForSeconds(0.6f);
            walker.holdAtX = null;
            walker.inputEnabled = true;
            Busy = false;
            // Free... for a moment. Then the hand comes back for him.
            if (finale != null)
            {
                yield return new WaitForSeconds(1.2f);
                finale.Begin();
            }
        }

        IEnumerator Coin(Vector3 from, Vector3 to)
        {
            var c = InkArt.Add("Coin", null, InkArt.Blob(0.16f, 0.16f, new Color(1f, 0.8f, 0.3f)), from, 20);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                var p = Vector3.Lerp(from, to, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.7f;
                c.transform.position = p;
                yield return null;
            }
            Destroy(c.gameObject);
        }

        // ---------- applause meter (no words: a bar, a gold mark where it's good enough) ----------

        void UpdateMeter()
        {
            bool on = performance.ContestMode && performance.Playing && !performance.DuelMode;
            meter.gameObject.SetActive(on);
            if (!on) return;
            float score = Mathf.Clamp01(performance.ContestScore);
            meterFill.sizeDelta = new Vector2(600f * score, 28f);
            meterFillImg.color = score >= passScore ? new Color(0.98f, 0.82f, 0.35f) : Color.Lerp(new Color(0.86f, 0.24f, 0.2f), new Color(0.95f, 0.6f, 0.3f), score / passScore);
        }

        void BuildMeter()
        {
            meter = Img("Applause", canvasRoot, new Color(0.16f, 0.11f, 0.09f), new Vector2(616f, 44f)).rectTransform;
            meter.anchorMin = meter.anchorMax = new Vector2(0.5f, 1f);
            meter.anchoredPosition = new Vector2(0f, -70f);
            Img("Back", meter, new Color(0.97f, 0.9f, 0.78f), new Vector2(600f, 28f));
            meterFillImg = Img("Fill", meter, Color.white, new Vector2(0f, 28f));
            meterFill = meterFillImg.rectTransform;
            meterFill.pivot = new Vector2(0f, 0.5f);
            meterFill.anchoredPosition = new Vector2(-300f, 0f);
            var line = Img("PassLine", meter, new Color(0.16f, 0.11f, 0.09f), new Vector2(4f, 40f)).rectTransform;
            line.anchoredPosition = new Vector2(-300f + 600f * passScore, 0f);
            var mark = Img("PassMark", meter, new Color(0.98f, 0.82f, 0.35f), new Vector2(22f, 22f)).rectTransform;
            mark.anchoredPosition = new Vector2(-300f + 600f * passScore, 30f);
            mark.localRotation = Quaternion.Euler(0f, 0f, 45f);
            meter.gameObject.SetActive(false);
        }

        static Image Img(string name, Transform parent, Color c, Vector2 size)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = size;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        SpriteRenderer MakeGlow(Vector3 pos, float size)
        {
            var g = InkArt.Add("Contest Glow", street.transform, InkArt.Glow(), Vector3.zero, 0, new Color(1f, 0.85f, 0.5f, 0f));
            g.transform.position = pos;
            g.transform.localScale = Vector3.one * size;
            return g;
        }

        static void Pulse(SpriteRenderer g, bool guide, bool here)
        {
            var c = g.color;
            float target = here ? 0.5f : guide ? 0.25f + 0.12f * Mathf.Sin(Time.time * 4f) : 0f;
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 2f);
            g.color = c;
        }
    }
}

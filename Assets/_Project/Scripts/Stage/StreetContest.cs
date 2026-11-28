using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The street contest, Day 2 side: a poster goes up (prize: the gold scissors, entry 25 coins).
    /// Walking past it, Edmund reads it out; from then on the coin counter shows the goal (12/25).
    /// The contest itself (Day 3) comes later.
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

        [Header("Contest")]
        public int posterFromDay = 2;
        public int entryFee = 25;
        [Tooltip("He reads it from this far away (so it stays in view beside him, not behind his strings).")]
        public float readRange = 1.6f;
        public string posterLine = "The GOLD pair! Entry: {0} coins.";

        public bool PosterSeen { get; private set; }

        SpriteRenderer glow;
        bool shownByMe;

        int Day => director != null ? director.Day : 1;
        bool PosterUp => Day >= posterFromDay;

        void Start()
        {
            glow = InkArt.Add("Poster Glow", street.transform, InkArt.Glow(), Vector3.zero, 0, new Color(1f, 0.85f, 0.5f, 0f));
            glow.transform.position = street.ContestPoster.position + new Vector3(0f, 0f, -0.15f);
            glow.transform.localScale = Vector3.one * 3.2f;
        }

        void Update()
        {
            street.ContestPoster.gameObject.SetActive(PosterUp);
            bool onStreet = walker.set == street;
            float x = walker.transform.position.x;
            bool busy = (performance != null && performance.Playing) || (shop != null && shop.Buying);
            bool here = onStreet && PosterUp && !busy && walker.inputEnabled && Mathf.Abs(x - street.ContestPoster.position.x) < readRange;

            if (here)
            {
                bubble.Show(edmund.transform, string.Format(posterLine, entryFee), upKeyHint: false);
                shownByMe = true;
                if (!PosterSeen) { PosterSeen = true; edmund.SetFace("Amazed"); }
            }
            else if (shownByMe) { bubble.Hide(); shownByMe = false; }

            // Until he's read it, the new poster pulses softly (the hand's Guide points at it).
            var c = glow.color;
            float target = onStreet && PosterUp && !PosterSeen ? 0.25f + 0.12f * Mathf.Sin(Time.time * 4f) : 0f;
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 2f);
            glow.color = c;

            if (performance != null) performance.coinGoal = PosterSeen ? entryFee : 0;
        }
    }
}

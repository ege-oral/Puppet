using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// The title card at the start of each day (Deniz's hanging signs: "1.GÜN PAZARTESİ"...).
    /// Full screen, on black: the game opens on Day 1's card; after he falls asleep the next
    /// day's card comes up in the dark and fades away onto the morning.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class DayCard : MonoBehaviour
    {
        public StageDirector director;
        [Tooltip("Card per day: element 0 = Day 1.")]
        public List<Sprite> cards = new();
        public float fadeIn = 0.35f, hold = 1.6f, fadeOut = 0.7f;

        Image image;
        Coroutine running;

        /// <summary>Extra seconds the opening card holds (set by the main menu's curtain opening,
        /// so Day 1's card gets its full time once the curtains are open). Used once.</summary>
        public static float OpeningHold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => OpeningHold = 0f;

        void Awake()
        {
            image = GetComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
        }

        void Start()
        {
            if (director == null) return;
            director.NewDay += Show;
            Play(director.Day, instant: true);
        }

        void OnDestroy()
        {
            if (director != null) director.NewDay -= Show;
        }

        public void Show(int day) => Play(day, instant: false);

        void Play(int day, bool instant)
        {
            int i = day - 1;
            if (i < 0 || i >= cards.Count || cards[i] == null) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(cards[i], instant));
        }

        IEnumerator Run(Sprite card, bool instant)
        {
            transform.SetAsLastSibling(); // above the sleep fade and the HUD
            image.sprite = card;
            image.enabled = true;
            if (!instant)
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / fadeIn) { SetAlpha(t); yield return null; }
            SetAlpha(1f);
            float extra = instant ? OpeningHold : 0f;
            if (instant) OpeningHold = 0f;
            yield return new WaitForSecondsRealtime(hold + extra);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / fadeOut) { SetAlpha(1f - t); yield return null; }
            SetAlpha(0f);
            image.enabled = false;
            running = null;
        }

        void SetAlpha(float a) => image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
    }
}

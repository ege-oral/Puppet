using System.Collections;
using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// Old Mortimer's pawnshop door. With enough busking coins, Up buys the bronze scissors:
    /// Mortimer leans out, the coins fly to him, the scissors leave the window and snip Edmund's
    /// bronze string (left arm). Silver and gold stay in the window (absurd prices, a misdirection).
    /// </summary>
    public class StreetShop : MonoBehaviour
    {
        [Header("Scene refs")]
        public StageWalker walker;
        public PuppetRig edmund;
        public StreetSet street;
        public SpeechBubble bubble;
        public StageCamera stageCam;
        public StreetPerformance performance;

        [Header("Shop")]
        public int bronzePrice = 12;
        public float triggerRange = 1.1f;
        [Tooltip("The warm glow in the shop doorway (behind Mortimer) when there's something to buy.")]
        public bool glowDoor = false;
        public string buyLine = "Bronze scissors, please.";
        public string poorLine = "Bronze scissors: {0} coins. I have {1}.";
        [Tooltip("After the busking show, while the bronze pair is still in the window: a nudge toward the shop.")]
        public string afterShowLine = "Those scissors sure looked shiny...";
        public float afterShowSeconds = 3f;
        float remarkUntil = -1f;
        public string mortimerLine = "A fine pair. Mind your strings.";

        [Tooltip("Where along the string the snip happens: 0 at Edmund's hand, 1 at the bar.")]
        public float CutT = 0.6f;

        public bool BronzeBought { get; private set; }
        public bool Buying { get; private set; }

        Transform mortimer;
        SpriteRenderer doorGlow;
        bool upWasDown, shownByMe;
        AudioSource sfx;
        AudioClip clink;

        void Start()
        {
            if (performance != null) performance.ShowEnded += () =>
            {
                if (!BronzeBought && Wallet.Coins >= bronzePrice) remarkUntil = Time.time + afterShowSeconds;
            };
            sfx = gameObject.AddComponent<AudioSource>();
            clink = ProceduralAudio.Blip(1320f, 0.25f, 0.08f);
            doorGlow = street.ShopDoor.Find("Glow")?.GetComponent<SpriteRenderer>();
            mortimer = street.Mortimer;
            mortimer.localScale = new Vector3(1f, 0f, 1f); // inside his shop until you buy
        }

        void Update()
        {
            float x = walker.transform.position.x;
            float door = street.ShopDoor.position.x;
            bool onStreet = walker.set == street;
            bool busy = Buying || (performance != null && performance.Playing);
            bool here = onStreet && !busy && !BronzeBought && walker.inputEnabled && Mathf.Abs(x - door) < triggerRange;
            bool canBuy = Wallet.Coins >= bronzePrice;

            bool remark = !here && !busy && !BronzeBought && onStreet && walker.inputEnabled && Time.time < remarkUntil;
            if (remark)
            {
                bubble.Show(edmund.transform, afterShowLine, upKeyHint: false);
                shownByMe = true;
            }
            else if (here)
            {
                bubble.Show(edmund.transform, canBuy ? buyLine : string.Format(poorLine, bronzePrice, Wallet.Coins), upKeyHint: canBuy);
                shownByMe = true;
            }
            else if (shownByMe && !Buying)
            {
                bubble.Hide();
                shownByMe = false;
            }

            // The door glows when there's something to buy (off by default: it lit up behind Mortimer).
            if (doorGlow != null)
            {
                float a = !glowDoor ? 0f : Buying ? 0.9f : (here || remark) && canBuy ? 0.55f : 0f; // the remark points at the shop too
                var c = doorGlow.color;
                c.a = glowDoor ? Mathf.MoveTowards(c.a, a, Time.deltaTime * 2f) : 0f;
                doorGlow.color = c;
                doorGlow.enabled = glowDoor;
            }

            var kb = Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && here && canBuy) StartCoroutine(Buy());
            upWasDown = up;
        }

        /// <summary>Dev skip: the bronze scissors are bought (free) and the bronze string is cut.</summary>
        public void DevBuy()
        {
            if (BronzeBought || Buying) return;
            BronzeBought = true;
            street.WindowScissors[0].gameObject.SetActive(false);
            GameEvents.RaiseStringCut(0);
        }

        IEnumerator Buy()
        {
            Buying = true;
            bubble.Hide();
            float door = street.ShopDoor.position.x;
            walker.inputEnabled = false;
            walker.holdAtX = door + 1.5f; // room for Mortimer in his doorway

            // Mortimer leans out of his door.
            yield return Animate(0.35f, t => mortimer.localScale = new Vector3(1f, Ease(t), 1f));
            bubble.Show(mortimer, mortimerLine, upKeyHint: false);

            // Twelve coins hop from Edmund to Mortimer.
            Wallet.Spend(bronzePrice);
            for (int i = 0; i < bronzePrice; i++)
            {
                StartCoroutine(Coin(edmund.transform.position + Vector3.up * 0.8f, mortimer.position + Vector3.up * 0.9f));
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(0.4f);
            bubble.Hide();

            // Mortimer fetches the bronze scissors from his window...
            var s = street.WindowScissors[0];
            s.SetParent(null, true);
            Vector3 win = s.position;
            Vector3 hands = mortimer.position + new Vector3(0.35f, 1.0f, -0.3f);
            yield return Animate(0.45f, t =>
            {
                var p = Vector3.Lerp(win, hands, Ease(t));
                p.y += Mathf.Sin(t * Mathf.PI) * 0.5f;
                s.position = p;
            });
            yield return new WaitForSeconds(0.2f);

            // ...and they fly up to the bronze string: snip.
            yield return StringSnip.Run(this, s, edmund, 0, CutT, sfx, new Color(0.8f, 0.5f, 0.25f));
            BronzeBought = true;
            StartCoroutine(Animate(0.3f, t => mortimer.localScale = new Vector3(1f, 1f - Ease(t), 1f)));

            walker.holdAtX = null;
            walker.inputEnabled = true;
            Buying = false;
        }

        IEnumerator Coin(Vector3 from, Vector3 to)
        {
            var c = InkArt.Add("Coin", null, InkArt.Blob(0.14f, 0.14f, new Color(1f, 0.8f, 0.3f)), from, 20);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                var p = Vector3.Lerp(from, to, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.7f;
                c.transform.position = p;
                yield return null;
            }
            Destroy(c.gameObject);
            sfx.pitch = Random.Range(0.95f, 1.1f);
            sfx.PlayOneShot(clink);
        }

        static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        static IEnumerator Animate(float seconds, System.Action<float> step)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                step(t);
                yield return null;
            }
            step(1f);
        }
    }
}

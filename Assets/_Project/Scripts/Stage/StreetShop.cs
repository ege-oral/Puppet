using System.Collections;
using Kukla;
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
        public string buyLine = "Bronze scissors, please.";
        public string poorLine = "Bronze scissors: {0} coins. I have {1}.";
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
            sfx = gameObject.AddComponent<AudioSource>();
            clink = ProceduralAudio.Blip(1320f, 0.25f, 0.08f);
            doorGlow = street.ShopDoor.Find("Glow")?.GetComponent<SpriteRenderer>();
            mortimer = BuildMortimer();
        }

        void Update()
        {
            float x = walker.transform.position.x;
            float door = street.ShopDoor.position.x;
            bool onStreet = walker.set == street;
            bool busy = Buying || (performance != null && performance.Playing);
            bool here = onStreet && !busy && !BronzeBought && walker.inputEnabled && Mathf.Abs(x - door) < triggerRange;
            bool canBuy = Wallet.Coins >= bronzePrice;

            if (here)
            {
                bubble.Show(edmund.transform, canBuy ? buyLine : string.Format(poorLine, bronzePrice, Wallet.Coins), upKeyHint: canBuy);
                shownByMe = true;
            }
            else if (shownByMe && !Buying)
            {
                bubble.Hide();
                shownByMe = false;
            }

            // The door glows when there's something to buy.
            if (doorGlow != null)
            {
                float a = Buying ? 0.9f : here && canBuy ? 0.55f : 0f;
                var c = doorGlow.color;
                c.a = Mathf.MoveTowards(c.a, a, Time.deltaTime * 2f);
                doorGlow.color = c;
            }

            var kb = Keyboard.current;
            bool up = kb != null && kb.upArrowKey.isPressed;
            if (up && !upWasDown && here && canBuy) StartCoroutine(Buy());
            upWasDown = up;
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

        // Placeholder Mortimer: a stooped grey box puppet in his doorway, strings going up out of frame.
        Transform BuildMortimer()
        {
            var root = new GameObject("Old Mortimer").transform;
            root.SetParent(street.ShopDoor, false);
            root.localPosition = new Vector3(0f, 0f, 1.9f);
            var coat = new Color(0.32f, 0.3f, 0.3f);
            Prims.Box(root, "Legs", new Vector3(0f, 0.35f, 0f), new Vector3(0.35f, 0.7f, 0.25f), new Color(0.2f, 0.19f, 0.2f));
            Prims.Box(root, "Coat", new Vector3(0f, 1.0f, 0f), new Vector3(0.6f, 0.8f, 0.35f), coat);
            var head = Prims.Box(root, "Head", new Vector3(0.08f, 1.6f, 0f), new Vector3(0.36f, 0.4f, 0.32f), new Color(0.78f, 0.7f, 0.62f));
            head.localRotation = Quaternion.Euler(0f, 0f, -12f); // stooped
            Prims.Box(root, "Beard", new Vector3(0.12f, 1.42f, -0.12f), new Vector3(0.3f, 0.22f, 0.1f), new Color(0.85f, 0.85f, 0.82f));
            Prims.Box(root, "Spectacles", new Vector3(0.1f, 1.65f, -0.17f), new Vector3(0.28f, 0.06f, 0.02f), new Color(0.85f, 0.75f, 0.3f));
            // His own strings (no shadow, desaturated): up and out of frame.
            foreach (float sx in new[] { -0.2f, 0.25f })
                Prims.Box(root, "String", new Vector3(sx, 4.5f, 0f), new Vector3(0.015f, 5.6f, 0.015f), new Color(0.75f, 0.75f, 0.72f));
            root.localScale = new Vector3(1f, 0f, 1f);
            return root;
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

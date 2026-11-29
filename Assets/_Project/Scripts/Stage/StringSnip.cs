using System.Collections;
using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The shared "cut a story string" moment: scissors fly up to the string above Edmund,
    /// snip, snip... SNAP (the string falls away), then they tuck into his pocket.
    /// Scissors are any transform whose blade children are named "Blade".
    /// </summary>
    public static class StringSnip
    {
        static AudioClip snip, snap;

        /// <param name="index">0 bronze (left arm), 1 silver (right arm), 2 gold (head).</param>
        /// <param name="cutT">Where along the string: 0 at the puppet, 1 at the bar.</param>
        public static IEnumerator Run(MonoBehaviour host, Transform s, PuppetRig edmund, int index, float cutT, AudioSource sfx, Color stringColor)
        {
            if (snip == null) snip = ProceduralAudio.Blip(2600f, 0.35f, 0.04f);
            if (snap == null) snap = ProceduralAudio.Pop(1f);

            s.SetParent(null, true);
            Vector3 from = s.position, scale0 = s.localScale;
            Quaternion rot0 = s.rotation;
            yield return Animate(0.6f, t =>
            {
                var to = edmund.StoryStringPoint(index, cutT) + new Vector3(0f, 0f, -0.3f);
                var p = Vector3.Lerp(from, to, Ease(t));
                p.y += Mathf.Sin(t * Mathf.PI) * 0.8f;
                s.position = p;
                s.localScale = Vector3.Lerp(scale0, scale0 * 1.6f, t);
                s.rotation = Quaternion.Slerp(rot0, Quaternion.Euler(0f, 0f, 90f), Ease(t)); // blades across the string
            });
            edmund.SetFace("Surprised");

            for (int i = 0; i < 2; i++)
            {
                yield return Animate(0.12f, t => Blades(s, Mathf.Lerp(14f, 32f, t)));
                yield return Animate(0.08f, t => Blades(s, Mathf.Lerp(32f, 4f, t)));
                sfx.pitch = 1f;
                sfx.PlayOneShot(snip);
            }
            Vector3 cut = edmund.StoryStringPoint(index, cutT);
            GameEvents.RaiseStringCut(index);
            sfx.PlayOneShot(snap);
            ScreenShake.Add(0.6f);
            host.StartCoroutine(FallingString(cut, stringColor));
            yield return new WaitForSeconds(0.5f);
            edmund.SetFace("Amazed");

            Vector3 s0 = s.position, sc = s.localScale;
            yield return Animate(0.4f, t =>
            {
                s.position = Vector3.Lerp(s0, edmund.transform.position + Vector3.up * 0.7f, Ease(t));
                s.localScale = Vector3.Lerp(sc, Vector3.zero, Ease(t));
            });
            s.gameObject.SetActive(false);
        }

        public static void Blades(Transform s, float angle)
        {
            int i = 0;
            foreach (Transform c in s)
                if (c.name == "Blade") c.localRotation = Quaternion.Euler(0f, 0f, i++ == 0 ? angle : -angle);
                else if (c.name == "Art") // a drawn pair (one sprite): it snaps with the blades instead
                    c.localRotation = Quaternion.Euler(0f, 0f, StreetSet.ScissorsArtAngle + (angle - 14f) * 0.6f);
        }

        // The cut end of the string drops away and fades.
        static IEnumerator FallingString(Vector3 at, Color c)
        {
            var bit = Prims.Box(null, "CutString", at, new Vector3(0.03f, 0.9f, 0.03f), c);
            float spin = Random.Range(-200f, 200f);
            Vector3 v = new(Random.Range(-0.5f, 0.5f), 0.6f, 0f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                v.y -= 6f * Time.deltaTime;
                bit.position += v * Time.deltaTime;
                bit.Rotate(0f, 0f, spin * Time.deltaTime);
                bit.localScale = new Vector3(0.03f, 0.9f, 0.03f) * (1f - t / 1.2f);
                yield return null;
            }
            Object.Destroy(bit.gameObject);
        }

        public static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        public static IEnumerator Animate(float seconds, System.Action<float> step)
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

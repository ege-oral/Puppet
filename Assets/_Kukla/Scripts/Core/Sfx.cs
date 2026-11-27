using System.Collections.Generic;
using UnityEngine;

namespace Kukla
{
    /// <summary>Koddan üretilen placeholder sesler. Asset gerektirmez.</summary>
    public static class Sfx
    {
        const int SR = 44100;
        static AudioSource src;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly float[] NoteFreq = { 261.6f, 329.6f, 392.0f, 523.3f };

        public static void Init(GameObject host)
        {
            src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;

            clips.Clear();
            clips["blip"] = Make("blip", 0.05f, t => Mathf.Sin(t * 1200f * 6.283f) * 0.12f * Env(t, 0.05f));
            clips["key"] = Make("key", 0.035f, t => Sq(1500f, t) * 0.06f * Env(t, 0.035f));
            clips["deny"] = Make("deny", 0.28f, t => Saw(Mathf.Lerp(120f, 80f, t / 0.28f), t) * 0.25f * Env(t, 0.28f));
            clips["error"] = Make("error", 0.22f, t => Sq(t < 0.1f ? 220f : 150f, t) * 0.14f * Env(t, 0.22f));
            clips["pop"] = Make("pop", 0.09f, t => Mathf.Sin(t * Mathf.Lerp(500f, 1300f, t / 0.09f) * 6.283f) * 0.25f * Env(t, 0.09f));
            clips["tick"] = Make("tick", 0.025f, t => (Random.value * 2f - 1f) * 0.08f * Env(t, 0.025f));
            clips["thud"] = Make("thud", 0.3f, t => Mathf.Sin(t * Mathf.Lerp(90f, 40f, t / 0.3f) * 6.283f) * 0.5f * Env(t, 0.3f));
            clips["crunch"] = Make("crunch", 0.16f, t => (Random.value * 2f - 1f) * 0.2f * Env(t, 0.16f) * (Mathf.Sin(t * 90f) > 0 ? 1f : 0.3f));
            clips["snip"] = Make("snip", 0.2f, t =>
            {
                float a = t < 0.045f ? Env(t, 0.045f) : (t > 0.1f && t < 0.145f ? Env(t - 0.1f, 0.045f) : 0f);
                return (Random.value * 2f - 1f) * 0.35f * a;
            });
            clips["alarm"] = Make("alarm", 0.96f, t => Sq(((int)(t / 0.12f)) % 2 == 0 ? 880f : 660f, t) * 0.12f);
            clips["win"] = Make("win", 0.5f, t =>
            {
                float f = t < 0.12f ? 523f : t < 0.24f ? 659f : t < 0.36f ? 784f : 1046f;
                return Mathf.Sin(t * f * 6.283f) * 0.18f * Env(t % 0.12f, 0.2f);
            });
            clips["twang"] = Pluck("twang", 98f, 1.4f, 0.998f, 0.6f);
            for (int i = 0; i < 4; i++) clips["note" + i] = Pluck("note" + i, NoteFreq[i], 0.7f, 0.994f, 0.45f);
        }

        public static void Play(string name, float volume = 1f)
        {
            if (src == null) return;
            if (clips.TryGetValue(name, out var c)) src.PlayOneShot(c, volume);
        }

        public static void Note(int lane) => Play("note" + Mathf.Clamp(lane, 0, 3));

        static float Env(float t, float dur) => Mathf.Clamp01(1f - t / dur) * Mathf.Clamp01(t * 400f);
        static float Sq(float f, float t) => Mathf.Sin(t * f * 6.283f) > 0 ? 1f : -1f;
        static float Saw(float f, float t) => 2f * (t * f - Mathf.Floor(t * f + 0.5f));

        static AudioClip Make(string name, float dur, System.Func<float, float> f)
        {
            int n = Mathf.Max(1, (int)(dur * SR));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)SR);
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Karplus-Strong tel sesi: ip, gitar.</summary>
        static AudioClip Pluck(string name, float freq, float dur, float decay, float vol)
        {
            int n = (int)(dur * SR);
            int period = Mathf.Max(2, (int)(SR / freq));
            var data = new float[n];
            var buf = new float[period];
            for (int i = 0; i < period; i++) buf[i] = Random.value * 2f - 1f;
            for (int i = 0; i < n; i++)
            {
                int j = i % period;
                int k = (i + 1) % period;
                float v = buf[j];
                buf[j] = (buf[j] + buf[k]) * 0.5f * decay;
                data[i] = v * vol * Mathf.Clamp01(i / 40f);
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

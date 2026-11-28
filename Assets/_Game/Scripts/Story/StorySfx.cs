using System.Collections.Generic;
using Puppet.Prototype;
using UnityEngine;

namespace PuppetGame.Story
{
    /// <summary>Koddan üretilen sesler. Efe'nin ProceduralAudio'sunu kullanır, ip/gitar için tel sesi ekler.</summary>
    public static class StorySfx
    {
        const int SR = 44100;
        static AudioSource src;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly float[] NoteFreq = { 261.6f, 329.6f, 392.0f, 523.3f };

        public static void Init(AudioSource source)
        {
            src = source;
            clips.Clear();
            clips["blip"] = ProceduralAudio.Blip(1100f, 0.08f, 0.04f);
            clips["key"] = ProceduralAudio.Blip(1500f, 0.05f, 0.03f);
            clips["deny"] = ProceduralAudio.Blip(110f, 0.35f, 0.25f);
            clips["error"] = ProceduralAudio.Blip(180f, 0.3f, 0.18f);
            clips["pop"] = ProceduralAudio.Pop(0.5f);
            clips["tick"] = ProceduralAudio.Blip(900f, 0.05f, 0.02f);
            clips["thud"] = ProceduralAudio.Blip(70f, 0.5f, 0.25f);
            clips["win"] = ProceduralAudio.Arpeggio(523f, 0.25f);
            clips["alarm"] = Make("alarm", 0.96f, t => Sq(((int)(t / 0.12f)) % 2 == 0 ? 880f : 660f, t) * 0.12f);
            clips["snip"] = Make("snip", 0.2f, t =>
            {
                float a = t < 0.045f ? Env(t, 0.045f) : (t > 0.1f && t < 0.145f ? Env(t - 0.1f, 0.045f) : 0f);
                return (Random.value * 2f - 1f) * 0.35f * a;
            });
            clips["twang"] = Pluck("twang", 98f, 1.4f, 0.998f, 0.6f);
            for (int i = 0; i < 4; i++) clips["note" + i] = Pluck("note" + i, NoteFreq[i], 0.7f, 0.994f, 0.45f);
        }

        public static void Play(string name, float volume = 1f)
        {
            if (src != null && clips.TryGetValue(name, out var c)) src.PlayOneShot(c, volume);
        }

        public static void Note(int lane) => Play("note" + Mathf.Clamp(lane, 0, 3));

        static float Env(float t, float dur) => Mathf.Clamp01(1f - t / dur) * Mathf.Clamp01(t * 400f);
        static float Sq(float f, float t) => Mathf.Sin(t * f * 6.283f) > 0 ? 1f : -1f;

        static AudioClip Make(string name, float dur, System.Func<float, float> f)
        {
            int n = Mathf.Max(1, (int)(dur * SR));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)SR);
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Karplus-Strong tel sesi: ip kopması, gitar.</summary>
        static AudioClip Pluck(string name, float freq, float dur, float decay, float vol)
        {
            int n = (int)(dur * SR);
            int period = Mathf.Max(2, (int)(SR / freq));
            var data = new float[n];
            var buf = new float[period];
            for (int i = 0; i < period; i++) buf[i] = Random.value * 2f - 1f;
            for (int i = 0; i < n; i++)
            {
                int j = i % period, k = (i + 1) % period;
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

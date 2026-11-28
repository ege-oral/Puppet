using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>Generated placeholder audio so the prototype runs without any music assets.</summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;

        /// <summary>Metronome: accented click on beat 1 of every 4/4 bar.</summary>
        public static AudioClip Metronome(float bpm, float beats)
        {
            int samplesPerBeat = Mathf.RoundToInt(Rate * 60f / bpm);
            int total = Mathf.CeilToInt(beats + 2) * samplesPerBeat;
            var data = new float[total];

            for (int b = 0; b * samplesPerBeat < total; b++)
            {
                bool accent = b % 4 == 0;
                WriteBlip(data, b * samplesPerBeat, accent ? 1600f : 1000f, accent ? 0.5f : 0.3f, 0.035f);
            }

            var clip = AudioClip.Create("Metronome", total, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Exactly one bar (4 beats) of metronome, for seamless looping.</summary>
        public static AudioClip MetronomeBar(float bpm)
        {
            int samplesPerBeat = Mathf.RoundToInt(Rate * 60f / bpm);
            var data = new float[samplesPerBeat * 4];
            for (int b = 0; b < 4; b++)
                WriteBlip(data, b * samplesPerBeat, b == 0 ? 1600f : 1000f, b == 0 ? 0.45f : 0.25f, 0.035f);
            var clip = AudioClip.Create("MetronomeBar", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Short filtered noise burst: a balloon pop.</summary>
        public static AudioClip Pop(float volume = 0.6f)
        {
            int n = Mathf.CeilToInt(Rate * 0.12f);
            var data = new float[n];
            var rng = new System.Random(7);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Exp(-i / (float)Rate * 45f);
                float white = (float)(rng.NextDouble() * 2 - 1);
                prev = Mathf.Lerp(prev, white, 0.5f);
                data[i] = prev * env * volume;
            }
            var clip = AudioClip.Create("Pop", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Rising three-note arpeggio for a completed sequence.</summary>
        public static AudioClip Arpeggio(float baseFreq, float volume = 0.3f)
        {
            float step = 0.08f;
            int n = Mathf.CeilToInt(Rate * (step * 3 + 0.2f));
            var data = new float[n];
            float[] ratios = { 1f, 1.25f, 1.5f };
            for (int i = 0; i < 3; i++)
                WriteBlip(data, Mathf.RoundToInt(Rate * step * i), baseFreq * ratios[i], volume, 0.2f);
            var clip = AudioClip.Create("Arp", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip Blip(float freq, float volume, float duration)
        {
            int n = Mathf.CeilToInt(Rate * duration);
            var data = new float[n];
            WriteBlip(data, 0, freq, volume, duration);
            var clip = AudioClip.Create($"Blip{freq}", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void WriteBlip(float[] data, int start, float freq, float volume, float duration)
        {
            int n = Mathf.CeilToInt(Rate * duration);
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 6f / duration);
                data[start + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * env * volume;
            }
        }
    }
}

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

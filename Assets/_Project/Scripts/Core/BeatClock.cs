using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// Audio-synced song clock. Uses the DSP clock (sample-accurate) and smooths it with
    /// frame time, because dspTime only advances once per audio buffer.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class BeatClock : MonoBehaviour
    {
        public float bpm = 100f;

        [Tooltip("Seconds. Raise it if you have to hit EARLY to get Perfect (audio reaching your ears late).")]
        public float audioOffset = 0f;

        [Tooltip("Silence before the clip starts, so the first frame hitches don't eat the intro.")]
        public float startDelay = 0.5f;

        AudioSource source;
        double dspStart;
        double lastDsp;
        double smoothTime;

        public bool IsRunning { get; private set; }
        public double SongTime { get; private set; }
        public float SecondsPerBeat => 60f / bpm;
        public double Beat => SongTime / SecondsPerBeat;
        public double ClipLength => source.clip != null ? source.clip.length : 0;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.mute = MusicSettings.Muted;
        }

        public void Play(AudioClip clip, bool loop = false)
        {
            source.clip = clip;
            source.loop = loop;
            dspStart = AudioSettings.dspTime + startDelay;
            source.PlayScheduled(dspStart);
            lastDsp = AudioSettings.dspTime;
            smoothTime = lastDsp - dspStart;
            SongTime = smoothTime - audioOffset;
            IsRunning = true;
        }

        /// <summary>Volume of the clip that drives the clock (0 = silent; the beat keeps time).</summary>
        public void SetVolume(float v)
        {
            if (source == null) source = GetComponent<AudioSource>();
            source.volume = v;
        }

        public void Stop()
        {
            source.Stop();
            IsRunning = false;
        }

        void Update()
        {
            source.mute = MusicSettings.Muted; // main menu's music switch (the beat keeps time)
            if (!IsRunning) return;

            smoothTime += Time.unscaledDeltaTime;

            double dsp = AudioSettings.dspTime;
            if (dsp != lastDsp)
            {
                lastDsp = dsp;
                double error = (dsp - dspStart) - smoothTime;
                // Snap on big drift (hitches), otherwise ease toward the audio clock.
                if (System.Math.Abs(error) > 0.1) smoothTime += error;
                else smoothTime += error * 0.2;
            }

            SongTime = smoothTime - audioOffset;
        }
    }
}

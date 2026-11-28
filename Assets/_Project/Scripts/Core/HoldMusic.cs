using System.Collections.Generic;
using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// Holding keys plays music: each grabbed letter adds the next note of the sequence's
    /// chord and sustains it while held (soft reed organ, like an accordion). The sequence's
    /// chord swells on completion; a pop cuts everything with a sour clash.
    /// Chords cycle per sequence: Am - F - C - G.
    /// Uses pre-generated seamless loops (OnAudioFilterRead doesn't exist on WebGL).
    /// </summary>
    public class HoldMusic : MonoBehaviour
    {
        public BalloonGame game;

        [Header("Mix")]
        [Range(0f, 1f)] public float voiceVolume = 0.14f;
        [Tooltip("Set from outside (the accordion's bellows): 1 = full sound, lower = thin and quiet.")]
        [System.NonSerialized] public float externalGain = 1f;
        [Tooltip("Multiplier while the completed chord rings out.")]
        public float completeSwell = 1.6f;
        public float attackSeconds = 0.04f;
        public float releaseSeconds = 0.35f;
        public float cutSeconds = 0.05f;
        [Range(0f, 1f)] public float perfectPluckVolume = 0.35f;
        [Range(0f, 1f)] public float sourVolume = 0.45f;

        const int Rate = 44100;

        // Am, F, C, G (root Hz, minor?)
        static readonly float[] Roots = { 220f, 174.61f, 130.81f, 196f };
        static readonly bool[] IsMinor = { true, false, false, false };
        // Notes are added in this order as the player grabs: root, fifth, octave, tenth, twelfth.
        static readonly int[] MajorStack = { 0, 7, 12, 16, 19 };
        static readonly int[] MinorStack = { 0, 7, 12, 15, 19 };

        class Voice
        {
            public AudioSource src;
            public float vol, target, rate;
            public Balloon owner;
        }

        readonly List<Voice> voices = new();
        readonly Dictionary<int, AudioClip> toneCache = new();
        readonly Dictionary<int, AudioClip> pluckCache = new();
        AudioSource oneShots;
        AudioClip sour;
        bool subscribed;

        void Awake()
        {
            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject($"Voice{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = true;
                src.volume = 0f;
                voices.Add(new Voice { src = src });
            }
            oneShots = gameObject.AddComponent<AudioSource>();
            oneShots.playOnAwake = false;
            sour = MakeSour();
        }

        // Subscribe in Start: 'game' may be assigned right after AddComponent.
        void Start() => Subscribe();
        void OnEnable() => Subscribe(); // no-op until 'game' is set

        void Subscribe()
        {
            if (game == null || subscribed) return;
            game.BalloonGrabbed += OnGrabbed;
            game.BalloonPopped += OnPopped;
            game.SwapStarted += OnSwap;
            game.SequenceCompleted += OnCompleted;
            game.SequenceCleared += OnCleared;
            game.BalloonLetGo += OnLetGo;
            subscribed = true;
        }

        void OnDisable()
        {
            if (game == null || !subscribed) return;
            game.BalloonGrabbed -= OnGrabbed;
            game.BalloonPopped -= OnPopped;
            game.SwapStarted -= OnSwap;
            game.SequenceCompleted -= OnCompleted;
            game.SequenceCleared -= OnCleared;
            game.BalloonLetGo -= OnLetGo;
            subscribed = false;
        }

        // ---------- Events ----------

        void OnGrabbed(Balloon b)
        {
            float f = NoteFor(b);
            var v = VoiceOf(b) ?? FreeVoice();
            if (v == null) return;

            var clip = Tone(f);
            if (v.owner != b || !v.src.isPlaying || v.src.clip != clip)
            {
                v.src.clip = clip;
                v.src.Play();
                v.vol = 0f;
            }
            v.owner = b;
            Fade(v, voiceVolume, attackSeconds);

            if (b.perfect) oneShots.PlayOneShot(Pluck(f * 2f), perfectPluckVolume);
        }

        // Swap: that finger is moving, its note dips until the new key is grabbed.
        void OnSwap(Balloon b)
        {
            var v = VoiceOf(b);
            if (v != null) Fade(v, voiceVolume * 0.2f, 0.08f);
        }

        // Lesson 1: a released key's note just fades (no sour clash, nothing failed).
        void OnLetGo(Balloon b)
        {
            var v = VoiceOf(b);
            if (v != null) Fade(v, 0f, 0.15f);
        }

        void OnPopped(Balloon b)
        {
            foreach (var v in voices) if (v.owner != null) Fade(v, 0f, cutSeconds);
            oneShots.PlayOneShot(sour, sourVolume);
        }

        void OnCompleted()
        {
            foreach (var v in voices) if (v.owner != null) Fade(v, voiceVolume * completeSwell, 0.08f);
        }

        void OnCleared()
        {
            foreach (var v in voices) if (v.owner != null) Fade(v, 0f, releaseSeconds);
        }

        // ---------- Voices ----------

        void Fade(Voice v, float target, float seconds)
        {
            v.target = target;
            v.rate = Mathf.Max(Mathf.Abs(target - v.vol), voiceVolume) / Mathf.Max(0.001f, seconds);
        }

        Voice VoiceOf(Balloon b)
        {
            foreach (var v in voices) if (v.owner == b) return v;
            return null;
        }

        Voice FreeVoice()
        {
            foreach (var v in voices) if (v.owner == null) return v;
            // Steal the quietest.
            Voice best = null;
            foreach (var v in voices) if (best == null || v.vol < best.vol) best = v;
            return best;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var v in voices)
            {
                if (v.owner == null && v.vol <= 0f) continue;
                // Safety net: a note only rings while its key is still live in the game. Anything that ends
                // a task without an event (the day ending mid-note, a task replaced) would otherwise hang.
                if (v.target > 0f && !Live(v.owner)) Fade(v, 0f, releaseSeconds);
                v.vol = Mathf.MoveTowards(v.vol, v.target, v.rate * dt);
                v.src.volume = v.vol * externalGain;
                if (v.vol <= 0f && v.target <= 0f)
                {
                    v.src.Stop();
                    v.owner = null;
                }
            }
        }

        /// <summary>Still held (or mid-swap) in the game's current sequence, with something running.</summary>
        bool Live(Balloon b)
        {
            if (b == null || game == null) return false;
            if (game.CurrentPhase == BalloonGame.Phase.Idle) return false; // nothing running: nothing should sound
            if (b.state is not (BalloonState.Held or BalloonState.Swapping)) return false;
            var list = game.Balloons;
            for (int i = 0; i < list.Count; i++) if (list[i] == b) return true;
            return false; // left over from a sequence that was replaced
        }

        /// <summary>Fade every note out now (e.g. a scene or day change).</summary>
        public void SilenceAll()
        {
            foreach (var v in voices) if (v.owner != null || v.vol > 0f) Fade(v, 0f, releaseSeconds);
        }

        // ---------- Pitch ----------

        /// <summary>Chord tone for this balloon: n-th grabbed (non-cursed) balloon gets the n-th note.</summary>
        float NoteFor(Balloon b)
        {
            int position = 0;
            var list = game.Balloons;
            for (int i = 0; i < list.Count && list[i] != b; i++)
                if (list[i].kind == BalloonKind.Normal) position++;

            int chord = Mathf.Max(0, game.SequenceNumber - 1) % Roots.Length;
            var stack = IsMinor[chord] ? MinorStack : MajorStack;
            int semis = stack[Mathf.Min(position, stack.Length - 1)] + (position >= stack.Length ? 12 : 0);
            return Roots[chord] * Mathf.Pow(2f, semis / 12f);
        }

        // ---------- Synthesis ----------

        /// <summary>Seamless loop: a whole number of cycles of a reed-organ tone.</summary>
        AudioClip Tone(float freq)
        {
            int key = Mathf.RoundToInt(freq * 10f);
            if (toneCache.TryGetValue(key, out var cached)) return cached;

            int cycles = Mathf.Max(1, Mathf.RoundToInt(freq * 0.5f));
            int n = Mathf.RoundToInt(cycles * Rate / freq);
            float f = cycles * Rate / (float)n; // exact for the loop
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float ph = 2f * Mathf.PI * f * i / Rate;
                data[i] = 0.55f * (Mathf.Sin(ph) + 0.5f * Mathf.Sin(2f * ph) + 0.28f * Mathf.Sin(3f * ph)
                                   + 0.14f * Mathf.Sin(4f * ph) + 0.07f * Mathf.Sin(5f * ph));
            }
            var clip = AudioClip.Create($"Tone{freq:0}", n, 1, Rate, false);
            clip.SetData(data, 0);
            toneCache[key] = clip;
            return clip;
        }

        /// <summary>Bright plucked note for PERFECT grabs.</summary>
        AudioClip Pluck(float freq)
        {
            int key = Mathf.RoundToInt(freq * 10f);
            if (pluckCache.TryGetValue(key, out var cached)) return cached;

            int n = Mathf.CeilToInt(Rate * 0.4f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float ph = 2f * Mathf.PI * freq * t;
                float env = Mathf.Exp(-t * 11f) * Mathf.Min(1f, t * 400f);
                data[i] = env * 0.6f * (Mathf.Sin(ph) + 0.4f * Mathf.Sin(2f * ph) + 0.2f * Mathf.Sin(3f * ph));
            }
            var clip = AudioClip.Create($"Pluck{freq:0}", n, 1, Rate, false);
            clip.SetData(data, 0);
            pluckCache[key] = clip;
            return clip;
        }

        /// <summary>Short dissonant clash (semitone cluster) for a pop.</summary>
        static AudioClip MakeSour()
        {
            int n = Mathf.CeilToInt(Rate * 0.35f);
            var data = new float[n];
            float[] freqs = { 116.5f, 233.1f, 246.9f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 300f);
                float s = 0f;
                foreach (var f in freqs) s += Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t);
                data[i] = env * s * 0.3f;
            }
            var clip = AudioClip.Create("Sour", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

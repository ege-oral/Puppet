using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Puppet.Prototype
{
    /// <summary>
    /// Owns the run: loads the chart, starts the clock, keeps score / string tension.
    /// SPACE to start, ENTER to restart.
    /// </summary>
    public class PrototypeGame : MonoBehaviour
    {
        [Header("Content")]
        public TextAsset chart;
        [Tooltip("Leave empty to use a generated metronome at the chart's BPM.")]
        public AudioClip music;

        [Header("Systems")]
        public BeatClock clock;
        public NoteJudge judge;
        public AudioSource sfx;

        [Header("Tension (0..1). Never fails, only drops.")]
        [Range(0, 1)] public float startTension = 0.3f;
        public float perfectGain = 0.035f;
        public float goodGain = 0.02f;
        public float missLoss = 0.06f;

        public event Action<RuntimeNote, Judgement> Judged;

        public ChartData Data { get; private set; }
        public bool Started { get; private set; }
        public bool Finished { get; private set; }
        public float Tension { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int TotalNotes { get; private set; }
        public readonly int[] Counts = new int[4]; // indexed by Judgement

        AudioClip hitClip, holdClip, missClip;

        void Start()
        {
            Data = ChartLoader.Parse(chart);
            clock.bpm = Data.bpm;
            var notes = ChartLoader.Build(Data);
            TotalNotes = notes.Count;
            judge.Init(clock, notes);
            judge.Judged += OnJudged;
            judge.HoldStarted += _ => sfx.PlayOneShot(holdClip, 0.6f);

            hitClip = ProceduralAudio.Blip(880f, 0.35f, 0.06f);
            holdClip = ProceduralAudio.Blip(660f, 0.35f, 0.12f);
            missClip = ProceduralAudio.Blip(140f, 0.5f, 0.15f);

            Tension = startTension;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (!Started)
            {
                if (kb.spaceKey.wasPressedThisFrame) Begin();
                return;
            }

            if (!Finished && judge.AllDone && clock.Beat >= Data.lengthBeats)
            {
                Finished = true;
                clock.Stop();
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                    ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        void Begin()
        {
            Started = true;
            var clip = music != null ? music : ProceduralAudio.Metronome(Data.bpm, Data.lengthBeats);
            clock.Play(clip);
        }

        void OnJudged(RuntimeNote note, Judgement j)
        {
            Counts[(int)j]++;
            switch (j)
            {
                case Judgement.Perfect:
                case Judgement.Good:
                    Combo++;
                    MaxCombo = Mathf.Max(MaxCombo, Combo);
                    Tension += j == Judgement.Perfect ? perfectGain : goodGain;
                    if (note.type == NoteType.Tap) sfx.PlayOneShot(hitClip);
                    break;
                default:
                    Combo = 0;
                    Tension -= missLoss;
                    sfx.PlayOneShot(missClip, 0.7f);
                    break;
            }
            Tension = Mathf.Clamp01(Tension);
            Judged?.Invoke(note, j);
            GameEvents.Raise(j);
        }
    }
}

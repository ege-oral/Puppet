using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Puppet.Prototype
{
    public enum BalloonState { Hidden, Inflating, Held, Popped, Released }

    public class Balloon
    {
        public Key key;
        public BalloonState state;
        public double spawnBeat;
        public double popBeat;

        /// <summary>0..1 how inflated (1 = about to pop).</summary>
        public float Progress(double beat) =>
            Mathf.Clamp01((float)((beat - spawnBeat) / Math.Max(0.0001, popBeat - spawnBeat)));
    }

    /// <summary>
    /// VERSION 1 — Balloon sequence.
    /// A letter balloon appears on a beat and inflates; press its key before it pops (on a
    /// later beat) and KEEP HOLDING it. The next balloon appears on the next beat. Hold the
    /// whole 3-4 letter sequence to succeed. Letters zig-zag across the physical keyboard so
    /// the hands have to cross. A pop or an early release fails the attempt; each sequence
    /// gets 1 try + N retries, then a new sequence is dealt.
    /// </summary>
    public class BalloonGame : MonoBehaviour
    {
        public enum Phase { Idle, Waiting, Playing, Success, Failed }

        [Header("Systems")]
        public BeatClock clock;
        public AudioSource sfx;
        [Tooltip("Optional. Empty = looping metronome at 'bpm'.")]
        public AudioClip music;

        [Header("Tempo")]
        public float bpm = 75f;
        [Tooltip("Beats from a balloon appearing to it popping.")]
        public float beatsPerBalloon = 2f;
        public float countInBeats = 4f;
        public float pauseBeatsAfterFail = 2f;

        [Header("Sequence")]
        public int startLength = 3;
        [Tooltip("4 is safe on most keyboards. 5+ risks ghosting on laptops.")]
        public int maxLength = 4;
        [Tooltip("Minimum horizontal distance (in key widths) between consecutive letters.")]
        public float minJump = 3f;
        [Tooltip("Extra attempts after the first failure.")]
        public int retries = 2;

        public event Action<Balloon> BalloonPopped;
        public event Action<Balloon> BalloonGrabbed;
        public event Action<Balloon> BalloonSpawned;
        /// <summary>A letter that is neither the live balloon nor already held. No penalty, feedback only.</summary>
        public event Action<Key> WrongKey;

        [Header("Wrong press feedback")]
        [Range(0f, 1f)] public float wrongPressShake = 0.6f;

        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public IReadOnlyList<Balloon> Balloons => balloons;
        public int CurrentIndex { get; private set; }
        public int Attempt { get; private set; } = 1;
        public int MaxAttempts => retries + 1;
        public int SequenceNumber { get; private set; }
        public int Completed { get; private set; }
        public int Abandoned { get; private set; }
        public double NextStartBeat { get; private set; }
        public double Beat => clock != null && clock.IsRunning ? clock.Beat : 0;

        readonly List<Balloon> balloons = new();
        int currentLength;
        AudioClip grabClip, popClip, successClip, spawnClip, wrongClip;

        static readonly Dictionary<Key, float> keyX = new();

        void Awake()
        {
            // Letters only, positioned like the on-screen typewriter keyboard (PuppetGame.KeyboardLayout).
            keyX.Clear();
            var rows = PuppetGame.KeyboardLayout.Rows;
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                keyX[rows[r][c]] = c + PuppetGame.KeyboardLayout.RowOffsets[r];

            grabClip = ProceduralAudio.Blip(660f, 0.35f, 0.08f);
            spawnClip = ProceduralAudio.Blip(440f, 0.12f, 0.05f);
            popClip = ProceduralAudio.Pop();
            successClip = ProceduralAudio.Arpeggio(660f);
            wrongClip = ProceduralAudio.Blip(110f, 0.45f, 0.14f);
        }

        // Own edge detection (compare with last frame) instead of wasPressedThisFrame:
        // same result for players, and it also works with simulated/stepped input.
        readonly HashSet<Key> downLastFrame = new();
        Keyboard kbNow;
        bool Pressed(Key k) => kbNow[k].isPressed && !downLastFrame.Contains(k);

        // Seed with keys already down (e.g. Enter still held after a restart).
        void Start()
        {
            kbNow = Keyboard.current;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (kbNow == null) return;
            downLastFrame.Clear();
            foreach (var k in KeyLayout.AllKeys) if (kbNow[k].isPressed) downLastFrame.Add(k);
            if (kbNow.spaceKey.isPressed) downLastFrame.Add(Key.Space);
            if (kbNow.enterKey.isPressed) downLastFrame.Add(Key.Enter);
        }

        void Update()
        {
            var kb = kbNow = Keyboard.current;
            if (kb == null) return;

            if (Pressed(Key.Enter))
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            double beat = Beat;

            switch (CurrentPhase)
            {
                case Phase.Idle:
                    if (Pressed(Key.Space)) Begin();
                    break;

                case Phase.Waiting:
                case Phase.Failed:
                    if (beat >= NextStartBeat)
                    {
                        if (pendingNewSequence) DealNewSequence();
                        StartAttempt(NextStartBeat);
                    }
                    break;

                case Phase.Playing:
                    TickPlaying(kb, beat);
                    break;

                case Phase.Success:
                    // Wait for the player to let go of everything, then deal the next one.
                    bool anyHeld = false;
                    foreach (var b in balloons) anyHeld |= kb[b.key].isPressed;
                    if (!anyHeld)
                    {
                        foreach (var b in balloons) b.state = BalloonState.Released;
                        currentLength = Mathf.Min(currentLength + 1, maxLength);
                        pendingNewSequence = true;
                        NextStartBeat = Math.Ceiling(beat) + 2;
                        CurrentPhase = Phase.Waiting;
                    }
                    break;
            }
        }

        bool pendingNewSequence;

        void Begin()
        {
            clock.bpm = bpm;
            if (music != null) clock.Play(music, true);
            else clock.Play(ProceduralAudio.MetronomeBar(bpm), true);

            currentLength = Mathf.Max(1, startLength);
            DealNewSequence();
            NextStartBeat = countInBeats;
            CurrentPhase = Phase.Waiting;
        }

        void DealNewSequence()
        {
            pendingNewSequence = false;
            SequenceNumber++;
            Attempt = 1;
            balloons.Clear();
            foreach (var k in Generate(currentLength))
                balloons.Add(new Balloon { key = k, state = BalloonState.Hidden });
        }

        void StartAttempt(double startBeat)
        {
            foreach (var b in balloons) b.state = BalloonState.Hidden;
            CurrentIndex = 0;
            Spawn(balloons[0], startBeat);
            CurrentPhase = Phase.Playing;
        }

        void Spawn(Balloon b, double beat)
        {
            b.spawnBeat = beat;
            b.popBeat = beat + beatsPerBalloon;
            b.state = BalloonState.Hidden; // becomes Inflating when the clock reaches spawnBeat
        }

        void TickPlaying(Keyboard kb, double beat)
        {
            // Every balloon already grabbed must stay held.
            for (int i = 0; i < CurrentIndex; i++)
            {
                if (!kb[balloons[i].key].isPressed)
                {
                    Fail(i);
                    return;
                }
            }

            var cur = balloons[CurrentIndex];

            foreach (var k in keyX.Keys)
            {
                if (k == cur.key || !Pressed(k) || IsGrabbed(k)) continue;
                sfx.pitch = 1f;
                sfx.PlayOneShot(wrongClip);
                ScreenShake.Add(wrongPressShake);
                WrongKey?.Invoke(k);
            }

            if (cur.state == BalloonState.Hidden && beat >= cur.spawnBeat)
            {
                cur.state = BalloonState.Inflating;
                sfx.PlayOneShot(spawnClip);
                BalloonSpawned?.Invoke(cur);
            }

            if (cur.state != BalloonState.Inflating) return;

            if (Pressed(cur.key))
            {
                cur.state = BalloonState.Held;
                sfx.pitch = 1f + CurrentIndex * 0.12f;
                sfx.PlayOneShot(grabClip);
                BalloonGrabbed?.Invoke(cur);
                GameEvents.Raise(Judgement.Good);
                CurrentIndex++;

                if (CurrentIndex >= balloons.Count)
                {
                    Completed++;
                    sfx.pitch = 1f;
                    sfx.PlayOneShot(successClip);
                    GameEvents.Raise(Judgement.Perfect);
                    CurrentPhase = Phase.Success;
                }
                else
                {
                    // Next balloon on the next beat (at least a quarter beat away).
                    Spawn(balloons[CurrentIndex], Math.Ceiling(beat + 0.25));
                }
            }
            else if (beat >= cur.popBeat)
            {
                Fail(CurrentIndex);
            }
        }

        bool IsGrabbed(Key k)
        {
            for (int i = 0; i < CurrentIndex; i++)
                if (balloons[i].key == k) return true;
            return false;
        }

        void Fail(int culprit)
        {
            foreach (var b in balloons)
                if (b.state == BalloonState.Held || b.state == BalloonState.Inflating)
                    b.state = BalloonState.Popped;
            balloons[culprit].state = BalloonState.Popped;

            sfx.pitch = 1f;
            sfx.PlayOneShot(popClip);
            BalloonPopped?.Invoke(balloons[culprit]);
            GameEvents.Raise(Judgement.Miss);

            NextStartBeat = Math.Ceiling(Beat) + pauseBeatsAfterFail;
            CurrentPhase = Phase.Failed;
            if (Attempt >= MaxAttempts)
            {
                Abandoned++;
                pendingNewSequence = true; // same length, new letters
            }
            else
            {
                Attempt++;
            }
        }

        /// <summary>
        /// Zig-zag across the physical keyboard: each letter is on the opposite side of the
        /// previous one, at least <see cref="minJump"/> key-widths away, so hands cross.
        /// </summary>
        List<Key> Generate(int length)
        {
            var all = new List<Key>(keyX.Keys);
            var result = new List<Key>();
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var x in keyX.Values) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
            float mid = (minX + maxX) * 0.5f;

            var first = all[UnityEngine.Random.Range(0, all.Count)];
            result.Add(first);
            int dir = keyX[first] > mid ? -1 : 1;

            var candidates = new List<Key>();
            int guard = 0;
            while (result.Count < length && guard++ < 50)
            {
                float prev = keyX[result[^1]];
                for (float jump = minJump; jump >= 0f; jump -= 1f)
                {
                    candidates.Clear();
                    foreach (var k in all)
                    {
                        if (result.Contains(k)) continue;
                        float dx = (keyX[k] - prev) * dir;
                        if (dx >= jump && dx > 0f) candidates.Add(k);
                    }
                    if (candidates.Count > 0) break;
                }
                if (candidates.Count == 0) { dir = -dir; continue; }

                result.Add(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
                dir = -dir;
            }
            return result;
        }
    }
}

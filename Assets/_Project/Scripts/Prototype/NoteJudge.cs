using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    /// <summary>
    /// Judges taps, chords and holds. "Anchor + taps" falls out naturally: a hold note
    /// overlapping tap notes on other keys.
    /// A chord counts when every key of it was pressed inside the window; the judged
    /// time is the LAST key to go down.
    /// </summary>
    public class NoteJudge : MonoBehaviour
    {
        [Header("Windows (seconds, generous for WebGL latency)")]
        public float perfectWindow = 0.06f;
        public float goodWindow = 0.14f;

        [Tooltip("Releasing a hold this many seconds before its end still counts as complete.")]
        public float holdReleaseGrace = 0.12f;

        public event Action<RuntimeNote, Judgement> Judged;
        public event Action<RuntimeNote> HoldStarted;

        public IReadOnlyList<RuntimeNote> Notes => notes;
        public bool AllDone => firstOpen >= notes.Count;

        readonly List<RuntimeNote> notes = new();
        readonly Dictionary<Key, double> lastPress = new();
        BeatClock clock;
        int firstOpen;

        public void Init(BeatClock beatClock, List<RuntimeNote> chartNotes)
        {
            clock = beatClock;
            notes.Clear();
            notes.AddRange(chartNotes);
            lastPress.Clear();
            firstOpen = 0;
        }

        void Update()
        {
            if (clock == null || !clock.IsRunning) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            double t = clock.SongTime;

            foreach (var key in KeyLayout.AllKeys)
                if (kb[key].wasPressedThisFrame) lastPress[key] = t;

            for (int i = firstOpen; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.state == NoteState.Done) continue;
                if (n.state == NoteState.Pending && n.time - goodWindow > t) break; // sorted: rest is future

                if (n.state == NoteState.Pending) TickPending(n, t, kb);
                else TickHolding(n, t, kb);
            }

            while (firstOpen < notes.Count && notes[firstOpen].state == NoteState.Done) firstOpen++;
        }

        void TickPending(RuntimeNote n, double t, Keyboard kb)
        {
            if (t > n.time + goodWindow)
            {
                Finish(n, Judgement.Miss);
                return;
            }

            double latest = double.MinValue;
            foreach (var k in n.keys)
            {
                if (!kb[k].isPressed) return;
                if (!lastPress.TryGetValue(k, out double pt) || pt < n.time - goodWindow) return;
                latest = Math.Max(latest, pt);
            }

            // Consume the presses so one keystroke can't satisfy two notes.
            foreach (var k in n.keys) lastPress[k] = double.MinValue;

            double err = Math.Abs(latest - n.time);
            var j = err <= perfectWindow ? Judgement.Perfect : Judgement.Good;

            if (n.type == NoteType.Tap)
            {
                Finish(n, j);
            }
            else
            {
                n.startJudgement = j;
                n.state = NoteState.Holding;
                HoldStarted?.Invoke(n);
            }
        }

        void TickHolding(RuntimeNote n, double t, Keyboard kb)
        {
            if (t >= n.endTime)
            {
                Finish(n, n.startJudgement);
                return;
            }

            foreach (var k in n.keys)
            {
                if (kb[k].isPressed) continue;
                Finish(n, t >= n.endTime - holdReleaseGrace ? n.startJudgement : Judgement.Dropped);
                return;
            }
        }

        void Finish(RuntimeNote n, Judgement j)
        {
            n.state = NoteState.Done;
            n.result = j;
            Judged?.Invoke(n, j);
        }
    }
}

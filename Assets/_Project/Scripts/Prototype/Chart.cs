using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    // ---------- JSON shape (JsonUtility) ----------

    [Serializable]
    public class ChartNoteData
    {
        public float beat;
        public string type = "tap";   // "tap" (single key or chord) | "hold"
        public string[] keys;          // Input System Key names: "F", "J", "Semicolon", "Comma"...
        public float length;           // beats, hold only
    }

    [Serializable]
    public class ChartData
    {
        public string title;
        public float bpm = 100f;
        public float lengthBeats;
        public ChartNoteData[] notes;
    }

    // ---------- Runtime ----------

    public enum NoteType { Tap, Hold }
    public enum NoteState { Pending, Holding, Done }
    public enum Judgement { Perfect, Good, Miss, Dropped }

    public class RuntimeNote
    {
        public NoteType type;
        public Key[] keys;
        public double beat;
        public double time;      // seconds
        public double endTime;   // seconds (== time for taps)
        public NoteState state;
        public Judgement startJudgement;
        public Judgement result;
    }

    public static class ChartLoader
    {
        public static ChartData Parse(TextAsset json) => JsonUtility.FromJson<ChartData>(json.text);

        public static List<RuntimeNote> Build(ChartData data)
        {
            float spb = 60f / data.bpm;
            var list = new List<RuntimeNote>();

            foreach (var n in data.notes)
            {
                var keys = new List<Key>();
                foreach (var name in n.keys)
                {
                    if (Enum.TryParse(name, true, out Key k) && k != Key.None) keys.Add(k);
                    else Debug.LogWarning($"[Chart] Unknown key '{name}' at beat {n.beat}");
                }
                if (keys.Count == 0) continue;

                bool hold = string.Equals(n.type, "hold", StringComparison.OrdinalIgnoreCase);
                list.Add(new RuntimeNote
                {
                    type = hold ? NoteType.Hold : NoteType.Tap,
                    keys = keys.ToArray(),
                    beat = n.beat,
                    time = n.beat * spb,
                    endTime = (n.beat + (hold ? Mathf.Max(n.length, 0.5f) : 0f)) * spb,
                    state = NoteState.Pending,
                });
            }

            list.Sort((a, b) => a.time.CompareTo(b.time));
            return list;
        }
    }
}

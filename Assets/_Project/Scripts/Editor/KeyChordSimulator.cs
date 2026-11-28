using System.Collections.Generic;
using System.Text;
using Puppet.Apartment;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype.EditorTools
{
    /// <summary>
    /// Brute-force check that every chord the balloon game can ask for is pressable: no key is ever
    /// blocked (ghosted) by the keys already held, in ANY press order. Uses the built-in key-matrix
    /// rule plus the ghost combos this machine has learned (PlayerPrefs "Puppet.GhostCombos").
    /// Runs in edit mode, no Play needed.
    /// </summary>
    public static class KeyChordSimulator
    {
        [MenuItem("Puppet/Debug/Simulate Key Chords")]
        public static void RunFromMenu()
        {
            string report = Run(3000);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Key chord simulation", report, "OK");
        }

        /// <summary>Returns a readable report. <paramref name="runsPerLength"/> generator runs per chord size.</summary>
        public static string Run(int runsPerLength)
        {
            var sb = new StringBuilder();
            var keys = new List<Key>(BalloonGame.BalloonKeys);
            sb.AppendLine($"Learned ghost combos on this machine: {KeyGhosting.Count}");

            // 1) Every 5-key chord, every press order: does IsSafeChord agree with the real sequence?
            int total = 0, unsafeChords = 0, mismatches = 0;
            var chord = new List<Key>(5);
            int n = keys.Count;
            try
            {
                for (int a = 0; a < n; a++)
                {
                    EditorUtility.DisplayProgressBar("Key chords", "All 5-key chords, all press orders", a / (float)n);
                    for (int b = a + 1; b < n; b++)
                    for (int c = b + 1; c < n; c++)
                    for (int d = c + 1; d < n; d++)
                    for (int e = d + 1; e < n; e++)
                    {
                        chord.Clear();
                        chord.Add(keys[a]); chord.Add(keys[b]); chord.Add(keys[c]); chord.Add(keys[d]); chord.Add(keys[e]);
                        total++;
                        bool safe = KeyGhosting.IsSafeChord(chord);
                        bool allOrders = AllOrdersPressable(chord);
                        if (!safe) unsafeChords++;
                        if (safe && !allOrders) mismatches++; // would be a real bug: "safe" but some order ghosts
                    }
                }

                sb.AppendLine($"All 5-key chords: {total}, would ghost in some order: {unsafeChords}, " +
                              $"checker said safe but an order ghosts: {mismatches}");

                // 2) The generator itself, chord sizes 2..5, with and without keys still held from before.
                int genFails = 0, shortRuns = 0, swapFails = 0, swaps = 0;
                string firstFail = null;
                for (int len = 2; len <= 5; len++)
                {
                    EditorUtility.DisplayProgressBar("Key chords", $"Generator, {len} keys", (len - 2) / 4f);
                    for (int r = 0; r < runsPerLength; r++)
                    {
                        var down = new List<Key>();
                        if (r % 3 == 0) // the player is still holding a couple of letters from the last sequence
                            for (int i = 0; i < 2; i++) down.Add(keys[Random.Range(0, n)]);

                        var seq = BalloonGame.ZigZagKeys(len, 3f, down);
                        if (seq.Count < len) { shortRuns++; continue; }
                        if (!AllOrdersPressable(seq))
                        {
                            genFails++;
                            firstFail ??= string.Join("+", seq);
                            continue;
                        }

                        // A swap moves one held letter somewhere far: the new chord must still work.
                        var from = seq[Random.Range(0, seq.Count)];
                        var to = BalloonGame.PickSwapKey(from, seq, new List<Key>(seq), 3f, null);
                        if (!to.HasValue) continue;
                        swaps++;
                        var after = new List<Key>(seq) { to.Value }; // old one still down while the new one goes in
                        if (!AllOrdersPressable(after)) { swapFails++; firstFail ??= $"swap {string.Join("+", seq)} {from}->{to}"; }
                    }
                }
                sb.AppendLine($"Generator: {runsPerLength * 4} sequences, ghosting: {genFails}, too short: {shortRuns}");
                sb.AppendLine($"Swaps: {swaps}, ghosting: {swapFails}");
                if (firstFail != null) sb.AppendLine($"  first failure: {firstFail}");

                // 3) Fixed letters (RunTask's MakeChordSafe): random 5-key sets get repaired?
                int fixedBad = 0;
                for (int r = 0; r < runsPerLength; r++)
                {
                    var fixedKeys = new List<Key>();
                    while (fixedKeys.Count < 5) { var k = keys[Random.Range(0, n)]; if (!fixedKeys.Contains(k)) fixedKeys.Add(k); }
                    BalloonGame.MakeChordSafe(fixedKeys, null);
                    if (!AllOrdersPressable(fixedKeys)) fixedBad++;
                }
                sb.AppendLine($"Fixed-letter repair: {runsPerLength} random 5-key sets, still ghosting: {fixedBad}");

                // 4) Hand-written content that can't be changed automatically (memo words).
                var badWords = new List<string>();
                foreach (var office in Object.FindObjectsByType<OfficeRoutine>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (var words in new[] { office.memoWordsDay1, office.memoWordsDay2, office.memoWordsDay3 })
                        foreach (var w in words)
                        {
                            var wk = new List<Key>();
                            foreach (char ch in w)
                            {
                                var k = PuppetGame.KeyboardLayout.FromChar(ch);
                                if (k != Key.None && !wk.Contains(k)) wk.Add(k);
                            }
                            if (!AllOrdersPressable(wk) && !badWords.Contains(w)) badWords.Add(w);
                        }
                sb.AppendLine(badWords.Count == 0
                    ? "Memo words in open scenes: all pressable"
                    : $"Memo words that ghost (change them in OfficeRoutine): {string.Join(", ", badWords)}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            return sb.ToString();
        }

        /// <summary>Press the chord one key at a time in every possible order: is any key ever blocked?</summary>
        static bool AllOrdersPressable(List<Key> chord)
        {
            var order = new List<Key>(chord);
            return Permute(order, 0);
        }

        static readonly List<Key> heldScratch = new();

        static bool Permute(List<Key> order, int k)
        {
            if (k == order.Count)
            {
                heldScratch.Clear();
                foreach (var key in order)
                {
                    if (KeyGhosting.IsBlocked(heldScratch, key)) return false;
                    heldScratch.Add(key);
                }
                return true;
            }
            for (int i = k; i < order.Count; i++)
            {
                (order[k], order[i]) = (order[i], order[k]);
                bool ok = Permute(order, k + 1);
                (order[k], order[i]) = (order[i], order[k]);
                if (!ok) return false;
            }
            return true;
        }
    }
}

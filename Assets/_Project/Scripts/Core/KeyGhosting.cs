using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    /// <summary>
    /// Keyboard ghosting memory. Most keyboards can't report some keys while certain others are held
    /// (key-matrix wiring; some even with just 2 held, like G+M then U), so a chord can be physically
    /// impossible on one keyboard and fine on another. When the same letter is missed twice with the
    /// same keys held, we remember "with these held, this key doesn't come through" (saved per
    /// machine) and never ask for that combination again. (Once could just be a slow finger.)
    /// </summary>
    public static class KeyGhosting
    {
        /// <summary>A missed key only counts as ghosting when at least this many keys were held.</summary>
        public const int MinHeldForGhost = 2;
        /// <summary>The classic key-matrix rectangle: 3 corners held, the 4th doesn't come through.</summary>
        const int RectangleHeld = 3;
        /// <summary>Same miss this many times (this session) before it's saved as a ghost.</summary>
        public const int SuspicionsToRecord = 2;

        static readonly Dictionary<string, int> suspicions = new();

        /// <summary>
        /// A letter was missed with <paramref name="held"/> down. Counts it; the second time the same
        /// thing happens it's recorded for good. Returns true when it was recorded now.
        /// </summary>
        public static bool Suspect(IEnumerable<Key> held, Key missed)
        {
            var set = new List<Key>(held);
            set.Remove(missed);
            if (set.Count < MinHeldForGhost) return false;
            set.Sort();
            string id = string.Join(",", set) + ">" + missed;
            suspicions.TryGetValue(id, out int n);
            suspicions[id] = ++n;
            if (n < SuspicionsToRecord) return false;
            Record(set, missed);
            return true;
        }

        const string PrefsKey = "Puppet.GhostCombos";

        struct Combo
        {
            public HashSet<Key> held;
            public Key blocked;
        }

        static List<Combo> combos;

        static List<Combo> Combos
        {
            get
            {
                if (combos == null) Load();
                return combos;
            }
        }

        /// <summary>Remember: holding <paramref name="held"/>, <paramref name="missed"/> didn't come through.</summary>
        public static void Record(IEnumerable<Key> held, Key missed)
        {
            var set = new HashSet<Key>(held);
            set.Remove(missed);
            if (set.Count < MinHeldForGhost) return;
            foreach (var c in Combos)
                if (c.blocked == missed && c.held.SetEquals(set)) return;
            Combos.Add(new Combo { held = set, blocked = missed });
            Save();
            Debug.Log($"[Puppet] Ghosting suspected: {missed} while holding {string.Join("+", set)} — avoiding it from now on.");
        }

        /// <summary>Would asking for <paramref name="candidate"/> while <paramref name="held"/> are down hit a known ghost?</summary>
        public static bool IsBlocked(ICollection<Key> held, Key candidate)
        {
            if (held.Count < MinHeldForGhost) return false;
            if (CompletesSquare(held, candidate)) return true;
            foreach (var c in Combos)
            {
                // A 3-key record is a full key-matrix rectangle (3 held + the missed one), and a
                // rectangle works every way round: hold any 3 corners and the 4th doesn't come through.
                if (c.held.Count == RectangleHeld && (c.blocked == candidate || c.held.Contains(candidate)))
                {
                    bool rest = true;
                    if (c.blocked != candidate && !held.Contains(c.blocked)) rest = false;
                    if (rest)
                        foreach (var k in c.held)
                            if (k != candidate && !held.Contains(k)) { rest = false; break; }
                    if (rest) return true;
                    continue;
                }
                if (c.blocked != candidate) continue;
                bool subset = true;
                foreach (var k in c.held)
                    if (!held.Contains(k)) { subset = false; break; }
                if (subset) return true;
            }
            return false;
        }

        /// <summary>
        /// Can all of <paramref name="chord"/> be held down together, pressed in ANY order (and with
        /// any overlap)? True when no key in it is blocked by all the others. Since IsBlocked only
        /// gets stricter as more keys are held, checking each key against the whole rest covers every
        /// press order at once.
        /// </summary>
        public static bool IsSafeChord(IList<Key> chord)
        {
            if (chord.Count <= MinHeldForGhost) return true;
            var rest = new List<Key>(chord.Count);
            for (int i = 0; i < chord.Count; i++)
            {
                rest.Clear();
                for (int j = 0; j < chord.Count; j++)
                    if (j != i && chord[j] != chord[i]) rest.Add(chord[j]);
                if (IsBlocked(rest, chord[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// Built-in rule, no learning needed: two keys on one row plus the two keys under/over them on
        /// another row (B H N J, or F G V B) is the classic key-matrix rectangle. With three corners
        /// held, most keyboards (MacBook included) can't report the fourth. Because rows are staggered,
        /// "under" means the same column or one to either side.
        /// </summary>
        public static bool CompletesSquare(ICollection<Key> held, Key candidate)
        {
            if (!TryGrid(candidate, out int r, out int c)) return false;
            foreach (var a in held)
            {
                // a: same row as the candidate.
                if (!TryGrid(a, out int ar, out int ac) || ar != r || ac == c) continue;
                foreach (var b in held)
                {
                    // b: the key under/over the candidate on another row, shifted by at most one column.
                    if (!TryGrid(b, out int br, out int bc) || br == r) continue;
                    int shift = bc - c;
                    if (shift < -1 || shift > 1) continue;
                    // The fourth corner: under/over a, with the same shift.
                    int dc = ac + shift;
                    var row = KeyLayout.Rows[br];
                    if (dc >= 0 && dc < row.Length && held.Contains(row[dc])) return true;
                }
            }
            return false;
        }

        static Dictionary<Key, Vector2Int> grid;

        static bool TryGrid(Key key, out int row, out int col)
        {
            if (grid == null)
            {
                grid = new Dictionary<Key, Vector2Int>();
                for (int r = 0; r < KeyLayout.Rows.Length; r++)
                for (int c = 0; c < KeyLayout.Rows[r].Length; c++)
                    grid[KeyLayout.Rows[r][c]] = new Vector2Int(r, c);
            }
            bool found = grid.TryGetValue(key, out var p);
            row = p.x; col = p.y;
            return found;
        }

        public static int Count => Combos.Count;

        public static void Clear()
        {
            combos = new List<Combo>();
            PlayerPrefs.DeleteKey(PrefsKey);
        }

        // Format: "W,Z,N>H;A,S,D>F"
        static void Load()
        {
            combos = new List<Combo>();
            var raw = PlayerPrefs.GetString(PrefsKey, "");
            foreach (var entry in raw.Split(';'))
            {
                var parts = entry.Split('>');
                if (parts.Length != 2 || !System.Enum.TryParse(parts[1], out Key blocked)) continue;
                var set = new HashSet<Key>();
                foreach (var h in parts[0].Split(','))
                    if (System.Enum.TryParse(h, out Key k)) set.Add(k);
                if (set.Count >= MinHeldForGhost) combos.Add(new Combo { held = set, blocked = blocked });
            }
        }

        static void Save()
        {
            var sb = new StringBuilder();
            foreach (var c in combos)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(string.Join(",", c.held)).Append('>').Append(c.blocked);
            }
            PlayerPrefs.SetString(PrefsKey, sb.ToString());
            PlayerPrefs.Save();
        }
    }
}

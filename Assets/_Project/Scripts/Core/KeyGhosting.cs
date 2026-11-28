using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    /// <summary>
    /// Keyboard ghosting memory. Most keyboards can't report some keys while certain 3+ others are
    /// held (key-matrix wiring), so a chord can be physically impossible on one keyboard and fine
    /// on another. When a letter is missed while 3+ keys were held, we remember "with these held,
    /// this key doesn't come through" (saved per machine) and never ask for that combination again.
    /// </summary>
    public static class KeyGhosting
    {
        /// <summary>A missed key only counts as ghosting when at least this many keys were held.</summary>
        public const int MinHeldForGhost = 3;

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
            foreach (var c in Combos)
            {
                if (c.blocked != candidate) continue;
                bool subset = true;
                foreach (var k in c.held)
                    if (!held.Contains(k)) { subset = false; break; }
                if (subset) return true;
            }
            return false;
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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Prototype
{
    public enum Limb { LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>
    /// Physical key grid (Input System Keys are physical positions on a US layout, so this
    /// works on Turkish Q/F, AZERTY etc.). Left half = left limbs, right half = right limbs,
    /// top two rows = arms, bottom row = legs.
    /// </summary>
    public static class KeyLayout
    {
        public static readonly Key[][] Rows =
        {
            new[] { Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P },
            new[] { Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L, Key.Semicolon },
            new[] { Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M, Key.Comma, Key.Period, Key.Slash },
        };

        // Real keyboard row stagger, in key widths.
        public static readonly float[] RowStagger = { 0f, 0.25f, 0.75f };

        static readonly Dictionary<Key, Limb> limbOf = new();
        static readonly List<Key> all = new();

        static KeyLayout()
        {
            for (int r = 0; r < Rows.Length; r++)
            for (int c = 0; c < Rows[r].Length; c++)
            {
                bool left = c < 5;
                Limb limb = r < 2 ? (left ? Limb.LeftArm : Limb.RightArm)
                                  : (left ? Limb.LeftLeg : Limb.RightLeg);
                limbOf[Rows[r][c]] = limb;
                all.Add(Rows[r][c]);
            }
        }

        public static IReadOnlyList<Key> AllKeys => all;

        public static bool TryGetLimb(Key key, out Limb limb) => limbOf.TryGetValue(key, out limb);

        /// <summary>Label as printed on the player's actual keyboard layout.</summary>
        public static string Label(Key key)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                string d = kb[key].displayName;
                if (!string.IsNullOrEmpty(d)) return d.ToUpperInvariant();
            }
            return key switch
            {
                Key.Semicolon => ";",
                Key.Comma => ",",
                Key.Period => ".",
                Key.Slash => "/",
                _ => key.ToString(),
            };
        }

        public static Color LimbColor(Limb limb) => limb switch
        {
            Limb.LeftArm => new Color(0.30f, 0.55f, 1.00f),
            Limb.RightArm => new Color(1.00f, 0.40f, 0.40f),
            Limb.LeftLeg => new Color(0.35f, 0.85f, 0.55f),
            _ => new Color(1.00f, 0.80f, 0.30f),
        };
    }
}

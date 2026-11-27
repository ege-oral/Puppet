using UnityEngine.InputSystem;

namespace PuppetGame
{
    /// <summary>
    /// Typewriter-style letter layout (3 staggered rows, like the mockup).
    /// Keys are PHYSICAL positions (Input System Key), so the same spot works on any keyboard layout.
    /// </summary>
    public static class KeyboardLayout
    {
        public static readonly Key[][] Rows =
        {
            new[] { Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P },
            new[] { Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L },
            new[] { Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M },
        };

        /// <summary>Horizontal shift of each row, in key widths (typewriter stagger).</summary>
        public static readonly float[] RowOffsets = { 0f, 0.35f, 0.85f };

        public static bool IsLetter(Key key) => key >= Key.A && key <= Key.Z;

        /// <summary>'A'..'Z' (any case) to the matching Key, or Key.None.</summary>
        public static Key FromChar(char c)
        {
            c = char.ToUpperInvariant(c);
            return c >= 'A' && c <= 'Z' ? Key.A + (c - 'A') : Key.None;
        }

        public static char ToChar(Key key) => IsLetter(key) ? (char)('A' + (key - Key.A)) : '\0';
    }
}

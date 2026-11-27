using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kukla
{
    /// <summary>Input System üzerinden ortak girdi yardımcıları ve yazılan karakter kuyruğu.</summary>
    public static class Inputs
    {
        static readonly Queue<char> text = new Queue<char>();
        static Keyboard hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            hooked = null;
            text.Clear();
        }

        /// <summary>Her kare çağrılır; klavye değişirse yeniden bağlanır.</summary>
        public static void Hook()
        {
            var kb = Keyboard.current;
            if (kb == hooked) return;
            if (hooked != null) hooked.onTextInput -= OnText;
            hooked = kb;
            if (kb != null) kb.onTextInput += OnText;
        }

        static void OnText(char c)
        {
            if (text.Count < 64) text.Enqueue(c);
        }

        public static void ClearText() => text.Clear();
        public static bool TryTake(out char c)
        {
            if (text.Count > 0) { c = text.Dequeue(); return true; }
            c = '\0';
            return false;
        }

        public static bool Pressed(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
        public static bool Held(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;

        public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public static bool Advance =>
            Pressed(Key.Space) || Pressed(Key.Enter) || Pressed(Key.NumpadEnter) || Click;

        /// <summary>Test hilesi: o anki minigame'i kazanılmış say. Tab (Mac'te fn gerekmez) ya da F1.</summary>
        public static bool Skip => Pressed(Key.Tab) || Pressed(Key.F1);

        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        public static bool JumpPressed => Pressed(Key.Space) || Pressed(Key.W) || Pressed(Key.UpArrow);
        public static bool RightHeld => Held(Key.D) || Held(Key.RightArrow);
        public static bool LeftHeld => Held(Key.A) || Held(Key.LeftArrow);

        /// <summary>Türkçe küçük harf.</summary>
        public static char LowerTr(char c)
        {
            if (c == 'I') return 'ı';
            if (c == 'İ') return 'i';
            return char.ToLowerInvariant(c);
        }

        public static char UpperTr(char c)
        {
            if (c == 'i') return 'İ';
            if (c == 'ı') return 'I';
            return char.ToUpperInvariant(c);
        }

        /// <summary>Karşılaştırma için katlama: Türkçe klavyesi olmayan biri de yazabilsin (ö→o, ş→s...).</summary>
        public static char Fold(char c)
        {
            c = LowerTr(c);
            switch (c)
            {
                case 'ı': return 'i';
                case 'ö': return 'o';
                case 'ü': return 'u';
                case 'ç': return 'c';
                case 'ş': return 's';
                case 'ğ': return 'g';
                default: return c;
            }
        }

        public static string Fold(string s)
        {
            var chars = new char[s.Length];
            for (int i = 0; i < s.Length; i++) chars[i] = Fold(s[i]);
            return new string(chars);
        }
    }
}

using UnityEngine;

namespace Puppet.Prototype
{
    /// <summary>
    /// The player's music on/off switch (main menu), remembered between runs in PlayerPrefs.
    /// "Music" = the background tracks: the theme (ThemeMusic) and the songs/metronome the
    /// BeatClock plays. The notes Edmund makes himself (held letters, accordion) and the sound
    /// effects are gameplay feedback and stay on.
    /// Music players read <see cref="Muted"/> every frame (AudioSource.mute), so a change applies at once.
    /// </summary>
    public static class MusicSettings
    {
        const string Key = "Puppet.MusicMuted";

        static bool loaded, muted;

        public static event System.Action<bool> Changed;

        public static bool Muted
        {
            get
            {
                if (!loaded) { muted = PlayerPrefs.GetInt(Key, 0) == 1; loaded = true; }
                return muted;
            }
            set
            {
                loaded = true;
                if (muted == value) return;
                muted = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static void Toggle() => Muted = !Muted;

        // Re-read PlayerPrefs on every Play (Enter Play Mode without domain reload keeps statics).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; Changed = null; }
    }
}

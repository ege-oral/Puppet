using Puppet.Prototype;
using UnityEngine;

namespace Puppet.Apartment
{
    /// <summary>
    /// The game's main theme ("Puppet Game Theme"), looping under the whole show.
    /// It makes room for the music Edmund makes himself:
    ///  - quieter during a minigame (the held letters play their own notes);
    ///  - silent while he plays the accordion (the busk, the contest, the finale duel).
    /// </summary>
    public class ThemeMusic : MonoBehaviour
    {
        public AudioClip theme;
        [Range(0f, 1f)] public float volume = 0.55f;
        [Tooltip("Share of the volume left during a minigame.")]
        [Range(0f, 1f)] public float minigameVolume = 0.35f;
        [Tooltip("Share of the volume left while Edmund plays his accordion.")]
        [Range(0f, 1f)] public float accordionVolume = 0f;
        [Tooltip("Seconds to fade between levels.")]
        public float fade = 1.2f;
        public float fadeInAtStart = 3f;

        AudioSource src;
        BalloonGame[] games;
        StreetPerformance[] shows;
        FinaleDuel[] duels;
        float level, started;

        void Start()
        {
            if (theme == null) { enabled = false; return; }
            src = gameObject.AddComponent<AudioSource>();
            src.clip = theme;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.Play();
            games = FindObjectsByType<BalloonGame>(FindObjectsSortMode.None);
            shows = FindObjectsByType<StreetPerformance>(FindObjectsSortMode.None);
            duels = FindObjectsByType<FinaleDuel>(FindObjectsSortMode.None);
            started = Time.unscaledTime;
        }

        void Update()
        {
            float target = 1f;
            foreach (var g in games) if (g != null && g.InTask) target = Mathf.Min(target, minigameVolume);
            foreach (var s in shows) if (s != null && s.Playing) target = Mathf.Min(target, accordionVolume);
            foreach (var d in duels) if (d != null && d.Active) target = Mathf.Min(target, accordionVolume);

            float dt = Time.unscaledDeltaTime;
            level = Mathf.MoveTowards(level, target, dt / Mathf.Max(0.05f, fade));
            float intro = fadeInAtStart > 0f ? Mathf.Clamp01((Time.unscaledTime - started) / fadeInAtStart) : 1f;
            src.volume = volume * level * intro;
            src.mute = MusicSettings.Muted; // main menu's music switch
        }
    }
}

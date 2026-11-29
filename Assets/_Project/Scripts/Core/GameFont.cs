using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// The game's one font: Pirata One (Assets/_Game/Resources/Fonts). Every text the code builds
    /// asks for <see cref="Font"/>; texts baked into a scene with Unity's default font (Legacy
    /// Runtime / Arial, or TMP's Liberation Sans) are switched over when the scene loads.
    /// Deliberate other fonts (e.g. the monospace monitor font) are left alone.
    /// </summary>
    public static class GameFont
    {
        public const string ResourcePath = "Fonts/PirataOne-Regular";
        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>(ResourcePath);
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Unity's built-in fallback fonts (what a Text / TextMesh gets when nobody picked one).</summary>
        public static bool IsDefault(Font f) => f == null || f.name is "LegacyRuntime" or "Arial";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyToLoaded(); // the scene we started in
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => ApplyToLoaded();

        /// <summary>Switch every default-font text in the loaded scenes to the game font.</summary>
        public static void ApplyToLoaded()
        {
            var f = Font;
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (IsDefault(t.font)) t.font = f;

            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!IsDefault(tm.font)) continue;
                tm.font = f;
                var mr = tm.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                // World labels keep their depth-tested material, just on the new font's atlas.
                bool worldText = mr.sharedMaterial != null && mr.sharedMaterial.shader != null && mr.sharedMaterial.shader.name == "Puppet/WorldText";
                mr.sharedMaterial = worldText ? Puppet.Apartment.Prims.WorldTextMaterial(f) : f.material;
            }

            var tmpFont = TMP_Settings.defaultFontAsset;
            if (tmpFont != null)
                foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t.font == null || t.font.name.StartsWith("LiberationSans")) t.font = tmpFont;
        }
    }
}

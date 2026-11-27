using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// Builds the on-screen typewriter keyboard and mirrors the real keyboard onto it.
    /// Gameplay listens to <see cref="KeyPressed"/> / <see cref="KeyReleased"/>.
    /// Put it on a RectTransform under a Canvas (1920x1080 reference).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class VirtualKeyboard : MonoBehaviour
    {
        [Serializable]
        public class KeySprites
        {
            public Key key;
            public Sprite normal;
            public Sprite pressed;
        }

        [Serializable]
        public class Style
        {
            [Tooltip("Extra downward nudge while pressed (the red art is already drawn sunk).")]
            public float extraPressDepth = 3f;
            public float shakePixels = 10f;
            [Range(0f, 4f)] public float boilDegrees = 0.8f;
            public float boilFps = 8f;
            [Tooltip("Used only if a key has no red sprite.")]
            public Color fallbackPressedTint = new Color(1f, 0.32f, 0.24f);
            [Tooltip("Used only if a key has no art at all.")]
            public Color placeholderColor = new Color(0.96f, 0.88f, 0.74f);
        }

        [Header("Layout (1920x1080 reference pixels)")]
        [SerializeField] float keyWidth = 124f;
        [SerializeField] Vector2 gap = new Vector2(10f, 12f);

        [Header("Art")]
        [SerializeField] List<KeySprites> keySprites = new List<KeySprites>();

        [SerializeField] Style style = new Style();

        public event Action<Key> KeyPressed;
        public event Action<Key> KeyReleased;

        // Key art canvas size (all key PNGs share it).
        const float ArtWidth = 224f, ArtHeight = 197f;

        readonly Dictionary<Key, KeyView> views = new Dictionary<Key, KeyView>();
        public IReadOnlyDictionary<Key, KeyView> Views => views;

        void Awake() => Build();

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            foreach (var pair in views)
            {
                var control = keyboard[pair.Key];
                pair.Value.SetPressed(control.isPressed);
                if (control.wasPressedThisFrame) KeyPressed?.Invoke(pair.Key);
                if (control.wasReleasedThisFrame) KeyReleased?.Invoke(pair.Key);
            }
        }

        public KeyView GetView(Key key) => views.TryGetValue(key, out var view) ? view : null;

        /// <summary>Creates the key objects. Safe to call more than once.</summary>
        public void Build()
        {
            if (views.Count > 0) return;

            var spriteMap = new Dictionary<Key, KeySprites>();
            foreach (var entry in keySprites) spriteMap[entry.key] = entry;

            float keyHeight = keyWidth * ArtHeight / ArtWidth;
            float pitchX = keyWidth + gap.x;
            float pitchY = keyHeight + gap.y;

            var rows = KeyboardLayout.Rows;
            float totalWidth = 0f;
            for (int r = 0; r < rows.Length; r++)
                totalWidth = Mathf.Max(totalWidth, (KeyboardLayout.RowOffsets[r] + rows[r].Length) * pitchX - gap.x);
            float totalHeight = rows.Length * pitchY - gap.y;
            ((RectTransform)transform).sizeDelta = new Vector2(totalWidth, totalHeight);

            for (int r = 0; r < rows.Length; r++)
            {
                float y = totalHeight / 2f - keyHeight / 2f - r * pitchY;
                for (int c = 0; c < rows[r].Length; c++)
                {
                    float x = -totalWidth / 2f + keyWidth / 2f + (KeyboardLayout.RowOffsets[r] + c) * pitchX;
                    spriteMap.TryGetValue(rows[r][c], out var sprites);
                    CreateKey(rows[r][c], new Vector2(x, y), new Vector2(keyWidth, keyHeight), sprites);
                }
            }
        }

        void CreateKey(Key key, Vector2 position, Vector2 size, KeySprites sprites)
        {
            var root = new GameObject($"Key_{key}", typeof(RectTransform));
            var rootRect = (RectTransform)root.transform;
            rootRect.SetParent(transform, false);
            rootRect.sizeDelta = size;
            rootRect.anchoredPosition = position;

            var cap = new GameObject("Cap", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var capRect = cap.rectTransform;
            capRect.SetParent(rootRect, false);
            capRect.anchorMin = Vector2.zero;
            capRect.anchorMax = Vector2.one;
            capRect.offsetMin = capRect.offsetMax = Vector2.zero;
            cap.preserveAspect = true;
            cap.raycastTarget = false;

            if (sprites == null || sprites.normal == null)
            {
                // No art: flat placeholder with the letter so the keyboard still works.
                var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.rectTransform.SetParent(capRect, false);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize = 48;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = Color.black;
                label.raycastTarget = false;
                label.text = KeyboardLayout.ToChar(key).ToString();
            }

            var view = root.AddComponent<KeyView>();
            view.Init(key, cap, sprites?.normal, sprites?.pressed, style);
            views[key] = view;
        }

#if UNITY_EDITOR
        /// <summary>Editor helper used by the scene builder to assign art.</summary>
        public void EditorSetArt(List<KeySprites> sprites) => keySprites = sprites;
#endif
    }
}

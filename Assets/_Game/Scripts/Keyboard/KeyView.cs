using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// One on-screen key with two states: default (cream) and pressed (red, sunk).
    /// Built by <see cref="VirtualKeyboard"/>.
    /// </summary>
    public class KeyView : MonoBehaviour
    {
        public Key Key { get; private set; }
        public bool IsPressed => pressed;

        Image cap;
        RectTransform capRect;
        Sprite defaultSprite, pressedSprite;
        VirtualKeyboard.Style style;

        bool pressed;
        float shake;          // 0..1
        float boilTimer, boilAngle, phase;

        public void Init(Key key, Image cap, Sprite defaultSprite, Sprite pressedSprite, VirtualKeyboard.Style style)
        {
            Key = key;
            this.cap = cap;
            capRect = cap.rectTransform;
            this.defaultSprite = defaultSprite;
            this.pressedSprite = pressedSprite;
            this.style = style;
            phase = Random.value * 10f;
            boilTimer = Random.value / Mathf.Max(1f, style.boilFps);
            Apply();
        }

        public void SetPressed(bool value)
        {
            if (pressed == value) return;
            pressed = value;
            Apply();
        }

        /// <summary>Wiggle the key, e.g. for a wrong letter.</summary>
        public void Shake(float amount = 1f) => shake = Mathf.Max(shake, amount);

        void Apply()
        {
            if (cap == null) return;
            if (defaultSprite != null)
            {
                cap.sprite = pressed && pressedSprite != null ? pressedSprite : defaultSprite;
                // No red art yet? Fall back to tinting the cream key.
                cap.color = pressed && pressedSprite == null ? style.fallbackPressedTint : Color.white;
            }
            else
            {
                cap.color = pressed ? style.fallbackPressedTint : style.placeholderColor;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            shake = Mathf.MoveTowards(shake, 0f, dt * 4f);

            // Hand-drawn "boil": a tiny random tilt a few times per second.
            if (style.boilFps > 0f)
            {
                boilTimer -= dt;
                if (boilTimer <= 0f)
                {
                    boilTimer += 1f / style.boilFps;
                    boilAngle = Random.Range(-style.boilDegrees, style.boilDegrees);
                }
            }

            float shakeX = shake > 0f ? Mathf.Sin((Time.unscaledTime + phase) * 70f) * style.shakePixels * shake : 0f;
            capRect.anchoredPosition = new Vector2(shakeX, pressed ? -style.extraPressDepth : 0f);
            capRect.localRotation = Quaternion.Euler(0f, 0f, boilAngle);
        }
    }
}

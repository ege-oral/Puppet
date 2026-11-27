using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuppetGame
{
    /// <summary>
    /// One on-screen key with two states: default (cream) and pressed (red, sunk).
    /// Built by <see cref="VirtualKeyboard"/>. Motion uses DOTween.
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
        float boilTimer;

        public void Init(Key key, Image cap, Sprite defaultSprite, Sprite pressedSprite, VirtualKeyboard.Style style)
        {
            Key = key;
            this.cap = cap;
            capRect = cap.rectTransform;
            this.defaultSprite = defaultSprite;
            this.pressedSprite = pressedSprite;
            this.style = style;
            boilTimer = Random.value / Mathf.Max(1f, style.boilFps);
            ApplyLook();
        }

        public void SetPressed(bool value)
        {
            if (pressed == value) return;
            pressed = value;
            ApplyLook();

            capRect.DOKill(complete: true);
            if (pressed)
            {
                capRect.DOAnchorPosY(-style.extraPressDepth, 0.05f).SetUpdate(true);
                capRect.DOPunchScale(new Vector3(0.08f, -0.08f, 0f), 0.18f, 6, 0.6f).SetUpdate(true);
            }
            else
            {
                capRect.DOAnchorPosY(0f, 0.22f).SetEase(Ease.OutBack, 3f).SetUpdate(true);
            }
        }

        /// <summary>Wiggle the key, e.g. for a wrong letter.</summary>
        public void Shake(float amount = 1f)
        {
            capRect.DOKill(complete: true);
            capRect.DOShakeAnchorPos(0.3f, new Vector2(style.shakePixels * amount, 0f), 25, 0f, false, true)
                .SetUpdate(true);
        }

        void ApplyLook()
        {
            if (cap == null) return;
            if (defaultSprite != null)
            {
                cap.sprite = pressed && pressedSprite != null ? pressedSprite : defaultSprite;
                // No red art? Fall back to tinting the cream key.
                cap.color = pressed && pressedSprite == null ? style.fallbackPressedTint : Color.white;
            }
            else
            {
                cap.color = pressed ? style.fallbackPressedTint : style.placeholderColor;
            }
        }

        void Update()
        {
            // Hand-drawn "boil": a tiny random tilt a few times per second.
            if (style.boilFps <= 0f) return;
            boilTimer -= Time.unscaledDeltaTime;
            if (boilTimer > 0f) return;
            boilTimer += 1f / style.boilFps;
            capRect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-style.boilDegrees, style.boilDegrees));
        }

        void OnDestroy() => capRect?.DOKill();
    }
}

using UnityEngine;

namespace PuppetGame
{
    /// <summary>
    /// Keeps the game at 16:9 on any monitor by adding black bars.
    /// Pair with a background camera that clears to black (the scene builder adds one).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class LetterboxCamera : MonoBehaviour
    {
        [SerializeField] float targetAspect = 16f / 9f;

        Camera cam;
        int lastWidth, lastHeight;

        void Awake()
        {
            cam = GetComponent<Camera>();
            Apply();
        }

        void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight) Apply();
        }

        void Apply()
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            if (lastWidth <= 0 || lastHeight <= 0) return;

            float screenAspect = (float)lastWidth / lastHeight;
            if (screenAspect > targetAspect)
            {
                float w = targetAspect / screenAspect;
                cam.rect = new Rect((1f - w) / 2f, 0f, w, 1f);
            }
            else
            {
                float h = screenAspect / targetAspect;
                cam.rect = new Rect(0f, (1f - h) / 2f, 1f, h);
            }
        }
    }
}

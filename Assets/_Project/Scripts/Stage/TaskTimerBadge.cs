using Puppet.Prototype;
using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Apartment
{
    /// <summary>
    /// A little clock above a timed task (no text): fills while it cooks, pulses and drains
    /// while it waits for you, turns red and shakes once it boiled over / burnt. When the task is
    /// off-screen the badge sticks to the screen edge with an arrow pointing at it.
    /// </summary>
    public class TaskTimerBadge : MonoBehaviour
    {
        public Station station;
        public RectTransform canvasRoot;
        public Camera cam;
        [Tooltip("World height above the station's floor where the badge floats.")]
        public float height = 2.7f;
        public float edgeMargin = 70f;

        static readonly Color Ink = new(0.16f, 0.11f, 0.09f);
        static readonly Color Cream = new(0.97f, 0.9f, 0.78f);
        static readonly Color Brass = new(0.95f, 0.72f, 0.25f);
        static readonly Color Red = new(0.86f, 0.24f, 0.2f);

        RectTransform root, arrow;
        Image fill, disc;
        float show; // 0..1 pop

        void Awake() => Build();

        void LateUpdate()
        {
            var phase = station.Phase;
            bool visible = phase is StationPhase.Cooking or StationPhase.Ready or StationPhase.Burnt && !station.Active;
            show = Mathf.MoveTowards(show, visible ? 1f : 0f, Time.deltaTime / (visible ? 0.25f : 0.15f));
            root.gameObject.SetActive(show > 0f);
            if (show <= 0f) return;

            // Fill + colour by phase.
            float pulse = 0f;
            switch (phase)
            {
                case StationPhase.Cooking:
                    fill.fillAmount = station.CookProgress;
                    fill.color = Color.Lerp(Cream, Brass, station.CookProgress * 0.6f);
                    break;
                case StationPhase.Ready:
                    fill.fillAmount = station.ReadyLeft;
                    fill.color = Color.Lerp(Red, Brass, station.ReadyLeft);
                    pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(14f, 7f, station.ReadyLeft));
                    break;
                case StationPhase.Burnt:
                    fill.fillAmount = 1f;
                    fill.color = Red;
                    pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                    break;
            }
            disc.color = Color.Lerp(new Color(0.3f, 0.24f, 0.2f), Ink, pulse);

            // Follow the station; stick to the screen edge (with an arrow) when it's off-screen.
            var world = station.transform.position + Vector3.up * height;
            var screen = cam.WorldToScreenPoint(world);
            bool behind = screen.z < 0f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, cam, out var local);
            float halfW = canvasRoot.rect.width * 0.5f - edgeMargin, halfH = canvasRoot.rect.height * 0.5f - edgeMargin;
            int side = behind ? -1 : local.x > halfW ? 1 : local.x < -halfW ? -1 : 0;
            local.x = Mathf.Clamp(local.x, -halfW, halfW);
            local.y = Mathf.Clamp(local.y, -halfH * 0.2f, halfH); // never down into the keyboard area
            root.anchoredPosition = local;
            arrow.gameObject.SetActive(side != 0);
            if (side != 0)
            {
                arrow.anchoredPosition = new Vector2(side * 52f, 0f);
                arrow.localRotation = Quaternion.Euler(0f, 0f, side > 0 ? 0f : 180f);
            }

            float shake = phase == StationPhase.Burnt ? Mathf.Sin(Time.time * 40f) * 5f : 0f;
            root.localRotation = Quaternion.Euler(0f, 0f, shake);
            root.localScale = Vector3.one * (EaseOutBack(show) * (1f + pulse * 0.15f));
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        void Build()
        {
            root = new GameObject($"Timer ({station.name})", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvasRoot, false);
            root.SetSiblingIndex(0); // behind the keyboard and balloons
            var circle = Circle();
            disc = Img("Disc", root, Ink, 74f, circle);
            Img("Face", root, new Color(0.35f, 0.28f, 0.24f), 60f, circle);
            fill = Img("Fill", root, Cream, 60f, circle);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            Img("Pin", root, Ink, 12f, circle);

            var a = Img("Arrow", root, Cream, 34f, InkArt.Arrow());
            a.rectTransform.sizeDelta = new Vector2(34f, 30f);
            arrow = a.rectTransform;
            root.gameObject.SetActive(false);
        }

        static Image Img(string name, Transform parent, Color c, float size, Sprite sprite)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.sprite = sprite;
            img.color = c;
            return img;
        }

        static Sprite circle;

        static Sprite Circle()
        {
            if (circle != null) return circle;
            const int n = 96;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n * 0.5f - d) * 255));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }
    }
}

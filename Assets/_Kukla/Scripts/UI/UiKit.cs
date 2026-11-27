using UnityEngine;
using UnityEngine.UI;

namespace Kukla
{
    /// <summary>Koddan uGUI oluşturma yardımcıları. Tüm öğeler ebeveynin ortasına göre konumlanır.</summary>
    public static class UiKit
    {
        static Font font, mono;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Monitör ekranları için eş aralıklı yazı tipi (bulunamazsa varsayılan).</summary>
        public static Font Mono
        {
            get
            {
                if (mono == null)
                {
                    mono = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Consolas", "Courier New", "Monaco" }, 32);
                    if (mono == null) mono = Font;
                }
                return mono;
            }
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Img(Transform parent, string name, Color c, Vector2 size, Vector2 pos, bool raycast = false)
        {
            var rt = Rect(parent, name, size, pos);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Txt(Transform parent, string s, int size, Color c, Vector2 box, Vector2 pos,
            TextAnchor anchor = TextAnchor.MiddleCenter, Font f = null)
        {
            var rt = Rect(parent, "Text", box, pos);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f != null ? f : Font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Arka planı tıklanabilir bir kutu ve ortasında yazı. Button bileşeni eklenmez.</summary>
        public static Image Box(Transform parent, string label, Vector2 size, Vector2 pos, Color bg, Color fg, int fontSize, out Text text)
        {
            var img = Img(parent, "Btn_" + label, bg, size, pos, true);
            text = Txt(img.transform, label, fontSize, fg, size - new Vector2(20, 0), Vector2.zero);
            return img;
        }

        public static Button Button(Transform parent, string label, Vector2 size, Vector2 pos, Color bg, Color fg, int fontSize, out Text text)
        {
            var img = Box(parent, label, size, pos, bg, fg, fontSize, out text);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = cb;
            return b;
        }

        public static void Outline(Graphic g, Color c, float px = 2f)
        {
            var o = g.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(px, -px);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}

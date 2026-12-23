using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Shared Sylva paper-ink-moss-brass visual theme preserved from the approved aesthetic direction.
    /// </summary>
    public static class SylvaTheme
    {
        public static readonly Color Paper = new Color(0.965f, 0.969f, 0.925f, 0.98f);
        public static readonly Color PaperInset = new Color(0.920f, 0.930f, 0.875f, 1f);
        public static readonly Color Ink = new Color(0.11f, 0.22f, 0.22f, 1f);
        public static readonly Color MutedInk = new Color(0.30f, 0.38f, 0.33f, 1f);
        public static readonly Color Moss = new Color(0.13f, 0.36f, 0.31f, 1f);
        public static readonly Color Brass = new Color(0.56f, 0.40f, 0.20f, 1f);
        public static readonly Color Gold = new Color(0.89f, 0.77f, 0.49f, 1f);
        public static readonly Color Ivory = new Color(0.97f, 0.96f, 0.90f, 1f);
        public static readonly Color SoftText = new Color(0.80f, 0.86f, 0.80f, 1f);
        public static readonly Color Glass = new Color(0.065f, 0.115f, 0.100f, 0.88f);
        public static readonly Color Veil = new Color(0.05f, 0.11f, 0.09f, 0.56f);
        public static readonly Color AlertHighlight = new Color(0.95f, 0.80f, 0.78f, 1f);
        public static readonly Color AlertText = new Color(0.68f, 0.20f, 0.18f, 1f);

        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go.GetComponent<RectTransform>();
        }

        public static void Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        public static TextMeshProUGUI Label(
            Transform parent,
            TMP_FontAsset font,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button ActionButton(
            Transform parent,
            TMP_FontAsset font,
            string name,
            string caption,
            Color bgColor,
            Color textColor,
            float fontSize,
            Action onClick)
        {
            RectTransform rt = Panel(parent, name, bgColor);
            Image img = rt.GetComponent<Image>();
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.07f, 1.02f, 1f);
            cb.pressedColor = new Color(0.84f, 0.88f, 0.85f, 1f);
            cb.disabledColor = new Color(0.65f, 0.68f, 0.66f, 0.7f);
            btn.colors = cb;

            TextMeshProUGUI label = Label(rt, font, caption, fontSize, textColor, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 8f);

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }
            return btn;
        }

        public static LayoutElement SetLayout(Component c, float prefWidth = -1f, float prefHeight = -1f, float flexWidth = -1f)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (prefWidth >= 0f) le.preferredWidth = prefWidth;
            if (prefHeight >= 0f) le.preferredHeight = prefHeight;
            if (flexWidth >= 0f) le.flexibleWidth = flexWidth;
            return le;
        }

        public static VerticalLayoutGroup VStack(GameObject go, float spacing = 12f, int padH = 24, int padV = 20)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padH, padH, padV, padV);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(GameObject go, float spacing = 14f, int padH = 0, int padV = 0)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padH, padH, padV, padV);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = false;
            return h;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    internal static class ChapterWorldUi
    {
        internal static readonly Color Control = new Color32(39, 64, 73, 255);
        private static readonly Color Gold = new Color32(255, 205, 124, 255);

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            if (color.HasValue)
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.color = color.Value;
                image.raycastTarget = false;
            }
            return rect;
        }

        private static Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color? color = null)
        {
            RectTransform rect = Box(parent, "Label", new Vector2(.5f, .5f), position, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Ui.Font;
            label.fontSize = fontSize;
            label.color = color ?? C.text;
            label.alignment = TextAnchor.MiddleLeft;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        internal static Button Button(Transform parent, string label, Vector2 position, Vector2 size, Action click)
        {
            RectTransform rect = Box(parent, label, new Vector2(.5f, .5f), position, size, Control);
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color32(170, 220, 231, 255);
            colors.pressedColor = Gold;
            colors.disabledColor = new Color32(132, 142, 145, 160);
            button.colors = colors;
            button.onClick.AddListener(() => click());
            Label(rect, label, Vector2.zero, size - new Vector2(8, 2), 17).alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}

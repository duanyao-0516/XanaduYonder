using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal static class DialogCompactTextLayout
    {
        internal static void Fit(RectTransform panel, Text[] paragraphs, bool stacked, params Button[] buttons)
        {
            var baseHeights = new float[buttons.Length];
            for (int i = 0; i < buttons.Length; i++) baseHeights[i] = ((RectTransform)buttons[i].transform).rect.height;

            void Layout()
            {
                float y = 110;
                foreach (var text in paragraphs)
                {
                    if (text == null) continue;
                    float height = Mathf.Ceil(text.preferredHeight) + 4;
                    Place(text.rectTransform, y, height);
                    y += height + 14;
                }
                y += 10;
                for (int first = 0; first < buttons.Length;)
                {
                    int end = stacked ? first + 1 : buttons.Length;
                    float height = 0;
                    for (int i = first; i < end; i++)
                        height = Mathf.Max(height, Mathf.Max(baseHeights[i], Mathf.Ceil(buttons[i].GetComponentInChildren<Text>().preferredHeight) + 12));
                    for (int i = first; i < end; i++)
                    {
                        Place((RectTransform)buttons[i].transform, y, height);
                        buttons[i].GetComponentInChildren<Text>().rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                    }
                    y += height + 12;
                    first = end;
                }
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y + 16);
            }

            var typography = panel.GetComponentInParent<DialogTypography>();
            if (typography == null) Layout();
            else typography.FitContent(Layout);
        }

        private static void Place(RectTransform rect, float y, float height)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }
}

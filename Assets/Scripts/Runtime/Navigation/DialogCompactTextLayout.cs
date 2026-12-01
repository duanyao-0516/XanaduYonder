using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal static class DialogCompactTextLayout
    {
        internal static void Fit(RectTransform panel, Text[] paragraphs, DialogActionGroup actions,
            float bodyTop = 110, float unitScale = 1)
        {
            void Layout()
            {
                float y = bodyTop;
                foreach (var text in paragraphs)
                {
                    if (text == null) continue;
                    float height = Mathf.Ceil(text.preferredHeight) + 4 * unitScale;
                    Place(text.rectTransform, y, height);
                    y += height + 14 * unitScale;
                }
                float bottom = actions.FitCaptions(y + 10 * unitScale);
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bottom + 28 * unitScale);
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

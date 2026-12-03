using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal sealed class DialogMetricTable
    {
        private readonly RectTransform parent;
        private readonly float left, width, columnGap, rowGap, minRowHeight;
        private readonly int fontSize;
        private readonly List<DialogMetricRow> rows = new List<DialogMetricRow>();

        internal DialogMetricTable(RectTransform parent, float left, float width, int fontSize = 24,
            float columnGap = 16, float rowGap = 8, float minRowHeight = 0)
        {
            this.parent = parent;
            this.left = left;
            this.width = width;
            this.fontSize = fontSize;
            this.columnGap = columnGap;
            this.rowGap = rowGap;
            this.minRowHeight = minRowHeight;
        }

        internal (Text label, Text value) Add(string caption, string value)
        {
            var rect = UiFactory.Rect(parent, "Score row", left, 0, width, minRowHeight);
            var row = rect.gameObject.AddComponent<DialogMetricRow>();
            row.Label = UiFactory.Label(rect, caption, 0, 0, width, minRowHeight, fontSize, UiFactory.Ink, TextAnchor.MiddleLeft);
            row.Value = UiFactory.Label(rect, value, 0, 0, width, minRowHeight, fontSize, UiFactory.Ink, TextAnchor.MiddleRight);
            row.Label.name = "Metric label";
            row.Value.name = "Metric value";
            row.Label.supportRichText = row.Value.supportRichText = false;
            rows.Add(row);
            return (row.Label, row.Value);
        }

        // Measure the whole table so all rows switch columns together at large text sizes.
        internal float Layout(float top)
        {
            return Layout(top, left, width);
        }

        private float Layout(float top, float start, float availableWidth)
        {
            float labelWidth = 0, valueWidth = 0;
            foreach (var row in rows)
            {
                labelWidth = Mathf.Max(labelWidth, Mathf.Ceil(row.Label.preferredWidth));
                valueWidth = Mathf.Max(valueWidth, Mathf.Ceil(row.Value.preferredWidth));
            }
            bool stacked = labelWidth + columnGap + valueWidth > availableWidth;
            float valueLeft = stacked ? 0 : labelWidth + columnGap;
            foreach (var row in rows)
            {
                var label = row.Label.rectTransform;
                var value = row.Value.rectTransform;
                label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, stacked ? availableWidth : labelWidth);
                value.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, availableWidth - valueLeft);
                float nameHeight = Mathf.Ceil(row.Label.preferredHeight);
                float valueHeight = Mathf.Ceil(row.Value.preferredHeight);
                float height = Mathf.Max(minRowHeight, stacked ? nameHeight + valueHeight : Mathf.Max(nameHeight, valueHeight));
                label.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, stacked ? nameHeight : height);
                value.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, stacked ? valueHeight : height);
                value.anchoredPosition = new Vector2(valueLeft, stacked ? -nameHeight : 0);
                var rect = (RectTransform)row.transform;
                rect.anchoredPosition = new Vector2(start, -top);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, availableWidth);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                top += height + rowGap;
            }
            return rows.Count == 0 ? top : top - rowGap;
        }

        internal System.Action FitCard(float top, DialogActionGroup actions, Text note = null, RectTransform entries = null,
            float unitScale = 1, bool visibleOnlyActions = false)
        {
            var typography = parent.GetComponentInParent<DialogTypography>();
            void Fit()
            {
                float start = left, span = width;
                // The typography pass has already fitted this card's heading to the current screen.
                var heading = typography != null ? typography.Heading : null;
                if (heading != null && heading.transform.parent == parent &&
                    (heading.alignment == TextAnchor.MiddleLeft || heading.alignment == TextAnchor.UpperLeft ||
                     heading.alignment == TextAnchor.LowerLeft))
                {
                    var rect = heading.rectTransform;
                    float xMin = parent.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).x;
                    float xMax = parent.InverseTransformPoint(rect.TransformPoint(rect.rect.max)).x;
                    start = xMin - parent.rect.xMin;
                    span = xMax - xMin;
                }
                float y = Layout(top, start, span) + 8 * unitScale;
                if (note != null)
                {
                    note.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, span);
                    float height = Mathf.Ceil(note.preferredHeight);
                    note.rectTransform.anchoredPosition = new Vector2(start, -y);
                    note.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                    y += height;
                }
                if (entries != null)
                {
                    y += 16 * unitScale;
                    entries.anchoredPosition = new Vector2(entries.anchoredPosition.x, -y);
                    y += entries.rect.height;
                }
                parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actions.FitCaptions(y + 12 * unitScale, visibleOnlyActions) + 28 * unitScale);
            }

            if (typography != null) typography.FitContent(Fit);
            else Fit();
            return Fit;
        }

        internal static bool Owns(Text text) => text != null && text.GetComponentInParent<DialogMetricRow>() != null;
    }
}

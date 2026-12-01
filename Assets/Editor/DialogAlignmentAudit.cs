using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Runtime;

namespace XanaduYonder.EditorTools
{
    // Sample the active UGUI tree at the same render callback that writes the PNG.
    internal static class DialogAlignmentAudit
    {
        [Serializable]
        internal sealed class Label
        {
            public string text, role, alignment, control, card, font, fontStyle, ink, metricPart;
            public int controlId, group, parentId, familyId, actionGroupId;
            public float left, width, top, height, controlLeft, controlWidth, controlTop, controlHeight, renderedFontSize;
            public float glyphTop, glyphBottom, viewportTop, viewportHeight;
            public int lines;
            public bool direct, reading, compact, horizontalScroll, sharedAction, sharedMetric;
            public bool glyphMeasured, plainReadingViewport, readingOverflows, readingArt;
        }

        public static Label[] Measure(Transform scope, Text heading, DialogSheetLayout sheet)
        {
            var surface = sheet != null ? sheet.Content : heading?.transform.parent as RectTransform;
            if (surface == null) surface = scope as RectTransform;
            if (surface == null || surface.rect.width < 1) return Array.Empty<Label>();
            var result = new List<Label>();
            var actionGroups = new Dictionary<DialogActionGroup, int>();
            var corners = new Vector3[4];
            var scale = 360f / surface.rect.width;

            void Bounds(RectTransform rect, out float left, out float width, out float top, out float height)
            {
                rect.GetWorldCorners(corners);
                var first = surface.InverseTransformPoint(corners[0]);
                float lo = first.x, hi = first.x, bottom = first.y, y = first.y;
                for (int index = 1; index < corners.Length; index++)
                {
                    var pt = surface.InverseTransformPoint(corners[index]);
                    lo = Mathf.Min(lo, pt.x); hi = Mathf.Max(hi, pt.x);
                    bottom = Mathf.Min(bottom, pt.y); y = Mathf.Max(y, pt.y);
                }
                left = (lo - surface.rect.xMin) * scale;
                width = (hi - lo) * scale;
                top = (surface.rect.yMax - y) * scale;
                height = (y - bottom) * scale;
            }
            void MeasureGlyphs(Text text, Label label)
            {
                var verts = text.cachedTextGenerator.verts;
                if (verts.Count < 4 || text.pixelsPerUnit <= 0) return;
                // Use the same generated quads, pixel scaling and rounding as UGUI Text.OnPopulateMesh.
                float units = 1f / text.pixelsPerUnit;
                Vector2 first = (Vector2)verts[0].position * units;
                Vector2 adjustment = text.PixelAdjustPoint(first) - first;
                float top = float.PositiveInfinity, bottom = float.NegativeInfinity;
                for (int i = 0; i + 3 < verts.Count; i += 4)
                {
                    Vector3 a = verts[i].position, b = verts[i + 2].position;
                    if (Mathf.Abs(a.x - b.x) < .01f || Mathf.Abs(a.y - b.y) < .01f) continue;
                    for (int j = i; j < i + 4; j++)
                    {
                        var point = (Vector2)verts[j].position * units + adjustment;
                        float y = (surface.rect.yMax - surface.InverseTransformPoint(text.transform.TransformPoint(point)).y) * scale;
                        top = Mathf.Min(top, y); bottom = Mathf.Max(bottom, y);
                    }
                }
                if (bottom <= top) return;
                label.glyphTop = top; label.glyphBottom = bottom; label.glyphMeasured = true;
            }
            foreach (var text in scope.GetComponentsInChildren<Text>())
            {
                if (!text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text) || text.color.a <= .01f) continue;
                var owner = text.GetComponentInParent<DialogFocusScope>();
                if (owner != null && owner.transform != scope && owner.transform.IsChildOf(scope)) continue;
                var control = text.GetComponentInParent<Selectable>();
                var target = text.rectTransform;
                var parent = target.parent;
                var metric = text.GetComponentInParent<DialogMetricRow>();
                var label = new Label { text = text.text, lines = text.cachedTextGenerator.lineCount,
                    alignment = text.alignment.ToString(), direct = parent == surface,
                    parentId = parent != null ? parent.GetInstanceID() : 0,
                    familyId = parent != null && parent.parent != null ? parent.parent.GetInstanceID() : 0,
                    font = text.font != null ? text.font.name : "", fontStyle = text.fontStyle.ToString(),
                    sharedMetric = DialogMetricTable.Owns(text),
                    metricPart = metric != null ? (metric.Label == text ? "name" : metric.Value == text ? "value" : "") :
                        (text.name == "Metric label" ? "name" : text.name == "Metric value" ? "value" : ""),
                    ink = ColorUtility.ToHtmlStringRGBA(text.color) };
                Bounds(target, out label.left, out label.width, out label.top, out label.height);
                float generatedSize = text.resizeTextForBestFit && text.pixelsPerUnit > 0 && text.cachedTextGenerator.fontSizeUsedForBestFit > 0
                    ? text.cachedTextGenerator.fontSizeUsedForBestFit / text.pixelsPerUnit : text.fontSize;
                label.renderedFontSize = generatedSize * surface.InverseTransformVector(target.TransformVector(Vector3.up)).magnitude * scale;
                if (control != null)
                {
                    label.control = control.name;
                    if (control is DialogMenuButton menu && menu.ActionGroup != null)
                    {
                        label.sharedAction = true;
                        if (!actionGroups.TryGetValue(menu.ActionGroup, out label.actionGroupId))
                        {
                            label.actionGroupId = actionGroups.Count + 1;
                            actionGroups.Add(menu.ActionGroup, label.actionGroupId);
                        }
                    }
                    label.controlId = control.GetInstanceID();
                    label.group = control.transform.parent != null ? control.transform.parent.GetInstanceID() : 0;
                    Bounds((RectTransform)control.transform, out label.controlLeft, out label.controlWidth,
                        out label.controlTop, out label.controlHeight);
                    for (var node = control.transform.parent; node != null && node != scope; node = node.parent)
                        if (node.TryGetComponent<ScrollRect>(out var scroller) && scroller.horizontal && !scroller.vertical)
                        { label.horizontalScroll = true; break; }
                    label.role = control.TryGetComponent<DialogSwitch>(out _) ? "switch" :
                        !(control is Button) ? "field" : control.transform.Find("Disclosure") != null ? "disclosure" : "control";
                    label.compact = label.controlWidth < 220;
                }
                else
                {
                    label.role = text == heading ? "heading" : text.name.StartsWith("Section ", StringComparison.Ordinal) ? "section" : "label";
                    if (text == heading) MeasureGlyphs(text, label);
                    var scroll = text.GetComponentInParent<ScrollRect>();
                    var reading = text.GetComponentInParent<DialogReadingArea>();
                    label.reading = reading != null ||
                        (scroll != null && scroll.content != null && target.IsChildOf(scroll.content) &&
                        (sheet == null || scroll.content != sheet.Content));
                    if (reading != null && reading.transform == parent && parent.parent == surface && !text.supportRichText)
                    {
                        label.plainReadingViewport = true;
                        Bounds((RectTransform)parent, out _, out _, out label.viewportTop, out label.viewportHeight);
                        label.readingOverflows = scroll != null && scroll.isActiveAndEnabled && scroll.content == target;
                        MeasureGlyphs(text, label);
                    }
                    // An inset reading card inside a scroll view has its own text column.
                    if (label.reading && scroll != null && scroll.content != null)
                        for (var ancestor = target.parent; ancestor != null && ancestor != scroll.content && ancestor != surface; ancestor = ancestor.parent)
                        {
                            if (!ancestor.TryGetComponent<Image>(out var background) || !background.isActiveAndEnabled ||
                                background.color.a < .5f || ancestor.GetComponent<Mask>() != null) continue;
                            label.card = ancestor.GetInstanceID().ToString();
                            break;
                        }
                }
                result.Add(label);
            }
            var reader = result.Find(label => label.plainReadingViewport);
            if (reader != null)
            {
                foreach (var graphic in surface.GetComponentsInChildren<Graphic>())
                {
                    if (graphic is Text || !graphic.isActiveAndEnabled || graphic.color.a < .05f || graphic.transform == surface ||
                        graphic.GetComponentInParent<Selectable>() != null || graphic.GetComponent<DialogReadingArea>() != null) continue;
                    Bounds(graphic.rectTransform, out _, out float w, out _, out float h);
                    if (w < 16 || h < 16) continue; // Ignore rules and hairline decoration.
                    reader.readingArt = true;
                    break;
                }
            }
            return result.ToArray();
        }
    }
}

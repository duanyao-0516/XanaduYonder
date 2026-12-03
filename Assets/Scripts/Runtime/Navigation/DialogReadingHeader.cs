using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // A reading sheet exposes this shortcut only while part of its content is below the viewport.
    [ExecuteAlways]
    internal sealed class DialogReadingHeader : MonoBehaviour
    {
        private const float HitSize = 44, DiscSize = 24, GlyphSize = 17;
        private Text title;
        private RectTransform panel, column, boundary, target, disc, icon;
        private DialogSheetLayout sheet;
        private DialogReadingArea reader;
        private float originalTitleWidth, reservedTitleWidth;
        private DialogOutsideTap outside;

        internal static void Attach(RectTransform panel, Text body = null, Text title = null)
        {
            var heading = title != null ? title : panel.GetComponentInChildren<Text>();
            var header = heading.gameObject.AddComponent<DialogReadingHeader>();
            header.title = heading;
            header.panel = panel;
            header.column = body == null ? null : body.rectTransform;
            header.reader = body == null ? null : body.GetComponentInParent<DialogReadingArea>();
            header.sheet = panel.GetComponentInParent<DialogSheetLayout>();
            header.outside = panel.GetComponentInParent<DialogOutsideTap>();
            var canvas = panel.GetComponentInParent<Canvas>();
            if (canvas != null) header.boundary = (RectTransform)canvas.rootCanvas.transform;
            var hit = UiFactory.Panel(heading.transform, "关闭玩法说明", 0, 0, HitSize, HitSize, Color.clear, false);
            var button = (DialogMenuButton)DialogUi.MenuButton(hit, () => header.outside.Dismiss());
            button.ReaderName = "关闭玩法说明";
            button.SkipInitialFocus = true;
            header.target = hit.rectTransform;
            header.target.pivot = new Vector2(.5f, .5f);
            var surface = UiFactory.CirclePanel(hit.transform, "Reading close disc", 0, 0, DiscSize, DialogUi.Secondary);
            surface.raycastTarget = false;
            header.disc = surface.rectTransform;
            UiFactory.Center(header.disc);
            button.targetGraphic = surface;
            header.icon = UiFactory.Rect(surface.transform, "Reading close icon", 0, 0, GlyphSize, GlyphSize);
            UiFactory.Center(header.icon);
            var symbol = header.icon.gameObject.AddComponent<UiIconGraphic>();
            symbol.Kind = UiIconKind.Close;
            symbol.color = DialogUi.NoteInk;
            symbol.raycastTarget = false;
            header.Refresh();
        }

        private void OnEnable() => Canvas.willRenderCanvases += Refresh;
        private void OnDisable() => Canvas.willRenderCanvases -= Refresh;

        private void Refresh()
        {
            if (target == null || boundary == null || sheet == null) return;
            bool overflow = sheet.CanScroll || (reader != null && reader.CanScroll);
            if (target.gameObject.activeSelf != overflow) target.gameObject.SetActive(overflow);
            var row = title.rectTransform;
            if (!overflow)
            {
                RestoreTitleWidth(row);
                return;
            }
            float dp = DialogTypography.Unit(boundary, row, Vector3.right);
            if (dp <= .0001f) return;
            // Use the rendered column, including typography padding and supersampled label transforms.
            float right;
            if (column != null)
                right = row.InverseTransformPoint(column.TransformPoint(new Vector3(column.rect.xMax, 0))).x;
            else
            {
                float left = panel.InverseTransformPoint(row.TransformPoint(new Vector3(row.rect.xMin, 0))).x;
                right = row.InverseTransformPoint(panel.TransformPoint(new Vector3(panel.rect.center.x * 2 - left, 0))).x;
            }
            float available = right - row.rect.xMin - (DiscSize + 8) / dp;
            if (available > 0 && title.preferredWidth > available)
            {
                if (!Mathf.Approximately(row.rect.width, reservedTitleWidth)) originalTitleWidth = row.rect.width;
                float width = Mathf.Min(originalTitleWidth, available);
                if (!Mathf.Approximately(row.rect.width, width)) row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                reservedTitleWidth = width;
            }
            else RestoreTitleWidth(row);
            var center = new Vector3(right - DiscSize * .5f / dp, row.rect.center.y);
            if (target.localPosition != center) target.localPosition = center;
            Size(target, HitSize / dp);
            Size(disc, DiscSize / dp);
            Size(icon, GlyphSize / dp);
        }

        private void RestoreTitleWidth(RectTransform row)
        {
            if (reservedTitleWidth <= 0) return;
            if (Mathf.Approximately(row.rect.width, reservedTitleWidth))
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, originalTitleWidth);
            reservedTitleWidth = 0;
        }

        private static void Size(RectTransform rect, float size)
        {
            var dimensions = new Vector2(size, size);
            if (rect.sizeDelta != dimensions) rect.sizeDelta = dimensions;
        }
    }
}

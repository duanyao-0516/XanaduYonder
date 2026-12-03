using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // Measure again when the text, font or available width changes, including after orientation changes.
    [ExecuteAlways]
    internal sealed class DialogReadingArea : MonoBehaviour
    {
        private RectTransform viewport;
        private Text label, heading;
        private ScrollRect scroll;
        private RectMask2D mask;
        private Image hitArea;
        private float height, maximumHeight, savedPosition = 1;
        internal bool CanScroll => scroll != null && scroll.isActiveAndEnabled;
        internal float ReadingPosition => scroll != null && scroll.enabled ? Mathf.Clamp01(scroll.verticalNormalizedPosition) : savedPosition;
        private bool measuring, queued, centeredWhenShort;

        internal void Initialize(RectTransform frame, Text body, float maximumHeight, bool fitHeight, Text heading = null)
        {
            viewport = frame;
            label = body;
            this.heading = heading;
            this.maximumHeight = maximumHeight;
            centeredWhenShort = fitHeight;
            // A compact message card places its footer just below this viewport. Later changes
            // to the message must scroll within this space to keep its actions reachable.
            height = fitHeight ? Mathf.Min(maximumHeight, Mathf.Ceil(body.preferredHeight)) : maximumHeight;
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            label.RegisterDirtyLayoutCallback(Queue);
            Measure();
        }

        internal void FitCard(DialogActionGroup actions, float gap, float bottomPadding, float? bodyLimit = null, float? readingPosition = null)
        {
            if (bodyLimit.HasValue) maximumHeight = bodyLimit.Value;
            bool firstLayout = true;
            var panel = (RectTransform)viewport.parent;
            float panelLimit = panel.rect.height;
            float bodyTop = -viewport.anchoredPosition.y;
            void Layout()
            {
                if (readingPosition.HasValue) savedPosition = firstLayout ? readingPosition.Value : ReadingPosition;
                firstLayout = false;
                float actionHeight = actions.FitCaptions(0);
                float available = Mathf.Max(1, panelLimit - bodyTop - gap - actionHeight - bottomPadding);
                height = Mathf.Min(maximumHeight, available, Mathf.Ceil(label.preferredHeight));
                viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                Measure();
                if (readingPosition.HasValue && scroll != null && scroll.enabled)
                {
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = savedPosition;
                }
                float bottom = actions.Layout(bodyTop + height + gap);
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bottom + bottomPadding);
            }

            var typography = panel.GetComponentInParent<DialogTypography>();
            if (typography != null) typography.FitContent(Layout);
            else Layout();
        }
        private void OnEnable() { if (label != null) { label.RegisterDirtyLayoutCallback(Queue); Queue(); } }
        private void OnDisable()
        {
            if (label != null) label.UnregisterDirtyLayoutCallback(Queue);
            Canvas.preWillRenderCanvases -= Measure;
            queued = false;
        }
        private void OnRectTransformDimensionsChange() { Queue(); }
        private void Queue()
        {
            if (label == null || !isActiveAndEnabled || queued || measuring) return;
            queued = true;
            Canvas.preWillRenderCanvases += Measure;
        }

        private void Measure()
        {
            Canvas.preWillRenderCanvases -= Measure;
            queued = false;
            if (label == null || !isActiveAndEnabled) return;
            measuring = true;
            try
            {
                float measured = Mathf.Ceil(label.preferredHeight);
                bool overflow = measured > height + .01f;
                var rect = label.rectTransform;
                float contentHeight = Mathf.Max(height, measured);
                if (Mathf.Abs(rect.rect.height - contentHeight) > .01f)
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
                var alignment = overflow ? TextAnchor.UpperLeft :
                    centeredWhenShort && GetComponentInParent<DialogSheetLayout>() == null && label.text.IndexOf('\n') < 0 && label.preferredWidth <= rect.rect.width ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                if (label.alignment != alignment) label.alignment = alignment;
                if (heading != null)
                {
                    var titleAlignment = alignment == TextAnchor.MiddleCenter ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                    if (heading.alignment != titleAlignment) heading.alignment = titleAlignment;
                }
                if (overflow && scroll == null)
                {
                    hitArea = gameObject.AddComponent<Image>();
                    hitArea.color = Color.clear;
                    mask = gameObject.AddComponent<RectMask2D>();
                    scroll = gameObject.AddComponent<ScrollRect>();
                    scroll.viewport = viewport;
                    scroll.content = rect;
                    scroll.horizontal = false;
                    scroll.movementType = ScrollRect.MovementType.Clamped;
                    scroll.scrollSensitivity = label.fontSize;
                }
                if (scroll != null)
                {
                    scroll.enabled = overflow;
                    mask.enabled = overflow;
                    hitArea.raycastTarget = overflow;
                    if (!overflow) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0);
                }
            }
            finally { measuring = false; }
        }
    }
}

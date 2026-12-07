using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime.Idiom
{
    // Fixed row heights let the transcript retain tens of thousands of IDs while
    // only the viewport's rows own GameObjects. Notebook uses the same viewport.
    internal sealed class IdiomVirtualList
    {
        internal sealed class Row
        {
            public RectTransform Root;
            public Button Button;
            public Text Word, Pinyin, Note, Actor;
            public IdiomTapGuard Guard, RemoveGuard;
            public CanvasGroup Appearance;
            public int Index = -1;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly RectTransform content;
        private readonly ScrollRect scroll;
        private readonly Action<Row, int> bind;
        private readonly Action<int> clicked;
        private float rowHeight, expandedHeight;
        private int expandedIndex = -1;
        public RectTransform Content => content;
        private float ContentHeight => count * rowHeight + expandedHeight;
        private float RowTop(int index) => index * rowHeight + (expandedIndex >= 0 && index > expandedIndex ? expandedHeight : 0);

        public void ExpandRow(int index, float extraHeight)
        {
            expandedIndex = index;
            expandedHeight = index >= 0 ? Mathf.Max(0, extraHeight) : 0;
            revision++;
            ResizeContent();
            ApplyOffset(Offset);
        }

        private int FirstVisibleRow()
        {
            var offset = Offset;
            if (expandedIndex >= 0 && offset >= (expandedIndex + 1) * rowHeight)
                offset = Mathf.Max(expandedIndex * rowHeight, offset - expandedHeight);
            return Mathf.FloorToInt(offset / rowHeight);
        }
        private bool viewportTransition, viewportFollow;
        private float viewportAnchor;
        private readonly IdiomListGesture gesture;
        private int count, revision, renderedRevision = -1, renderedStart = -1;
        private float lastWidth, lastHeight;
        private int appearingIndex = -1;
        private float appearedAt;
        public RectTransform Viewport { get; private set; }
        public bool NearBottom => count == 0 || MaximumOffset - Offset < 90;
        public float Offset => Mathf.Clamp(content.anchoredPosition.y, 0, MaximumOffset);
        private float MaximumOffset => Mathf.Max(0, ContentHeight - Viewport.rect.height);

        public IdiomVirtualList(Transform parent, string name, float height, Action<Row, int> binder, Action<int> onClick)
        {
            RectTransform viewport, body;
            scroll = IdiomUi.Scroll(parent, name, out viewport, out body);
            Viewport = viewport; content = body;
            rowHeight = height; bind = binder; clicked = onClick;
            gesture = viewport.gameObject.AddComponent<IdiomListGesture>();
            gesture.Changed = () =>
            {
                if (!viewportTransition) return;
                viewportFollow = false; viewportAnchor = content.anchoredPosition.y;
            };
            scroll.onValueChanged.AddListener(_ => Render());
        }

        public void SetCount(int value, bool bottom)
        {
            count = value; revision++;
            ResizeContent();
            if (bottom) GoBottom(); else ApplyOffset(Offset);
            Render();
        }

        public void SetOffset(float offset)
        {
            if (viewportTransition) { viewportFollow = false; viewportAnchor = offset; }
            ApplyOffset(offset);
        }

        private void ApplyOffset(float offset)
        {
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, MaximumOffset));
            renderedStart = -1;
            Render();
        }

        public void GoBottom()
        {
            if (viewportTransition) viewportFollow = true;
            ApplyOffset(MaximumOffset);
        }

        public void BeginViewportTransition()
        {
            if (viewportTransition) return;
            viewportFollow = NearBottom;
            viewportAnchor = content.anchoredPosition.y;
            viewportTransition = true;
        }

        public void EndViewportTransition() { Tick(); viewportTransition = false; }

        public void SetRowHeight(float height)
        {
            height = Mathf.Max(1, height);
            if (Mathf.Abs(rowHeight - height) < .1f) return;
            var follow = viewportTransition ? viewportFollow : NearBottom;
            var offset = viewportTransition ? viewportAnchor : content.anchoredPosition.y;
            var anchor = Mathf.Floor(offset / rowHeight) * height + Mathf.Min(offset % rowHeight, height - 1);
            rowHeight = height; revision++;
            if (viewportTransition) viewportAnchor = anchor;
            ResizeContent();
            ApplyOffset(follow ? MaximumOffset : anchor);
        }

        public void BeginAppearance(int index)
        {
            appearingIndex = index; appearedAt = Time.unscaledTime;
            UpdateAppearance();
        }

        public void FinishAppearance()
        {
            appearingIndex = -1; UpdateAppearance();
        }

        private void UpdateAppearance()
        {
            var progress = Mathf.Clamp01((Time.unscaledTime - appearedAt) / .18f);
            foreach (var row in rows) row.Appearance.alpha = row.Index == appearingIndex ? progress : 1;
            if (progress >= 1) appearingIndex = -1;
        }

        public void Tick()
        {
            if (viewportTransition && gesture.IsDragging)
            {
                viewportFollow = false; viewportAnchor = content.anchoredPosition.y;
            }
            if (Mathf.Abs(lastWidth - Viewport.rect.width) > .1f || Mathf.Abs(lastHeight - Viewport.rect.height) > .1f)
            {
                var follow = viewportTransition ? viewportFollow :
                    lastHeight > 0 && ContentHeight - lastHeight - content.anchoredPosition.y < 90;
                var anchor = viewportTransition ? viewportAnchor : content.anchoredPosition.y;
                lastWidth = Viewport.rect.width; lastHeight = Viewport.rect.height;
                ResizeContent(); revision++;
                ApplyOffset(follow ? MaximumOffset : anchor);
            }
            Render();
            UpdateAppearance();
        }

        private void ResizeContent()
        {
            content.sizeDelta = new Vector2(Viewport.rect.width, Mathf.Max(Viewport.rect.height, ContentHeight));
        }

        private Row CreateRow()
        {
            var row = new Row();
            row.Root = UiFactory.Rect(content, "Reused idiom row", 0, 0, Viewport.rect.width, rowHeight);
            row.Appearance = row.Root.gameObject.AddComponent<CanvasGroup>();
            row.Button = IdiomUi.Button(row.Root, "", 0, 22, 470, 116, () =>
            {
                if (row.Guard.CanClick && row.Index >= 0 && row.Index < count) clicked(row.Index);
            });
            row.Guard = row.Button.gameObject.AddComponent<IdiomTapGuard>();
            row.Actor = IdiomUi.Label(row.Root, "", 8, 0, 150, 24, 17, UiFactory.Muted);
            row.Word = IdiomUi.Label(row.Button.transform, "", 20, 7, 430, 58, 36, UiFactory.Ink, bold: true);
            row.Pinyin = IdiomUi.Label(row.Button.transform, "", 20, 65, 430, 37, 21, UiFactory.Accent);
            row.Pinyin.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.Note = IdiomUi.Label(row.Button.transform, "", 20, 85, 430, 35, 19, UiFactory.Muted);
            row.Note.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.Note.verticalOverflow = VerticalWrapMode.Truncate;
            rows.Add(row);
            return row;
        }

        private void Render()
        {
            if (!Viewport.gameObject.activeInHierarchy) return;
            var needed = Mathf.Min(count, Mathf.Max(1, Mathf.CeilToInt(Viewport.rect.height / rowHeight) + 3));
            while (rows.Count < needed) CreateRow();
            var start = Mathf.Max(0, FirstVisibleRow() - 1);
            if (renderedStart == start && renderedRevision == revision) return;
            renderedStart = start; renderedRevision = revision;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var index = start + i;
                var active = i < needed && index < count;
                row.Root.gameObject.SetActive(active);
                if (!active) { row.Index = -1; continue; }
                row.Index = index; row.Guard.BoundIndex = index;
                IdiomUi.Place(row.Root, 0, RowTop(index), Viewport.rect.width, rowHeight);
                bind(row, index);
            }
        }
    }
}

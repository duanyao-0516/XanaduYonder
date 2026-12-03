using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // The caller positions one group. Every action shares its typography, size and spacing.
    internal sealed class DialogActionGroup
    {
        private readonly Transform parent;
        private readonly float unitScale;
        private float left, itemWidth, height, minimumHeight, gap;
        private int columns;
        private readonly int fontSize;
        private readonly List<(RectTransform rect, Text label)> items = new List<(RectTransform, Text)>();
        private float top;
        private int visibleCount;

        internal DialogActionGroup(Transform parent, float left, float top, float width,
            float height = DialogUi.ActionHeight, float gap = 12, int columns = 1, int fontSize = 25, float unitScale = 1)
        {
            if (columns < 1 || height <= 0 || gap < 0 || width <= gap * (columns - 1))
                throw new ArgumentOutOfRangeException(nameof(width), "Action group must have space for every column.");
            this.parent = parent;
            this.left = left;
            this.top = top;
            this.height = minimumHeight = height;
            this.gap = gap;
            this.columns = columns;
            this.fontSize = fontSize;
            this.unitScale = unitScale;
            itemWidth = (width - gap * (columns - 1)) / columns;
        }

        internal float Bottom => visibleCount == 0 ? top : RowTop(visibleCount - 1) + height;

        internal Button Add(string title, Action action, bool primary = false, bool destructive = false)
        {
            int index = items.Count;
            float x = left + index % columns * (itemWidth + gap);
            var button = (DialogMenuButton)DialogUi.ActionButton(parent, title, x, RowTop(index), itemWidth,
                height, action, primary, fontSize, destructive, unitScale);
            button.ActionGroup = this;
            items.Add(((RectTransform)button.transform, button.GetComponentInChildren<Text>(true)));
            visibleCount++;
            return button;
        }

        internal float Layout(float newTop)
        {
            return Position(newTop, false);
        }

        internal float FitCaptions(float newTop, bool visibleOnly = false)
        {
            height = minimumHeight;
            foreach (var item in items)
                if (!visibleOnly || item.rect.gameObject.activeSelf)
                    height = Mathf.Max(height, Mathf.Ceil(item.label.preferredHeight) + 12 * unitScale);
            return Position(newTop, visibleOnly);
        }

        // Reuse already-bound controls when a gameplay overlay resizes or hides optional actions.
        internal float Reflow(float left, float top, float width, float height, float gap, bool visibleOnly = false, int? columnCount = null)
        {
            if (columnCount.HasValue) columns = columnCount.Value;
            this.left = left;
            this.height = minimumHeight = height;
            this.gap = gap;
            itemWidth = (width - gap * (columns - 1)) / columns;
            return Position(top, visibleOnly);
        }

        private float Position(float newTop, bool visibleOnly)
        {
            top = newTop;
            visibleCount = 0;
            foreach (var item in items)
            {
                var rect = item.rect;
                if (visibleOnly && !rect.gameObject.activeSelf) continue;
                rect.anchoredPosition = new Vector2(left + visibleCount % columns * (itemWidth + gap), -RowTop(visibleCount));
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, itemWidth);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                var label = item.label.rectTransform;
                float inset = Mathf.Min(fontSize * .48f, itemWidth * .08f);
                label.anchoredPosition = new Vector2(inset, 0);
                label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, itemWidth - 2 * inset);
                label.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                visibleCount++;
            }
            return Bottom;
        }

        private float RowTop(int index) => top + index / columns * (height + gap);

        internal static bool Owns(Button button) => button is DialogMenuButton menu && menu.ActionGroup != null;
    }
}

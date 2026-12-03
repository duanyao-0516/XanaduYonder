using System;
using UnityEngine;

namespace XanaduYonder.Runtime
{
    // Safe-area padding belongs to the host. Both edges of visible page chrome
    // are measured from this column within the remaining design space.
    internal readonly struct GameContentColumn
    {
        public static readonly GameContentColumn Standard = new GameContentColumn(UiFactory.DesignWidth, 56);

        public readonly float PageWidth;
        public readonly float Inset;
        public float Width => PageWidth - 2 * Inset;
        public float Right => PageWidth - Inset;

        public GameContentColumn(float pageWidth, float inset)
        {
            PageWidth = pageWidth;
            Inset = inset;
        }

        public GameNavigationLayout Navigation(float top = 34, float size = 58, float gap = 12, float hitPadding = 0, float headingWidth = 0)
        {
            // Transparent touch expansion surrounds the visible navigation surface.
            return new GameNavigationLayout(PageWidth, Inset - hitPadding, top, size, gap, headingWidth);
        }
    }

    // All distances are in the owning page's layout units, measured from the top left.
    internal readonly struct GameNavigationLayout
    {
        private readonly float first, last, top, size, step, headingWidth;

        public GameNavigationLayout(float width, float inset, float top, float size, float gap, float headingWidth = 0)
        {
            first = inset;
            last = width - inset - size;
            this.top = top;
            this.size = size;
            step = size + gap;
            this.headingWidth = headingWidth;
        }

        public Rect Bounds(UiIconKind icon)
        {
            float x;
            switch (icon)
            {
                case UiIconKind.Home:
                case UiIconKind.Back: x = first; break;
                case UiIconKind.Restart: x = first + step; break;
                case UiIconKind.Notebook: x = last - 2 * step; break;
                case UiIconKind.Book: x = last - step; break;
                case UiIconKind.Settings: x = last; break;
                default: throw new ArgumentOutOfRangeException(nameof(icon), icon, "No navigation slot for this icon.");
            }
            return new Rect(x, top, size, size);
        }

        internal void Target(UiIconKind icon, float minimum, out Rect visible, out Rect touch)
        {
            visible = Bounds(icon);
            float hit = Mathf.Max(size, minimum), extra = (hit - size) * .5f;
            float pageWidth = first + last + size;
            // Use spare edge padding first so growing adjacent hit areas need not
            // displace already aligned artwork. Always contain the outer visible button.
            float pitch = Mathf.Max(step, hit + minimum / GameNavigationTarget.MinimumPoints);
            float inset = Mathf.Max(0, Mathf.Max(first - 2 * extra, first - extra - (pitch - step)));
            bool leading = icon == UiIconKind.Home || icon == UiIconKind.Back || icon == UiIconKind.Restart;
            int index = icon == UiIconKind.Notebook ? 2 : icon == UiIconKind.Book || icon == UiIconKind.Restart ? 1 : 0;
            float distance = inset + index * pitch;
            float x = leading ? distance : pageWidth - distance - hit;
            if (icon == UiIconKind.Notebook && headingWidth > 0 && x + hit - size < (pageWidth + headingWidth) * .5f)
            {
                // The two literature games have four actions and a centered heading.
                // Balance two icons on each side when the third trailing slot would cover it.
                x = inset + pitch;
                visible.x = first + step;
            }
            // The next page row sits directly below this header on several games.
            // Consume the free inset above the artwork before extending below it.
            touch = new Rect(x, Mathf.Max(0, top - (hit - size)), hit, hit);
            visible.x = Mathf.Clamp(visible.x, x, touch.xMax - size);
        }

    }
}

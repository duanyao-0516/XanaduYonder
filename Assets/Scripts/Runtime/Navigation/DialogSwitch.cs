using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal sealed class DialogSwitch : MonoBehaviour
    {
        private static readonly Color Off = DialogUi.NoteInk;
        private Image track;
        private RectTransform thumb;
        private float inset, travel, position;
        private float captionInset, captionGap;
        private Text compactCaption;
        public bool Value { get; private set; }

        internal void Initialize(float x, float y, float diameter, float width, bool initial)
        {
            track = DialogCorners.Panel(transform, "Switch track", x, y, width, diameter, Off, DialogCorners.Pill(diameter));
            travel = width - diameter;
            inset = diameter * .1f;
            thumb = UiFactory.CirclePanel(track.transform, "Thumb", inset, inset, diameter - 2 * inset, Color.white).rectTransform;
            Value = initial;
            Paint(initial ? 1 : 0);
        }

        internal void CenterCaption(Text caption, float horizontalInset, float spacing)
        {
            compactCaption = caption;
            captionInset = horizontalInset;
            captionGap = spacing;
            FitCaption();
        }

        internal void FitCaption()
        {
            if (compactCaption == null) return;
            var label = compactCaption.rectTransform;
            var rail = track.rectTransform;
            float cell = ((RectTransform)transform).rect.width;
            float available = Mathf.Max(1, cell - rail.rect.width - 2 * captionInset);
            float width = Mathf.Min(available, Mathf.Ceil(compactCaption.preferredWidth));
            float gap = Mathf.Min(captionGap, available - width);
            float left = (cell - width - gap - rail.rect.width) * .5f;
            label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            label.anchoredPosition = new Vector2(left, label.anchoredPosition.y);
            rail.anchoredPosition = new Vector2(left + width + gap, rail.anchoredPosition.y);
        }

        public void SetValueWithoutNotify(bool value)
        {
            Value = value;
            StopAllCoroutines();
            float target = value ? 1 : 0;
            if (Application.isPlaying && isActiveAndEnabled && !Mathf.Approximately(position, target))
                StartCoroutine(Slide(target));
            else Paint(target);
        }

        private IEnumerator Slide(float target)
        {
            while (!Mathf.Approximately(position, target))
            {
                Paint(Mathf.MoveTowards(position, target, Time.unscaledDeltaTime / .14f));
                yield return null;
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (thumb != null) Paint(Value ? 1 : 0);
        }

        private void Paint(float progress)
        {
            position = progress;
            float t = Mathf.SmoothStep(0, 1, progress);
            thumb.anchoredPosition = new Vector2(inset + travel * t, -inset);
            track.color = Color.Lerp(Off, UiFactory.Accent, t);
        }
    }
}

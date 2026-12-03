using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Runtime;
using UnityEngine;

namespace XanaduYonder.EditorTools
{
    internal static class GamePageColumnChecks
    {
        // Compare visible edges in the content's own coordinates, including every
        // ancestor's centering/scale. Transparent input padding must stay outside.
        public static void Aligned(Transform leading, Transform content, Transform trailing, bool allowAspectFit = false)
        {
            if (!leading || !content || !trailing)
                throw new InvalidOperationException("A rendered page-column reference is missing.");
            Canvas.ForceUpdateCanvases();
            var body = (RectTransform)content;
            float left = HorizontalEdge((RectTransform)leading, body, false);
            float right = HorizontalEdge((RectTransform)trailing, body, true);
            float leftGutter = body.rect.xMin - left;
            float rightGutter = right - body.rect.xMax;
            bool centered = Mathf.Abs(leftGutter - rightGutter) <= .5f;
            bool fits = leftGutter >= -.5f && rightGutter >= -.5f;
            if (!centered || !fits || !allowAspectFit && Mathf.Max(leftGutter, rightGutter) > .5f)
                throw new InvalidOperationException($"{leading.name} and {trailing.name} span {left:F2}..{right:F2} " +
                    $"in {body.name}, expected {body.rect.xMin:F2}..{body.rect.xMax:F2}.");
        }

        internal static Rect[] NavigationTargets(params Button[] buttons)
        {
            Canvas.ForceUpdateCanvases();
            var canvas = buttons[0].GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            camera.Render();
            Canvas.ForceUpdateCanvases();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var window = camera.targetTexture;
            float scale = Mathf.Min(window.width, window.height) / Mathf.Min(360f, Mathf.Min(window.width, window.height));
            var results = new List<RaycastResult>();
            Button Hit(Vector2 point)
            {
                results.Clear();
                raycaster.Raycast(new PointerEventData(EventSystem.current) { position = point }, results);
                return results.Count == 0 ? null : results[0].gameObject.GetComponentInParent<Button>();
            }
            var frames = buttons.Select(button =>
            {
                var target = button.GetComponent<GameNavigationTarget>();
                if (target == null || target.Hit == null) throw new InvalidOperationException("Absent navigation target on " + button.name);
                var corners = new Vector3[4];
                target.Hit.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }).ToArray();
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                if (Mathf.Min(frame.width, frame.height) / scale < 47.98f || frame.xMin < -.1f ||
                    frame.yMin < -.1f || frame.xMax > window.width + .1f || frame.yMax > window.height + .1f)
                    throw new InvalidOperationException($"{buttons[i].name} hit {frame} is undersized or outside {window.width}x{window.height}.");
                foreach (var x in new[] { frame.xMin + .4f, frame.xMax - .4f })
                    foreach (var y in new[] { frame.yMin + .4f, frame.yMax - .4f })
                    {
                        var actual = Hit(new Vector2(x, y));
                        if (actual != buttons[i]) throw new InvalidOperationException($"{buttons[i].name} corner ({x},{y}) hit {(results.Count > 0 ? results[0].gameObject.name : "(empty)")}, owner {actual?.name}.");
                    }
                for (int j = i + 1; j < frames.Length; j++)
                {
                    var adjacent = frames[j];
                    if (frame.Overlaps(adjacent)) throw new InvalidOperationException($"{buttons[i].name} and {buttons[j].name} overlap.");
                    if (adjacent.xMin <= frame.xMax || adjacent.xMin - frame.xMax > 4 * scale) continue;
                    var seam = Hit(new Vector2((adjacent.xMin + frame.xMax) / 2, frame.center.y));
                    if (seam == buttons[i] || seam == buttons[j]) throw new InvalidOperationException("Adjacent navigation targets share a seam.");
                }
            }
            return frames;
        }

        private static float HorizontalEdge(RectTransform edge, RectTransform space, bool trailing)
        {
            var point = new Vector3(trailing ? edge.rect.xMax : edge.rect.xMin, edge.rect.center.y);
            return space.InverseTransformPoint(edge.TransformPoint(point)).x;
        }
    }
}

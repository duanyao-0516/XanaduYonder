using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Runtime;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    internal static class DialogScoreSheetChecks
    {
        // Use the same canvas before and after the terminal panel opens in a short Android window.
        internal static Action StartInShortWindow(RectTransform page)
        {
            var canvas = (RectTransform)page.GetComponentInParent<Canvas>().rootCanvas.transform;
            var original = canvas.sizeDelta;
            canvas.sizeDelta = new Vector2(original.x, 480);
            Canvas.ForceUpdateCanvases();
            return () => { canvas.sizeDelta = original; Canvas.ForceUpdateCanvases(); };
        }

        internal static string ExpandWithSaveError(RectTransform overlay, Action expand, Func<string> frozenState, string error)
        {
            var layout = overlay.GetComponentInChildren<DialogSheetLayout>();
            var canvas = (RectTransform)overlay.GetComponentInParent<Canvas>().rootCanvas.transform;
            float shortBefore = Mathf.Min(canvas.rect.width, canvas.rect.height);
            var snapshot = frozenState();
            var rows = layout.Content.GetComponentsInChildren<DialogMetricRow>();
            var values = rows.Select(row => row.Value.text).ToArray();
            var focused = layout.Content.GetComponentsInChildren<Button>().Single(b => b.name == "重试保存");
            DialogMenuButton.SelectByKeyboard(focused, EventSystem.current);
            layout.Reveal((RectTransform)focused.transform);
            expand();
            // The game fixtures run synchronously. Dispatch the same callback that follows a rendered resize.
            layout.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            var retry = layout.Content.GetComponentsInChildren<Button>().Single(b => b.name == "重试保存");
            var viewport = (RectTransform)layout.Content.parent;
            var focusedBox = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, (RectTransform)retry.transform);
            float shortAfter = Mathf.Min(canvas.rect.width, canvas.rect.height);
            if (shortAfter <= shortBefore || overlay.GetComponentInChildren<DialogSheetLayout>() != layout || retry != focused ||
                EventSystem.current.currentSelectedGameObject != retry.gameObject || !retry.IsInteractable() ||
                focusedBox.min.y < viewport.rect.yMin - 1 || focusedBox.max.y > viewport.rect.yMax + 1 ||
                !layout.Content.GetComponentsInChildren<Text>().Any(t => t.text.Contains(error)) ||
                !rows.SequenceEqual(layout.Content.GetComponentsInChildren<DialogMetricRow>()) ||
                !values.SequenceEqual(rows.Select(row => row.Value.text)) ||
                frozenState() != snapshot)
                throw new InvalidOperationException("Resampling an open result must retain its warning, focused retry, scores and frozen board.");
            return $"RESIZE canvas short edge {shortBefore:F0} -> {shortAfter:F0}; retained warning, focused retry, {rows.Length} score rows and frozen game.";
        }

        internal static void CheckSaveRetry(string directory, RectTransform sheet, Action save, Func<string> error,
            Action<Button> click, Action capture)
        {
            string backup = directory + "-held";
            Directory.Move(directory, backup);
            try
            {
                File.WriteAllText(directory, "blocked");
                save();
                if (string.IsNullOrEmpty(error()) || !sheet.GetComponentsInChildren<Text>().Any(t => t.text.Contains(error())))
                    throw new InvalidOperationException("The open score sheet must display the failed write.");
                capture();
            }
            finally
            {
                File.Delete(directory);
                Directory.Move(backup, directory);
            }
            var retry = sheet.GetComponentsInChildren<Button>().Single(b => b.name == "重试保存");
            click(retry);
            if (!string.IsNullOrEmpty(error()) || retry.gameObject.activeSelf || !sheet.gameObject.activeInHierarchy)
                throw new InvalidOperationException("The same score sheet must remain open after a successful retry.");
        }

        internal static string CheckRaster(RectTransform sheet, Camera camera, string path)
        {
            var source = camera.targetTexture;
            const int width = 1080;
            int height = Mathf.RoundToInt(width / camera.aspect);
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                camera.targetTexture = target;
                SettleRenderSize();
                camera.Render();
                float minimum = float.PositiveInfinity;
                foreach (var label in sheet.GetComponentsInChildren<Text>().Where(t => !string.IsNullOrEmpty(t.text)))
                {
                    var rect = label.rectTransform;
                    float pixels = Vector2.Distance(RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(Vector3.up)),
                        RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(Vector3.zero)));
                    float samples = label is DialogSampledText sampled ? sampled.RenderedPixelsPerUnit : label.pixelsPerUnit;
                    if (pixels <= 0 || samples + .01f < pixels)
                        throw new InvalidOperationException("The font atlas is magnified on the 1080-pixel target: " + label.text);
                    minimum = Mathf.Min(minimum, samples / pixels);
                }
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "RASTER {0}x{1}, minimum atlas samples per display pixel {2:F2}", width, height, minimum);
            }
            finally
            {
                camera.targetTexture = source;
                SettleRenderSize();
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void SettleRenderSize()
        {
            // The density update queues the score rows to reflow before the next canvas render.
            Canvas.ForceUpdateCanvases();
            Canvas.ForceUpdateCanvases();
        }
    }
}

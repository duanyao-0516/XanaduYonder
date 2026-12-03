using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.BoardGames;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    // Opt-in observer. Existing production-page checks own the inputs, save fixtures and camera rendering.
    [InitializeOnLoad]
    internal static class DialogScreenshotAudit
    {
        [Serializable]
        private sealed class Entry
        {
            public string suite, game, window, overlay, presentation, role, section, png;
            public int width, height, layoutAuditVersion;
            public DialogAlignmentAudit.Label[] alignmentLabels;
            public float scrimAlpha;
            public bool bottomAligned;
        }

        private static readonly string Output = Environment.GetEnvironmentVariable("XANADU_DIALOG_AUDIT");
        private static readonly string Suite = Environment.GetEnvironmentVariable("XANADU_DIALOG_SUITE") ?? "direct";
        private static readonly HashSet<Transform> Open = new HashSet<Transform>();
        private static readonly HashSet<string> Observed = new HashSet<string>(), Captured = new HashSet<string>();
        private static readonly Dictionary<Transform, string> Rendered = new Dictionary<Transform, string>();
        private static readonly Dictionary<Transform, string> SourceGames = new Dictionary<Transform, string>();
        private static readonly Dictionary<Canvas, Vector2Int> GameViewSizes = new Dictionary<Canvas, Vector2Int>();
        private static readonly FieldInfo BoardKind = typeof(BoardGamePage).GetField("game", BindingFlags.NonPublic | BindingFlags.Instance);
        private static bool capturing;
        private static Transform sectionScope;
        private static string sectionName;

        static DialogScreenshotAudit()
        {
            if (string.IsNullOrWhiteSpace(Output)) return;
            Directory.CreateDirectory(Path.Combine(Output, Suite));
            DialogFocusScope.VisibilityChanged += VisibilityChanged;
            DialogFocusScope.BeforeInput += SampleBeforeInput;
            Camera.onPostRender += AfterCamera;
            EditorApplication.update += SampleScreenCanvas;
        }

        private static void VisibilityChanged(Transform scope, bool visible)
        {
            if (visible)
            {
                if (Open.Add(scope)) SourceGames[scope] = Game(scope, scope.GetComponentInParent<Canvas>(true));
                return;
            }
            if (!Open.Remove(scope)) return;
            // Closing synchronously before a fixture renders is a coverage gap worth recording.
            if (!Rendered.Remove(scope) && scope != null && scope.transform.childCount > 0)
            {
                var entry = Describe(scope, out _);
                string key = Identity(entry);
                if (Observed.Add(key)) Write(entry);
            }
            SourceGames.Remove(scope);
        }

        private static string Game(Transform scope, Canvas canvas)
        {
            var board = scope.GetComponentInParent<BoardGamePage>(true);
            if (board != null) return BoardKind.GetValue(board).ToString();
            foreach (var element in scope.GetComponentsInParent<MonoBehaviour>(true))
            {
                if (element == null) continue;
                string type = element.GetType().Name;
                if (type.EndsWith("Page", StringComparison.Ordinal)) return type.Substring(0, type.Length - 4);
                if (type == "LobbyView") return "Lobby";
            }
            // Host-owned settings are attached beside the active page.
            if (canvas != null)
                foreach (var element in canvas.GetComponentsInChildren<MonoBehaviour>())
                {
                    if (element == null) continue;
                    string type = element.GetType().Name;
                    if (type.EndsWith("Page", StringComparison.Ordinal)) return type.Substring(0, type.Length - 4);
                }
            var parent = scope.transform.parent;
            return parent == null ? Suite : parent.name;
        }

        private static Entry Describe(Transform scope, out Text heading)
        {
            var canvas = scope.GetComponentInParent<Canvas>(true);
            var sheet = scope.GetComponentInChildren<DialogSheetLayout>(true);
            var labels = scope.GetComponentsInChildren<Text>(true);
            heading = labels.FirstOrDefault(t => t.name == "LinkMatch dialog title" && !string.IsNullOrWhiteSpace(t.text)) ??
                labels.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.text) && t.text.Any(char.IsLetter) &&
                t.GetComponentInParent<Selectable>(true) == null);
            if (heading == null) heading = labels.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.text));
            string title = heading == null ? scope.name : heading.text.Trim().Split('\n')[0];
            var shade = scope.GetComponent<Graphic>();
            // A retiring sheet moves beside its initial page on the root canvas.
            string game = sheet != null && sheet.IsRetired && SourceGames.TryGetValue(scope, out var source) ? source : Game(scope, canvas);
            var entry = new Entry { suite = Suite, game = game, window = title, overlay = scope.name,
                presentation = sheet == null ? "dialog" : "sheet", scrimAlpha = shade == null ? -1 : shade.color.a,
                section = sectionScope == scope ? sectionName : null };
            if (entry.game == "Army" && scope.name == "Army handoff opaque screen") entry.role = "同机交接";
            if (entry.game == "Sudoku" && title == "一步解题提示")
            {
                var actions = scope.GetComponentsInChildren<Button>(true);
                entry.role = title + (actions.Any(b => b.name == "直接揭晓这一格") ? " · 直接提示" :
                    actions.Any(b => b.name == "揭晓") ? " · 逻辑提示" : " · 已揭晓");
            }
            if (entry.game == "Sudoku" && title == "重新开始这一局？")
                entry.role = title + (entry.scrimAlpha > .99f ? " · 遮挡盘面" : " · 可见盘面");
            if (entry.game == "Idiom" && labels.Any(t => t.text == "加入生词本" || t.text == "我记住了"))
                entry.role = "成语释义";
            if (sheet != null && canvas != null)
            {
                var a = new Vector3[4]; var b = new Vector3[4];
                ((RectTransform)canvas.transform).GetWorldCorners(a);
                ((RectTransform)sheet.transform).GetWorldCorners(b);
                float tolerance = Mathf.Max(.01f, Vector3.Distance(a[0], a[3]) * .002f);
                entry.bottomAligned = Vector3.Distance(a[0], b[0]) <= tolerance && Vector3.Distance(a[3], b[3]) <= tolerance;
            }
            return entry;
        }

        private static string Identity(Entry e) => e.game + "/" + e.overlay + "/" + e.window + "/" + e.presentation
            + (string.IsNullOrEmpty(e.role) ? "" : "/" + e.role) + (string.IsNullOrEmpty(e.section) ? "" : "/" + e.section);
        private static string Safe(string value, int limit)
        {
            var name = new StringBuilder();
            foreach (char c in value)
            {
                if (name.Length >= limit) break;
                name.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
            }
            return name.Length == 0 ? "dialog" : name.ToString();
        }

        private static void Write(Entry e)
        {
            File.AppendAllText(Path.Combine(Output, Suite, "windows.jsonl"), JsonUtility.ToJson(e) + "\n", new UTF8Encoding(false));
        }

        // Camera pixels describe one composited frame. Assign them only to the frontmost
        // active surface on that camera, even when a paused board remains visible beneath it.
        private static Transform ForegroundScope(Camera camera)
        {
            Transform front = null;
            Graphic top = null;
            foreach (var scope in Open)
            {
                if (scope == null || !scope.gameObject.activeInHierarchy || scope.childCount == 0) continue;
                foreach (var graphic in scope.GetComponentsInChildren<Graphic>())
                {
                    if (!graphic.isActiveAndEnabled || graphic.canvas == null || graphic.depth < 0 ||
                        graphic.canvasRenderer.cull || graphic.color.a * graphic.canvasRenderer.GetInheritedAlpha() <= .01f) continue;
                    var canvas = graphic.canvas.rootCanvas;
                    if (canvas.renderMode == RenderMode.ScreenSpaceOverlay || canvas.worldCamera != camera) continue;
                    if (top != null && !(top == graphic && scope.IsChildOf(front)) && !DrawsAbove(graphic, top)) continue;
                    top = graphic;
                    front = scope;
                }
            }
            return front;
        }

        private static bool DrawsAbove(Graphic first, Graphic second)
        {
            var a = first.canvas.rootCanvas;
            var b = second.canvas.rootCanvas;
            if (a != b)
            {
                int layerA = SortingLayer.GetLayerValueFromID(a.sortingLayerID);
                int layerB = SortingLayer.GetLayerValueFromID(b.sortingLayerID);
                if (layerA != layerB) return layerA > layerB;
                if (a.sortingOrder != b.sortingOrder) return a.sortingOrder > b.sortingOrder;
                if (a.renderOrder != b.renderOrder) return a.renderOrder > b.renderOrder;
            }
            return first.depth > second.depth;
        }

        private static bool SheetInFrame(DialogSheetLayout sheet, Camera camera)
        {
            var corners = new Vector3[4];
            ((RectTransform)sheet.transform).GetWorldCorners(corners);
            float toleranceX = 1f / camera.targetTexture.width;
            float toleranceY = 1f / camera.targetTexture.height;
            foreach (var corner in corners)
            {
                var point = camera.WorldToViewportPoint(corner);
                if (point.z <= 0 || point.x < -toleranceX || point.x > 1 + toleranceX ||
                    point.y < -toleranceY || point.y > 1 + toleranceY) return false;
            }
            return true;
        }

        internal static void SetGameViewSize(Canvas canvas, Vector2Int? size)
        {
            if (size.HasValue) GameViewSizes[canvas] = size.Value;
            else GameViewSizes.Remove(canvas);
        }

        private static void AfterCamera(Camera camera)
        {
            var target = camera.targetTexture;
            if (target == null || Open.Count == 0) return;
            var scope = ForegroundScope(camera);
            if (scope == null) return;
            var canvas = scope.GetComponentInParent<Canvas>();
            if (canvas != null && GameViewSizes.TryGetValue(canvas.rootCanvas, out var sizeInGame) &&
                (target.width != sizeInGame.x || target.height != sizeInGame.y)) return;
            var sheet = scope.GetComponentInChildren<DialogSheetLayout>(true);
            if (sheet != null && (!sheet.isActiveAndEnabled || sheet.IsRetired || sheet.IsPresenting || sheet.IsDismissing)) return;
            var entry = Describe(scope, out var heading);
            if (sheet != null && (!entry.bottomAligned || entry.scrimAlpha <= .01f || !SheetInFrame(sheet, camera))) return;
            string identity = Identity(entry);
            string size = target.width + "x" + target.height;
            string key = identity + "/" + size;
            if (Rendered.TryGetValue(scope, out var last) && last == key) return;
            if (Captured.Contains(key)) { Rendered[scope] = key; return; }
            entry.width = target.width; entry.height = target.height;
            var folder = Path.Combine(Output, Suite, Safe(entry.game, 40));
            Directory.CreateDirectory(folder);
            string name = Safe(entry.overlay, 36) + "-" + Safe(entry.window, 46) + "-" + size + "-" +
                Hash128.Compute(identity).ToString().Substring(0, 8) + ".png";
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                // A newly attached world-space canvas can render one clear-only frame before its UI layer is ready.
                // Keep waiting for the first frame with drawn pixels instead of deduplicating against the blank image.
                var pixels = texture.GetRawTextureData<byte>();
                bool drawn = false;
                for (int index = 3; index < pixels.Length; index++)
                    if (pixels[index] != pixels[index % 3]) { drawn = true; break; }
                if (!drawn) return;
                Rendered[scope] = key;
                File.WriteAllBytes(Path.Combine(folder, name), texture.EncodeToPNG());
                entry.png = Safe(entry.game, 40) + "/" + name;
                entry.layoutAuditVersion = 4;
                entry.alignmentLabels = DialogAlignmentAudit.Measure(scope, heading, sheet);
                Write(entry);
                Captured.Add(key);
            }
            finally { Object.DestroyImmediate(texture); RenderTexture.active = previous; }
        }

        private static void SampleBeforeInput(Transform origin)
        {
            if (capturing || Open.Count == 0) return;
            for (var owner = origin; owner != null; owner = owner.parent)
            {
                if (!Open.Contains(owner) || !owner.gameObject.activeInHierarchy) continue;
                var sheet = owner.GetComponentInChildren<DialogSheetLayout>();
                if (sheet != null && sheet.IsPresenting) return;
                var current = Describe(owner, out _);
                if (current.scrimAlpha <= 0 || (Rendered.TryGetValue(owner, out string key) &&
                    key.StartsWith(Identity(current) + "/", StringComparison.Ordinal))) return;
                CaptureCurrent(owner);
                return;
            }
        }

        // Exercise the real UGUI raycast and dismissal clock before asking the game fixture to
        // verify its own session, progress and destination. The role is sampled before input.
        internal static void TapBackdrop(Transform scope, string destination, Func<bool> checkDestination)
        {
            var canvas = scope.GetComponentInParent<Canvas>().rootCanvas;
            if (canvas.renderMode != RenderMode.WorldSpace || canvas.worldCamera != null)
            {
                TapAgainstCanvas(scope, canvas, destination, checkDestination);
                return;
            }
            // State fixtures may normally render their world canvas on demand. Supply the same
            // orthographic projection for the real GraphicRaycaster during this transaction.
            var bounds = (RectTransform)canvas.transform;
            var holder = new GameObject("Dialog interaction camera", typeof(Camera));
            var camera = holder.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(Mathf.Max(1, Mathf.RoundToInt(bounds.rect.width)),
                Mathf.Max(1, Mathf.RoundToInt(bounds.rect.height)), 24);
            try
            {
                camera.enabled = false;
                camera.transform.rotation = bounds.rotation;
                camera.transform.position = bounds.TransformPoint(bounds.rect.center) - bounds.forward * 10;
                camera.orthographic = true;
                camera.orthographicSize = bounds.TransformVector(Vector3.up * bounds.rect.height * .5f).magnitude;
                camera.aspect = target.width / (float)target.height;
                camera.targetTexture = target;
                canvas.worldCamera = camera;
                TapAgainstCanvas(scope, canvas, destination, checkDestination);
            }
            finally
            {
                canvas.worldCamera = null;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(holder);
            }
        }

        private static void TapAgainstCanvas(Transform scope, Canvas canvas, string destination, Func<bool> checkDestination)
        {
            var events = EventSystem.current;
            DialogSheetGeometryChecks.CompleteRetiredSheets(scope);
            DialogSheetGeometryChecks.CompletePresentation(scope);
            Canvas.ForceUpdateCanvases();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (camera != null && camera.targetTexture != null) camera.Render();
            var entry = Describe(scope, out _);
            var window = scope.GetComponentInChildren<DialogBackdrop>() != null ? (RectTransform)canvas.transform : (RectTransform)scope;
            var data = new PointerEventData(events) { button = PointerEventData.InputButton.Left, pointerId = -1 };
            var hits = new List<RaycastResult>();
            bool found = false;
            foreach (var point in new[] { new Vector2(.5f,.97f), new Vector2(.03f,.97f), new Vector2(.97f,.97f),
                    new Vector2(.03f,.5f), new Vector2(.97f,.5f), new Vector2(.5f,.03f) })
            {
                data.position = RectTransformUtility.WorldToScreenPoint(camera,
                    window.TransformPoint(Rect.NormalizedToPoint(window.rect, point)));
                hits.Clear();
                if (events != null) events.RaycastAll(data, hits);
                if (hits.Count == 0) canvas.GetComponent<GraphicRaycaster>().Raycast(data, hits);
                if (hits.Count == 0) continue;
                var first = hits[0].gameObject.transform;
                if (first != scope && (first.parent != scope || first.GetComponent<DialogBackdrop>() == null)) continue;
                found = true;
                data.pointerPressRaycast = data.pointerCurrentRaycast = hits[0];
                break;
            }
            if (!found) throw new InvalidOperationException(entry.window + " has no reachable scrim.");
            var hit = data.pointerCurrentRaycast.gameObject;
            var press = ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler);
            var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            data.pointerPress = press != null ? press : click;
            if (click != scope.gameObject || data.pointerPress != click)
                throw new InvalidOperationException(entry.window + " did not receive the complete scrim gesture.");
            var sheet = scope.GetComponentInChildren<DialogSheetLayout>();
            ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(click, data, ExecuteEvents.pointerClickHandler);
            if (sheet != null && sheet.IsDismissing)
            {
                if (entry.scrimAlpha > .99f)
                {
                    sheet.AdvanceDismissal(DialogSheetLayout.TransitionDuration * .5f);
                    Canvas.ForceUpdateCanvases();
                    var backdrop = scope.GetComponentInChildren<DialogBackdrop>();
                    if (scope.GetComponent<Graphic>().color.a < 1 || backdrop != null && backdrop.color.a < 1)
                        throw new InvalidOperationException(entry.window + " exposes a private board during dismissal.");
                }
                sheet.AdvanceDismissal(DialogSheetLayout.TransitionDuration);
            }
            if (!checkDestination())
                throw new InvalidOperationException(entry.window + " backdrop did not restore " + destination);
            if (string.IsNullOrWhiteSpace(Output)) return;
            entry.section = destination;
            File.AppendAllText(Path.Combine(Output, Suite, "outside.jsonl"),
                JsonUtility.ToJson(entry) + "\n", new UTF8Encoding(false));
        }

        internal static void CaptureSection(Transform owner, string section)
        {
            if (string.IsNullOrWhiteSpace(Output) || owner == null) return;
            sectionScope = Open.FirstOrDefault(s => s != null && (owner.IsChildOf(s) || s.IsChildOf(owner)));
            if (sectionScope == null) return;
            sectionName = section;
            try { CaptureCurrent(sectionScope); }
            finally { sectionScope = null; sectionName = null; }
        }

        internal static void CaptureCurrent(Transform owner)
        {
            if (string.IsNullOrWhiteSpace(Output) || capturing || owner == null || !owner.gameObject.activeInHierarchy) return;
            DialogSheetGeometryChecks.CompletePresentation(owner);
            var parent = owner.GetComponentInParent<Canvas>();
            Canvas temporary = null;
            if (parent == null && owner.root is RectTransform bounds)
            {
                temporary = bounds.gameObject.AddComponent<Canvas>();
                temporary.renderMode = RenderMode.WorldSpace;
                parent = temporary;
            }
            if (parent == null) return;
            try
            {
                var canvas = parent.rootCanvas;
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) CaptureOverlay(canvas);
                else if (canvas.worldCamera != null && canvas.worldCamera.targetTexture != null)
                {
                    capturing = true;
                    try { Canvas.ForceUpdateCanvases(); canvas.worldCamera.Render(); }
                    finally { capturing = false; }
                }
                else CaptureCanvas(canvas, true);
            }
            finally { if (temporary != null) Object.DestroyImmediate(temporary); }
        }

        private static void SampleScreenCanvas()
        {
            if (!EditorApplication.isPlaying || capturing || Open.Count == 0) return;
            foreach (var scope in Open.ToArray())
            {
                if (scope == null || !scope.gameObject.activeInHierarchy || Rendered.ContainsKey(scope)) continue;
                var canvas = scope.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    CaptureOverlay(canvas.rootCanvas);
            }
        }

        // Overlay canvases normally bypass cameras. Synchronous fixtures can explicitly sample this state before Back.
        internal static void CaptureOverlay(Canvas canvas)
        {
            if (string.IsNullOrWhiteSpace(Output) || capturing || canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            CaptureCanvas(canvas, false);
        }

        private static void CaptureCanvas(Canvas canvas, bool worldSpace)
        {
            var bounds = (RectTransform)canvas.transform;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            var go = new GameObject("Dialog screenshot audit camera", typeof(Camera));
            var camera = go.GetComponent<Camera>(); camera.enabled = false;
            int width = Mathf.Max(1, worldSpace ? Mathf.RoundToInt(bounds.rect.width) : Screen.width);
            int height = Mathf.Max(1, worldSpace ? Mathf.RoundToInt(bounds.rect.height) : Screen.height);
            var target = RenderTexture.GetTemporary(width, height, 24);
            capturing = true;
            try
            {
                camera.targetTexture = target; camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = UiFactory.Paper;
                if (worldSpace)
                {
                    camera.transform.rotation = bounds.rotation;
                    camera.transform.position = bounds.TransformPoint(bounds.rect.center) - bounds.forward * 10f;
                    camera.orthographic = true;
                    camera.orthographicSize = bounds.TransformVector(Vector3.up * bounds.rect.height * .5f).magnitude;
                    camera.aspect = (float)width / height;
                }
                else { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.planeDistance = 1; }
                canvas.worldCamera = camera;
                Canvas.ForceUpdateCanvases(); camera.Render();
            }
            finally
            {
                canvas.renderMode = previousMode; canvas.worldCamera = previousCamera; canvas.planeDistance = previousDistance;
                camera.targetTexture = null; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(go);
                Canvas.ForceUpdateCanvases(); capturing = false;
            }
        }
    }
}

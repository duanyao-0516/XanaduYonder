using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace XanaduYonder.Runtime
{
    // The painted button stays on the game's content column. Touch and accessibility
    // share a larger rectangle, including when a narrow window changes the slot pitch.
    [ExecuteAlways]
    internal sealed class GameNavigationTarget : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerDownHandler
    {
        internal const float MinimumPoints = 48;
        internal RectTransform Hit { get; private set; }
        internal float BottomInset => -surface.anchoredPosition.y - Hit.anchoredPosition.y + Hit.rect.height;
        private RectTransform surface, boundary;
        private Canvas rootCanvas;
        private Outline focusOutline;
        private bool keyboardFocus;
        private GameNavigationLayout layout;
        private UiIconKind kind;

        private void OnCanvasHierarchyChanged() => boundary = null;

        internal static void Bind(Button button, UiIconKind kind, GameNavigationLayout layout, RectTransform hit = null)
        {
            var target = Create(button, Name(kind), hit);
            MenuAccessibility.AttachToolbar(button.transform.parent.gameObject);
            target.kind = kind;
            target.SetLayout(layout);
        }

        internal void SetLayout(GameNavigationLayout updated)
        {
            layout = updated;
            Refresh();
        }

        // Text navigation over a fixed original stage already owns a free rectangle.
        // Keep its painted geometry and expand only inside the supplied safe bounds.
        internal static void BindMenuAction(Button button, string label, Rect safe)
        {
            var target = Create(button, label, null);
            target.safe = safe;
            var position = target.surface.anchoredPosition;
            target.fixedSurface = new Rect(new Vector2(position.x, -position.y), target.surface.rect.size);
            MenuAccessibility.Attach(button.transform.parent.gameObject);
            target.Refresh();
        }

        private Rect safe, fixedSurface;
        private static GameNavigationTarget Create(Button button, string label, RectTransform hit)
        {
            if (button.TryGetComponent<GameNavigationTarget>(out var existing)) return existing;
            var target = button.gameObject.AddComponent<GameNavigationTarget>();
            target.surface = (RectTransform)button.transform;
            target.Hit = hit != null ? hit : UiFactory.Panel(button.transform, "Navigation hit area", 0, 0, 1, 1, Color.clear, false).rectTransform;
            target.Hit.GetComponent<Graphic>().raycastTarget = true;
            MenuAccessibilityDetails.Set(button, label, "", false);
            return target;
        }

        private static string Name(UiIconKind kind)
        {
            switch (kind)
            {
                case UiIconKind.Home: return "返回大厅";
                case UiIconKind.Back: return "返回";
                case UiIconKind.Book: return "玩法说明";
                case UiIconKind.Notebook: return "打开收藏本";
                case UiIconKind.Restart: return "重新开始";
                default: return "设置";
            }
        }

        private void OnEnable() => Canvas.preWillRenderCanvases += Refresh;
        private void OnDisable()
        {
            Canvas.preWillRenderCanvases -= Refresh;
            if (focusOutline != null) focusOutline.enabled = false;
        }

        public void OnSelect(BaseEventData data)
        {
            if (data is AxisEventData) keyboardFocus = true;
            if (!keyboardFocus || Hit == null) return;
            if (focusOutline == null)
            {
                focusOutline = GetComponent<Button>().targetGraphic.gameObject.AddComponent<Outline>();
                focusOutline.effectColor = UiFactory.Ink;
            }
            float stroke = Mathf.Max(1, Hit.rect.height * 2 / MinimumPoints);
            focusOutline.effectDistance = new Vector2(stroke, stroke);
            focusOutline.enabled = true;
        }

        public void OnDeselect(BaseEventData data)
        {
            if (focusOutline != null) focusOutline.enabled = false;
        }

        public void OnPointerDown(PointerEventData data)
        {
            keyboardFocus = false;
            if (focusOutline != null) focusOutline.enabled = false;
        }

        private void Refresh()
        {
            if (Hit == null) return;
            if (boundary == null)
            {
                var canvas = GetComponentInParent<Canvas>(true);
                if (canvas == null) return;
                rootCanvas = canvas.rootCanvas;
                boundary = (RectTransform)rootCanvas.transform;
            }
            float edge = Mathf.Min(boundary.rect.width, boundary.rect.height);
            if (edge <= 0) return;
            float localScale = boundary.InverseTransformVector(surface.TransformVector(Vector3.right)).magnitude;
            if (localScale < .0001f) return;
            float minimum = MinimumPoints * edge / (WindowShortSidePoints(edge) * localScale);
            Rect visible, touch;
            if (safe.width > 0)
            {
                visible = fixedSurface;
                var size = Vector2.Min(safe.size, Vector2.Max(visible.size, new Vector2(minimum, minimum)));
                float x = Mathf.Clamp(visible.center.x - size.x / 2, safe.xMin, safe.xMax - size.x);
                float y = Mathf.Clamp(visible.center.y - size.y / 2, safe.yMin, safe.yMax - size.y);
                touch = new Rect(new Vector2(x, y), size);
            }
            else layout.Target(kind, minimum, out visible, out touch);
            var position = new Vector2(visible.x, -visible.y);
            if (surface.anchoredPosition != position) surface.anchoredPosition = position;
            var offset = new Vector2(touch.x - visible.x, visible.y - touch.y);
            if (Hit.anchoredPosition != offset) Hit.anchoredPosition = offset;
            if (Hit.sizeDelta != touch.size) Hit.sizeDelta = touch.size;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int measuredWidth, measuredHeight;
        private static float density, nextDensityCheck;
        private void OnApplicationFocus(bool focused) { if (focused) nextDensityCheck = 0; }
#endif
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern float XanaduWindowShortSidePoints();
        private static int measureFrame = -1;
        private static float viewPoints;
#endif
        private float WindowShortSidePoints(float canvasEdge)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Time.realtimeSinceStartup >= nextDensityCheck || Screen.width != measuredWidth || Screen.height != measuredHeight)
            {
                // Android can change display size (logical density) without recreating
                // the Activity or changing the rendering resolution. Read once per second across all pages.
                nextDensityCheck = Time.realtimeSinceStartup + 1;
                measuredWidth = Screen.width;
                measuredHeight = Screen.height;
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                using (var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics"))
                    density = metrics.Get<float>("density");
            }
            if (density > 0) return Mathf.Min(Screen.width, Screen.height) / density;
#elif UNITY_IOS && !UNITY_EDITOR
            if (measureFrame != Time.frameCount)
            {
                measureFrame = Time.frameCount;
                viewPoints = XanaduWindowShortSidePoints();
            }
            if (viewPoints > 0) return viewPoints;
#endif
#if UNITY_EDITOR
            // World-space QA cameras render at the logical viewport size in their target.
            var rendered = rootCanvas.worldCamera != null ? rootCanvas.worldCamera.targetTexture : null;
            if (rendered != null) return Mathf.Min(360, Mathf.Min(rendered.width, rendered.height));
#endif
            return Mathf.Min(360, canvasEdge);
        }
    }
}

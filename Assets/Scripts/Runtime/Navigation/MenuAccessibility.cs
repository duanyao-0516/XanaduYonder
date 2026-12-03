using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // Only the foreground menu publishes a native hierarchy. Gameplay input remains owned by its page.
    internal sealed class MenuAccessibility : MonoBehaviour
    {
        private static readonly List<MenuAccessibility> open = new List<MenuAccessibility>();
        private static readonly Regex Markup = new Regex(@"</?(?:color|size|b|i|material)(?:=[^>]*)?>", RegexOptions.IgnoreCase);
        private readonly List<RectTransform> elements = new List<RectTransform>();
        private readonly List<Component> readable = new List<Component>();
        private readonly List<Component> previous = new List<Component>();
        private readonly List<AccessibilityNode> nodes = new List<AccessibilityNode>();
        private readonly Vector3[] corners = new Vector3[4];
        private AccessibilityHierarchy hierarchy;
        private Component focused;
        private Selectable pendingFocus;
        private Selectable coveredToolbarControl;
        private bool restoreToolbarControl;
        private float nextRefresh;
        private bool toolbarOnly;
        private bool IsCurrent => open.Count > 0 && open[open.Count - 1] == this;

        internal static void Attach(GameObject owner)
        {
            if (!owner.TryGetComponent<MenuAccessibility>(out _)) owner.AddComponent<MenuAccessibility>();
        }

        internal static void AttachToolbar(GameObject owner)
        {
            if (owner.GetComponentInParent<MenuAccessibility>() != null) return;
            owner.AddComponent<MenuAccessibility>().toolbarOnly = true;
        }

        private void OnEnable()
        {
            // Background controls can rebuild while an overlay is still visible.
            int index = GetComponent<DialogFocusScope>() == null
                ? open.FindIndex(item => item.GetComponent<DialogFocusScope>() != null) : -1;
            if (index < 0 && open.Count > 0)
            {
                var covered = open[open.Count - 1];
                var events = EventSystem.current;
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (covered.toolbarOnly && selected != null && selected.transform.IsChildOf(covered.transform))
                    covered.coveredToolbarControl = selected.GetComponent<Selectable>();
                if (covered.hierarchy != null && AssistiveSupport.activeHierarchy == covered.hierarchy) AssistiveSupport.activeHierarchy = null;
            }
            if (index < 0) open.Add(this);
            else open.Insert(index, this);
            nextRefresh = 0;
        }

        private void OnDisable()
        {
            bool wasCurrent = IsCurrent;
            open.Remove(this);
            if (wasCurrent && hierarchy != null && AssistiveSupport.activeHierarchy == hierarchy)
                AssistiveSupport.activeHierarchy = null;
            previous.Clear();
            nodes.Clear();
            hierarchy = null;
            pendingFocus = null;
            coveredToolbarControl = null;
            restoreToolbarControl = false;
            if (wasCurrent && open.Count > 0)
            {
                var revealed = open[open.Count - 1];
                revealed.restoreToolbarControl = revealed.coveredToolbarControl != null;
                revealed.nextRefresh = 0;
            }
        }

        private void LateUpdate()
        {
            if (!IsCurrent) return;
            RestoreToolbarControl();
            if (toolbarOnly && Input.GetKeyDown(KeyCode.Tab)) MoveToolbarFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .2f;
            if (AssistiveSupport.isScreenReaderEnabled) Refresh();
        }

        // The shared settings sheet blocks the complete game subtree. Wait until
        // CanvasGroup changes reach its Selectables before returning keyboard focus.
        internal void RestoreToolbarControl()
        {
            if (!restoreToolbarControl) return;
            var control = coveredToolbarControl;
            var events = EventSystem.current;
            if (events != null && (events.alreadySelecting || DialogSheetLayout.BlocksNavigation)) return;
            if (control != null && control.isActiveAndEnabled && control.interactable && events != null)
            {
                var selected = events.currentSelectedGameObject;
                if (selected == null || !selected.activeInHierarchy)
                {
                    // A CanvasGroup can release before UGUI updates the cached
                    // IsInteractable value on its nested toolbar buttons.
                    if (!control.IsInteractable()) return;
                    events.SetSelectedGameObject(control.gameObject);
                }
                else if (selected.GetComponentInParent<DialogFocusScope>() != null) return;
            }
            restoreToolbarControl = false;
            coveredToolbarControl = null;
        }

        internal void MoveToolbarFocus(bool reverse)
        {
            var events = EventSystem.current;
            if (events == null || events.alreadySelecting) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null && selected.TryGetComponent<InputField>(out _)) return;
            GetComponentsInChildren(false, elements);
            var controls = new List<Button>();
            foreach (var rect in elements)
                if (rect.TryGetComponent<GameNavigationTarget>(out _) &&
                    rect.TryGetComponent<Button>(out var button) && button.IsInteractable()) controls.Add(button);
            if (controls.Count == 0) return;
            int current = controls.FindIndex(button => button.gameObject == selected);
            int next = current < 0 ? (reverse ? controls.Count - 1 : 0) : (current + (reverse ? -1 : 1) + controls.Count) % controls.Count;
            DialogMenuButton.SelectByKeyboard(controls[next], events);
        }

        internal void Refresh()
        {
            if (!IsCurrent || !AssistiveSupport.isScreenReaderEnabled) return;
            var sheet = GetComponentInChildren<DialogSheetLayout>();
            if (sheet != null && (sheet.IsPresenting || sheet.IsDismissing)) return;
            GetComponentsInChildren(false, elements);
            readable.Clear();
            foreach (var element in elements)
            {
                if (toolbarOnly && !element.TryGetComponent<GameNavigationTarget>(out _)) continue;
                if (element.TryGetComponent<Button>(out var button)) readable.Add(button);
                else if (element.TryGetComponent<InputField>(out var input)) readable.Add(input);
                else if (element.TryGetComponent<Text>(out var text) && !string.IsNullOrWhiteSpace(text.text) &&
                         text.GetComponentInParent<Selectable>() == null) readable.Add(text);
            }
            bool changed = hierarchy == null || previous.Count != readable.Count;
            for (int i = 0; !changed && i < readable.Count; i++) changed = previous[i] != readable[i];
            if (changed)
            {
                hierarchy = new AccessibilityHierarchy();
                nodes.Clear();
                previous.Clear();
                previous.AddRange(readable);
                foreach (var item in readable)
                {
                    var node = hierarchy.AddNode("");
                    nodes.Add(node);
                    node.focusChanged += (_, hasFocus) => { if (hasFocus) FocusNode(item); };
                    if (item is Selectable select) node.invoked += () => Activate(select);
                    node.dismissed += () => IsCurrent && TryGetComponent<DialogOutsideTap>(out var tap) && tap.Dismiss();
                    node.scrolled += direction => Scroll(item, direction);
                }
            }
            bool moved = false;
            var heading = GetComponent<DialogTypography>()?.Heading;
            for (int i = 0; i < readable.Count; i++)
            {
                var item = readable[i];
                var node = nodes[i];
                var rect = (RectTransform)item.transform;
                var frame = VisibleFrame(rect.TryGetComponent<GameNavigationTarget>(out var target) && target.Hit != null ? target.Hit : rect);
                bool visible = frame.width > 0 && frame.height > 0;
                if (node.frame != frame || node.isActive != visible) moved = true;
                node.frame = frame;
                node.isActive = visible;
                var selectable = item as Selectable;
                node.state = selectable != null && !selectable.IsInteractable() ? AccessibilityState.Disabled : AccessibilityState.None;
                if (item is Text text)
                {
                    node.label = Plain(text);
                    node.role = text == heading || text.name.StartsWith("Section ") ? AccessibilityRole.Header : AccessibilityRole.StaticText;
                }
                else
                {
                    var menu = selectable as DialogMenuButton;
                    var caption = item.GetComponentInChildren<Text>();
                    string name = menu?.ReaderName;
                    node.label = !string.IsNullOrEmpty(name) ? name : caption != null && !string.IsNullOrWhiteSpace(caption.text) ? Plain(caption) : item.name;
                    if (item.TryGetComponent<DialogSwitch>(out var toggle))
                    {
                        node.role = AccessibilityRole.Toggle;
                        node.value = toggle.Value ? "开" : "关";
                        if (toggle.Value) node.state |= AccessibilityState.Selected;
                    }
                    else if (selectable is InputField field)
                    {
                        node.role = AccessibilityRole.TextField;
                        node.value = field.text;
                    }
                    else
                    {
                        node.role = AccessibilityRole.Button;
                        if (menu != null && menu.Chosen == true) node.state |= AccessibilityState.Selected;
                        var note = rect.Find("Row description");
                        string hint = note != null && note.TryGetComponent<Text>(out var description) ? Plain(description) : "";

                        if (item.TryGetComponent<MenuAccessibilityDetails>(out var details))
                        {
                            if (!string.IsNullOrEmpty(details.Label)) node.label = details.Label;
                            if (!string.IsNullOrEmpty(details.Hint)) hint = details.Hint;
                            if (details.Selected) node.state |= AccessibilityState.Selected;
                        }
                        node.hint = hint;
                    }
                }
            }
            bool publishing = AssistiveSupport.activeHierarchy != hierarchy;
            if (publishing) AssistiveSupport.activeHierarchy = hierarchy;
            if (publishing || pendingFocus != null)
            {
                int source = previous.IndexOf(pendingFocus != null ? pendingFocus : focused);
                if (source >= 0 && nodes[source].isActive)
                {
                    focused = previous[source];
                    pendingFocus = null;
                    AssistiveSupport.notificationDispatcher.SendScreenChanged(nodes[source]);
                }
            }
            else if (moved) AssistiveSupport.notificationDispatcher.SendLayoutChanged(null);
        }

        internal void FocusNode(Component item)
        {
            if (!IsCurrent || item == null || !item.transform.IsChildOf(transform)) return;
            focused = item;
            if (item is Selectable && item.transform is RectTransform rect)
                rect.GetComponentInParent<DialogSheetLayout>()?.Reveal(rect);
        }

        internal void RestoreFocus(Selectable control)
        {
            if (control == null || !AssistiveSupport.isScreenReaderEnabled) return;
            pendingFocus = control;
            nextRefresh = 0;
            Refresh();
        }

        private static string Plain(Text text) => text.supportRichText ? Markup.Replace(text.text, "") : text.text;

        internal bool Activate(Selectable control)
        {
            if (!IsCurrent || control == null || !control.isActiveAndEnabled || !control.IsInteractable() ||
                !control.transform.IsChildOf(transform) || hierarchy == null || AssistiveSupport.activeHierarchy != hierarchy) return false;
            focused = control;
            pendingFocus = null;
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(control.gameObject);
            if (control is Button button) button.onClick.Invoke();
            else if (control is InputField field) field.ActivateInputField();
            nextRefresh = 0;
            return true;
        }

        internal bool Scroll(Component item, AccessibilityScrollDirection direction)
        {
            if (!IsCurrent || item == null) return false;
            for (var parent = item.transform; parent != null && parent.IsChildOf(transform); parent = parent.parent)
            {
                if (!parent.TryGetComponent<ScrollRect>(out var scroll) || !scroll.isActiveAndEnabled ||
                    scroll.content == null || scroll.viewport == null) continue;
                bool relative = direction == AccessibilityScrollDirection.Forward || direction == AccessibilityScrollDirection.Backward;
                bool horizontal = direction == AccessibilityScrollDirection.Left || direction == AccessibilityScrollDirection.Right ||
                    (relative && scroll.horizontal && !scroll.vertical);
                bool forward = direction == AccessibilityScrollDirection.Down || direction == AccessibilityScrollDirection.Right ||
                    direction == AccessibilityScrollDirection.Forward;
                if ((!horizontal && !scroll.vertical) || (horizontal && !scroll.horizontal) || direction == AccessibilityScrollDirection.Unknown) continue;
                int axis = horizontal ? 0 : 1;
                float page = scroll.viewport.rect.size[axis], extra = scroll.content.rect.size[axis] - page;
                if (extra <= 0) continue;
                var before = scroll.normalizedPosition;
                var after = before;
                after[axis] = Mathf.Clamp01(before[axis] + (forward == horizontal ? 1 : -1) * .8f * page / extra);
                if (Mathf.Approximately(after[axis], before[axis])) continue;
                scroll.StopMovement();
                scroll.normalizedPosition = after;
                nextRefresh = 0;
                return true;
            }
            return false;
        }

        private Rect VisibleFrame(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Rect result = ScreenFrame(rect, camera);
            for (var current = rect.parent; current != null; current = current.parent)
            {
                if (current.TryGetComponent<RectMask2D>(out var mask) && mask.isActiveAndEnabled)
                {
                    var clip = ScreenFrame((RectTransform)current, camera);
                    result = Rect.MinMaxRect(Mathf.Max(result.xMin, clip.xMin), Mathf.Max(result.yMin, clip.yMin),
                        Mathf.Min(result.xMax, clip.xMax), Mathf.Min(result.yMax, clip.yMax));
                }
            }
            return result.width > 0 && result.height > 0 ? result : Rect.zero;
        }

        private Rect ScreenFrame(RectTransform rect, Camera camera)
        {
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]), max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, Screen.height - max.y, max.x, Screen.height - min.y);
        }
    }
}

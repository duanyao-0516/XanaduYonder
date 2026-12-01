using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Linq;
using UnityEngine.Accessibility;
using XanaduYonder.Runtime;

namespace XanaduYonder.EditorTools
{
    public static partial class MiniGameUiChecks
    {
        private static void CheckMenuFocus(Button sound, Button haptics)
        {
            var events = EventSystem.current;
            var soundColors = sound.colors;
            var hapticsColors = haptics.colors;
            try
            {
                var instant = soundColors;
                instant.fadeDuration = 0;
                sound.colors = instant;
                haptics.colors = instant;
                events.SetSelectedGameObject(sound.gameObject);
                Require(sound.image.canvasRenderer.GetColor() == instant.normalColor,
                    "Opening a menu by touch leaves its initial navigation target in its resting color");

                var right = new AxisEventData(events) { moveDir = MoveDirection.Right };
                ExecuteEvents.Execute(sound.gameObject, right, ExecuteEvents.moveHandler);
                Require(events.currentSelectedGameObject == haptics.gameObject &&
                    haptics.image.canvasRenderer.GetColor() == instant.selectedColor,
                    "A directional key or gamepad move paints the destination focus");

                var finger = new PointerEventData(events) { pointerId = 0, button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(haptics.gameObject, finger, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(haptics.gameObject, finger, ExecuteEvents.pointerDownHandler);
                Require(haptics.image.canvasRenderer.GetColor() == instant.pressedColor,
                    "A finger press still provides immediate feedback");
                ExecuteEvents.Execute(haptics.gameObject, finger, ExecuteEvents.pointerUpHandler);
                Require(events.currentSelectedGameObject == haptics.gameObject &&
                    haptics.image.canvasRenderer.GetColor() == instant.normalColor,
                    "Lifting the finger restores the resting color and preserves the Submit target");
                ExecuteEvents.Execute(haptics.gameObject, finger, ExecuteEvents.pointerExitHandler);
                var scope = sound.GetComponentInParent<DialogFocusScope>();
                events.SetSelectedGameObject(sound.gameObject);
                scope.StepFocus(false);
                Require(events.currentSelectedGameObject == haptics.gameObject, "Tab reads adjacent preferences in order");
                scope.StepFocus(true);
                Require(events.currentSelectedGameObject == sound.gameObject, "Shift-Tab returns to the previous preference");
                CheckReader(scope, sound);
            }
            finally
            {
                sound.colors = soundColors;
                haptics.colors = hapticsColors;
            }
        }

        private static void CheckReader(DialogFocusScope scope, Button sound)
        {
            var saved = AssistiveSupport.screenReaderStatusOverride;
            try
            {
                AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
                var reader = scope.GetComponent<MenuAccessibility>();
                reader.Refresh();
                var tree = AssistiveSupport.activeHierarchy;
                Require(tree != null && tree.rootNodes.Any(n => n.label == "设置" && n.role == AccessibilityRole.Header) &&
                    tree.rootNodes.Any(n => n.label == "声音与触感说明" && n.role == AccessibilityRole.Header),
                    "The screen reader receives the real settings title and section heading");
                var toggle = tree.rootNodes.Single(n => n.label == "声音" && n.role == AccessibilityRole.Toggle);
                Require(toggle.value == (sound.GetComponent<DialogSwitch>().Value ? "开" : "关") &&
                    tree.rootNodes.Any(n => n.label == "完成" && n.role == AccessibilityRole.Button) &&
                    tree.rootNodes.All(n => n.label != "大厅设置"), "The foreground hierarchy includes toggle state and Done, and hides underlying lobby cards");
                string before = toggle.value;
                Require(reader.Activate(sound), "The accessible control can activate the real preference");
                reader.Refresh();
                Require(toggle.value != before && reader.Activate(sound), "Screen-reader activation updates the switch state exactly once and can restore it");
                reader.Refresh();
            }
            finally { AssistiveSupport.screenReaderStatusOverride = saved; }
        }
    }
}

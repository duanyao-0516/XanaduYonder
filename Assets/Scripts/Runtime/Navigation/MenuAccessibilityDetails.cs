using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // Supplement a custom button whose caption alone omits information visible on its surface.
    internal sealed class MenuAccessibilityDetails : MonoBehaviour
    {
        internal string Label { get; private set; }
        internal string Hint { get; private set; }
        internal bool Selected { get; private set; }

        internal static void Set(Button button, string label, string hint, bool selected)
        {
            if (!button.TryGetComponent<MenuAccessibilityDetails>(out var details))
                details = button.gameObject.AddComponent<MenuAccessibilityDetails>();
            details.Label = label;
            details.Hint = hint;
            details.Selected = selected;
        }
    }
}

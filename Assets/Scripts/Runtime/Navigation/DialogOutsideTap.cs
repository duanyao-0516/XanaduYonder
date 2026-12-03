using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal sealed class DialogOutsideTap : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IDragHandler
    {
        private Action dismiss;
        private CanvasGroup waitingGroup;
        private float restingAlpha;
        private bool restingRaycasts;
        internal bool WaitingForExit => waitingGroup != null;
        internal bool DismissOnBackdrop { get; set; } = true;

        private void WaitForPreviousSheet()
        {
            if (this == null) return;
            if (gameObject.activeInHierarchy && DialogSheetLayout.WaitForOutgoing(GetComponentInParent<Canvas>(), WaitForPreviousSheet))
            {
                if (waitingGroup != null) return;
                if (!TryGetComponent(out waitingGroup)) waitingGroup = gameObject.AddComponent<CanvasGroup>();
                restingAlpha = waitingGroup.alpha;
                restingRaycasts = waitingGroup.blocksRaycasts;
                waitingGroup.alpha = 0;
                waitingGroup.blocksRaycasts = false;
            }
            else if (waitingGroup != null)
            {
                waitingGroup.alpha = restingAlpha;
                waitingGroup.blocksRaycasts = restingRaycasts;
                waitingGroup = null;
            }
        }
#if UNITY_EDITOR
        // Delivers the completed panel after its outside action has been connected.
        internal static event Action<Graphic> Bound;
        private void OnEnable()
        {
            if (dismiss != null && !TryGetComponent<DialogFocusScope>(out _)) DialogFocusScope.VisibilityChanged?.Invoke(transform, true);
        }
        private void OnDisable()
        {
            if (!TryGetComponent<DialogFocusScope>(out _)) DialogFocusScope.VisibilityChanged?.Invoke(transform, false);
        }
#endif

        internal static void Bind(Graphic shade, Action onDismiss)
        {
            DialogTypography.Attach(shade);
            shade.raycastTarget = true;
            if (!shade.TryGetComponent<DialogOutsideTap>(out var tap))
                tap = shade.gameObject.AddComponent<DialogOutsideTap>();
#if UNITY_EDITOR
            bool newlyBound = tap.dismiss == null && tap.isActiveAndEnabled && !shade.TryGetComponent<DialogFocusScope>(out _);
#endif
            if (tap.dismiss == null) tap.WaitForPreviousSheet();
            tap.dismiss = onDismiss;
#if UNITY_EDITOR
            if (newlyBound) DialogFocusScope.VisibilityChanged?.Invoke(tap.transform, true);
            Bound?.Invoke(shade);
#endif
        }

        // An art panel can consist entirely of non-interactive children. Give its whitespace a hit target.
        internal static void Protect(RectTransform panel)
        {
            if (!panel.TryGetComponent<Graphic>(out var surface))
            {
                surface = panel.gameObject.AddComponent<Image>();
                surface.color = Color.clear;
            }
            surface.raycastTarget = true;
        }

        // Keep pointerPress on the shade when the underlying game handles presses on an ancestor.
        public void OnPointerDown(PointerEventData eventData) { }

        // Registering a drag handler lets the input module apply its normal movement threshold
        // even to empty backdrop space. A swipe ending on the backdrop is not a dismissal.
        public void OnDrag(PointerEventData eventData) { }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging ||
                !IsShade(eventData.pointerPressRaycast.gameObject) || !IsShade(eventData.pointerCurrentRaycast.gameObject)) return;
#if UNITY_EDITOR
            DialogFocusScope.BeforeInput?.Invoke(transform);
#endif
            if (DismissOnBackdrop) Dismiss();
        }

        internal bool Dismiss()
        {
            if (dismiss == null || !isActiveAndEnabled) return false;
            var sheet = GetComponentInChildren<DialogSheetLayout>();
            if (sheet != null && sheet.UsesAuthoredContent)
                DialogSheetLayout.Dismiss(gameObject, dismiss);
            else dismiss();
            return true;
        }

        private bool IsShade(GameObject hit) => hit == gameObject ||
            (hit != null && hit.transform.parent == transform && hit.TryGetComponent<DialogBackdrop>(out _));
    }
}

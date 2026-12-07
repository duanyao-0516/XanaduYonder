using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace XanaduYonder.Runtime.Idiom
{
    // A recycled row cannot activate a different entry after a drag/rebind.
    internal sealed class IdiomTapGuard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ISubmitHandler
    {
        private int pressedIndex = -1;
        private Vector2 pressedAt;
        private bool cleanRelease;
        public Action Activate { get; set; }
        public int BoundIndex { get; set; }
        public bool CanClick => cleanRelease && pressedIndex == BoundIndex;

        public void OnPointerClick(PointerEventData data)
        {
            if (Activate != null && data.button == PointerEventData.InputButton.Left && CanClick &&
                GetComponent<Button>().IsInteractable()) Activate();
        }

        public void OnSubmit(BaseEventData data)
        {
            if (Activate != null && GetComponent<Button>().IsInteractable()) Activate();
        }

        public void OnPointerDown(PointerEventData data)
        {
            pressedIndex = BoundIndex;
            pressedAt = data.position;
            cleanRelease = false;
        }

        public void OnPointerUp(PointerEventData data)
        {
            cleanRelease = !data.dragging && data.eligibleForClick &&
                Vector2.Distance(pressedAt, data.position) <= Mathf.Max(12, Screen.dpi * .06f);
        }
    }
}

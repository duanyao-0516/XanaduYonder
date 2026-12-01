using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    [ExecuteAlways]
    internal sealed class DialogFocusScope : MonoBehaviour
    {
#if UNITY_EDITOR
        internal static System.Action<Transform, bool> VisibilityChanged;
        internal static System.Action<Transform> BeforeInput;
#endif
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void ObserveVisible(Transform origin)
        {
#if UNITY_EDITOR
            BeforeInput?.Invoke(origin);
#endif
        }

        private readonly List<CanvasGroup> blocked = new List<CanvasGroup>();
        private readonly List<Selectable> focusTargets = new List<Selectable>();
        private Transform host;
        private GameObject previousSelection;
        private bool acquired;

        // The scrim catches pointers. Background selectables also need to reject Submit and navigation.
        public void BlockBackground(Transform host)
        {
            this.host = host;
            MenuAccessibility.Attach(gameObject);
            if (isActiveAndEnabled) Acquire();
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            VisibilityChanged?.Invoke(transform, true);
#endif
            if (host != null) Acquire();
        }

        private void Acquire()
        {
            if (acquired) return;
            acquired = true;
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting)
            {
                DialogMenuButton.ReadActivationInput(events);
                previousSelection = events.currentSelectedGameObject;
                events.SetSelectedGameObject(null);
            }
            foreach (Transform child in host)
            {
                if (child == transform || !child.gameObject.activeInHierarchy || child.GetComponentInChildren<Selectable>() == null)
                    continue;
                var group = child.GetComponent<CanvasGroup>();
                if (group == null) group = child.gameObject.AddComponent<CanvasGroup>();
                if (!group.interactable) continue;
                blocked.Add(group);
                group.interactable = false;
            }
        }

        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (events == null || !events.isFocused || events.alreadySelecting) return;
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                StepFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
                return;
            }
            var selected = events.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(transform)) return;
            GetComponentsInChildren(false, focusTargets);
            foreach (var control in focusTargets)
            {
                if (control.navigation.mode == Navigation.Mode.None || !control.IsInteractable()) continue;
                events.SetSelectedGameObject(control.gameObject);
                break;
            }
        }

        internal void StepFocus(bool reverse)
        {
            var events = EventSystem.current;
            if (events == null || events.alreadySelecting) return;
            GetComponentsInChildren(false, focusTargets);
            focusTargets.RemoveAll(control => control.navigation.mode == Navigation.Mode.None || !control.IsInteractable());
            if (focusTargets.Count == 0) return;
            var selected = events.currentSelectedGameObject;
            int current = selected == null ? -1 : focusTargets.IndexOf(selected.GetComponent<Selectable>());
            int next = current < 0 ? (reverse ? focusTargets.Count - 1 : 0) :
                (current + (reverse ? focusTargets.Count - 1 : 1)) % focusTargets.Count;
            DialogMenuButton.SelectByKeyboard(focusTargets[next], events);
            var rect = (RectTransform)focusTargets[next].transform;
            rect.GetComponentInParent<DialogSheetLayout>()?.Reveal(rect);
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            VisibilityChanged?.Invoke(transform, false);
#endif
            if (!acquired) return;
            acquired = false;
            foreach (var group in blocked)
                if (group != null) group.interactable = true;
            blocked.Clear();
            focusTargets.Clear();
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting && previousSelection != null && previousSelection.activeInHierarchy)
            {
                var target = previousSelection.GetComponent<Selectable>();
                if (target != null && target.IsInteractable()) events.SetSelectedGameObject(previousSelection);
            }
            previousSelection = null;
        }
    }
}

using UnityEngine;
using XanaduYonder.Runtime.Zuma;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private ZumaPage zumaPage;

        private readonly List<KeyValuePair<Selectable, Selectable.Transition>> landscapeHostTransitions = new List<KeyValuePair<Selectable, Selectable.Transition>>();

        private bool BuildZuma()
        {
            // Keep the session host active when either canvas is hidden, so lifecycle saves still run.
            var host = new GameObject("Zuma session host");
            host.transform.SetParent(transform, false);
            return TryInitializeGameRoot(host, () =>
            {
                var page = host.AddComponent<ZumaPage>();
                page.Initialize(FinishZumaExit, () => data.SoundEnabled, () => data.HapticsEnabled,
                    SetFeedbackSetting, feedback);
                page.PresentationReady += () => { if (activePage == Page.Zuma) canvasRoot.gameObject.SetActive(false); };
                zumaPage = page;
            });
        }

        private void EnterZuma()
        {
            if (!CanEnterFromLobby()) return;
            if (zumaPage == null && !BuildZuma()) return;
            activePage = Page.Zuma;
            // Keep the lobby visible while Android rotates; the complete Zuma page hides it.
            SetLandscapeHostInput(false);
            zumaPage.Enter();
        }

        private void FinishZumaExit()
        {
            SetLandscapeHostInput(true);
            canvasRoot.gameObject.SetActive(true);
            ShowLobby();
        }

        private void SetLandscapeHostInput(bool enabled)
        {
            var interaction = canvasRoot.GetComponent<CanvasGroup>();
            if (interaction == null) interaction = canvasRoot.gameObject.AddComponent<CanvasGroup>();
            if (!enabled)
            {
                landscapeHostTransitions.Clear();
                foreach (var control in canvasRoot.GetComponentsInChildren<Selectable>())
                {
                    landscapeHostTransitions.Add(new KeyValuePair<Selectable, Selectable.Transition>(control, control.transition));
                    control.transition = Selectable.Transition.None;
                }
                interaction.interactable = false;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
            else
            {
                interaction.interactable = true;
                foreach (var entry in landscapeHostTransitions) if (entry.Key != null) entry.Key.transition = entry.Value;
                landscapeHostTransitions.Clear();
            }
            canvasRoot.GetComponent<GraphicRaycaster>().enabled = enabled;
        }
    }
}

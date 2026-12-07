using UnityEngine;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private CanvasGroup externalGameLobbyInput;
        private bool IsExternalGameRunning => IsLevelDevilRunning || IsCutTheRopeRunning || IsZhaoyunAdouRunning || IsBombItRunning || mojiangRunning;

        private void SetExternalGameLobbyInput(bool enabled)
        {
            if (lobbyPage == null) return;
            if (externalGameLobbyInput == null)
            {
                externalGameLobbyInput = lobbyPage.GetComponent<CanvasGroup>();
                if (externalGameLobbyInput == null)
                    externalGameLobbyInput = lobbyPage.AddComponent<CanvasGroup>();
            }
            // The lobby root survives orientation and display-mode changes underneath
            // an external Activity. A late return must not unlock another host's session.
            bool available = enabled && !IsExternalGameRunning;
            bool returning = available && !externalGameLobbyInput.blocksRaycasts;
            externalGameLobbyInput.interactable = available;
            externalGameLobbyInput.blocksRaycasts = available;
            if (returning && activePage == Page.Lobby) lobbyView?.RestoreGameOrigin();
        }
    }
}

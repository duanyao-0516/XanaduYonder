using UnityEngine;
using XanaduYonder.Runtime.LinkMatch;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private LinkMatchPage linkMatchPage;

        private bool BuildLinkMatch(LinkMatchProfile initialProfile = null, LinkMatchSaveStore initialStore = null)
        {
            var safeFrame = frame.GetComponent<SafeDesignFrame>();
            bool previousWidthOnly = safeFrame.WidthOnly;
            try
            {
                safeFrame.WidthOnly = true;
                var root = UiFactory.Rect(frame, "Link Match page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                return TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<LinkMatchPage>();
                    page.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.LinkMatch && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus,
                        initialProfile, initialStore);
                    page.RetryHostSave = SaveHostData;
                    page.Changed += RefreshLinkMatchRecord;
                    page.gameObject.SetActive(false);
                    linkMatchPage = page;
                });
            }
            finally { safeFrame.WidthOnly = previousWidthOnly; }
        }

        private void RefreshLinkMatchRecord()
        {
            if (linkMatchPage != null) SetLinkMatchRecord(linkMatchPage.CompletedCount);
        }

        private void EnterLinkMatch()
        {
            if (!CanEnterFromLobby()) return;
            if (linkMatchPage == null && !BuildLinkMatch()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            SetActivePage(Page.LinkMatch);
            if (status != null) status.gameObject.SetActive(false);
            linkMatchPage.SetForeground(!paused && focused);
            linkMatchPage.SetHostSaveWarning(saveFailed ? saveWarning : null);
            linkMatchPage.Enter();
            SetStatus("");
        }
    }
}

using UnityEngine;
using XanaduYonder.Runtime.Sokoban;
using XanaduYonder.Core.Sokoban;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private SokobanPage sokobanPage;

        private bool BuildSokoban(SokobanCatalog initialCatalog = null, SokobanProfile initialProfile = null, SokobanSaveStore initialStore = null)
        {
            var safeFrame = frame.GetComponent<SafeDesignFrame>();
            bool previousWidthOnly = safeFrame.WidthOnly;
            try
            {
                // Construct at the same 720-wide coordinate system used on entry, including short screens.
                safeFrame.WidthOnly = true;
                var root = UiFactory.Rect(frame, "Sokoban page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                return TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<SokobanPage>();
                    page.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.Sokoban && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus,
                        initialCatalog, initialProfile, initialStore);
                    page.Changed += RefreshSokobanRecord;
                    page.gameObject.SetActive(false);
                    sokobanPage = page;
                });
            }
            finally { safeFrame.WidthOnly = previousWidthOnly; }
        }

        private void RefreshSokobanRecord()
        {
            if (sokobanPage != null) SetSokobanRecord(sokobanPage.CompletedCount);
        }

        private void EnterSokoban()
        {
            if (!CanEnterFromLobby()) return;
            if (sokobanPage == null && !BuildSokoban()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            SetActivePage(Page.Sokoban);
            if (status != null) status.gameObject.SetActive(false);
            sokobanPage.Enter();
            SetStatus("");
        }
    }
}

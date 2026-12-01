using UnityEngine;
using XanaduYonder.Runtime.Idiom;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private IdiomPage idiomPage;

        private bool BuildIdiom()
        {
            if (idiomPage != null) return true;
            var root = UiFactory.Rect(frame, "Idiom page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<IdiomPage>();
                page.Initialize(root, ShowLobby,
                    () => activePage == Page.Idiom && modal == null && !paused &&
                        (focused || (page.KeyboardVisible && page.KeyboardForeground)),
                    SetStatus, OpenTextGameModal, CloseModal, CreateSheet);
                page.Changed += RefreshIdiomRecord;
                idiomPage = page;
            });
        }

        private void RefreshIdiomRecord()
        {
            if (idiomPage != null) lobbyView?.SetRecord("idiom", idiomPage.BestLabel, "同字 / 同音");
        }

        private void EnterIdiom()
        {
            if (!CanEnterFromLobby()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            if (!BuildIdiom()) return;
            SetActivePage(Page.Idiom);
            if (status != null) status.gameObject.SetActive(false);
            idiomPage.Enter();
        }
    }
}

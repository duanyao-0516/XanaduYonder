using UnityEngine;
using XanaduYonder.Runtime.Gomoku;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private GomokuPage gomokuPage;

        private bool BuildGomoku()
        {
            var root = UiFactory.Rect(frame, "Gomoku page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<GomokuPage>();
                page.Initialize(root, ShowLobby, after => OpenSettings(after),
                    () => activePage == Page.Gomoku && modal == null && !paused && focused,
                    () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus);
                page.Changed += RefreshGomokuRecord;
                page.gameObject.SetActive(false);
                gomokuPage = page;
            });
        }

        private void RefreshGomokuRecord()
        {
            lobbyView?.SetRecord("gomoku", "人机 / 本地双人 · 三档难度", "人机 / 双人");
        }

        private void EnterGomoku()
        {
            if (!CanEnterFromLobby()) return;
            if (gomokuPage == null && !BuildGomoku()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            SetActivePage(Page.Gomoku);
            if (status != null) status.gameObject.SetActive(true);
            gomokuPage.Enter();
        }
    }
}

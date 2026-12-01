using UnityEngine;
using XanaduYonder.Runtime.Minesweeper;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private MinesweeperPage minesweeperPage;

        private bool BuildMinesweeper()
        {
            var root = UiFactory.Rect(frame, "Minesweeper page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<MinesweeperPage>();
                page.Initialize(root, ShowLobby, after => OpenSettings(after),
                    () => activePage == Page.Minesweeper && modal == null && !paused && focused,
                    () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus,
                    full => { if (status != null && activePage == Page.Minesweeper) status.gameObject.SetActive(!full); });
                page.Changed += RefreshMinesweeperRecord;
                page.gameObject.SetActive(false);
                minesweeperPage = page;
            });
        }

        private void RefreshMinesweeperRecord()
        {
            if (minesweeperPage != null) SetMinesweeperRecord(minesweeperPage.CompletedCount);
        }

        private void EnterMinesweeper()
        {
            if (!CanEnterFromLobby()) return;
            if (minesweeperPage == null && !BuildMinesweeper()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            SetActivePage(Page.Minesweeper);
            if (status != null) status.gameObject.SetActive(true);
            minesweeperPage.Enter();
        }
    }
}

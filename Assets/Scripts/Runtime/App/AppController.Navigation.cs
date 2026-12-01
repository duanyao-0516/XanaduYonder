namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private void SetActivePage(Page page)
        {
            activePage = page;
            lobbyPage.SetActive(page == Page.Lobby);
            gamePage.SetActive(page == Page.Game2048);
        }

        private void ShowLobby()
        {
            bakeryPage?.Leave();
            ResultPresentation.Clear(this);
            ResetBackExitConfirmation();
            boardPage?.Leave();
            if (activePage == Page.Feihualing) feihualingPage?.Leave();
            LeaveAircraftFire();
            linkMatchPage?.Leave();
            tetrisPage?.Leave();
            LeaveGoldMiner();
            slidingPuzzlePage?.Leave();
            flappyBirdPage?.Leave();
            snakePage?.Leave();
            sokobanPage?.Leave();
            happyBallPage?.Leave();
            if (activePage == Page.Zuma && zumaPage.IsVisible) { zumaPage.Exit(); return; }
            gomokuPage?.Leave();
            minesweeperPage?.Leave();
            dinoPage?.Leave();
            sudokuPage.Leave();
            StopAnimation();
            CloseModal();
            jumpPage.Leave();
            sheepPage.Leave();
            idiomPage?.Leave();
            watermelonPage?.Leave();
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            if (status != null) status.gameObject.SetActive(false);
            SetActivePage(Page.Lobby);
            RefreshScores();
            Save();
            SetStatus(saveWarning ?? "所有玩法离线可用 · 对局或最高纪录自动保存");
        }
    }
}

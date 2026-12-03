using System;
using UnityEngine;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private readonly BackExitConfirmation backExitConfirmation = new BackExitConfirmation();
        private bool requestedLobbyExit;
        private Page backExitPage;
        private bool modalBackReturnsToLobby;

        private void SetModalBack(Action back)
        {
            dismissModal = back;
            modalBackReturnsToLobby = back == (Action)ShowLobby;
        }

        private void HandleBack()
        {
            if (IsExternalGameRunning || DialogSheetLayout.BlocksNavigation) return;
            requestedLobbyExit = false;
            try { HandleBackCore(); }
            finally
            {
                // Closing a reader, keyboard or decision is separate from returning to the lobby.
                if (!requestedLobbyExit) ResetBackExitConfirmation();
            }
        }

        private static bool CompletedNonBackInput()
        {
            // Android takes over an edge gesture with ACTION_CANCEL. Only a completed
            // app touch (for example Continue on the level list) breaks the Back pair.
            if (Input.touchSupported)
            {
                for (int i = 0; i < Input.touchCount; i++)
                    if (Input.GetTouch(i).phase == TouchPhase.Ended) return true;
                return Input.touchCount == 0 && Input.anyKeyDown && !Input.GetMouseButtonDown(0);
            }
            return Input.GetMouseButtonUp(0) || Input.anyKeyDown;
        }

        private bool ConfirmSystemBackExit()
        {
            requestedLobbyExit = true;
            backExitPage = activePage;
            if (backExitConfirmation.TryConfirm((int)activePage, Time.realtimeSinceStartupAsDouble))
            {
                SetBackExitToast(false);
                return true;
            }
            SetBackExitToast(true);
            return false;
        }

        private void ResetBackExitConfirmation()
        {
            backExitConfirmation.Reset();
            SetBackExitToast(false);
        }

        private static void SetBackExitToast(bool visible)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var toast = new AndroidJavaClass("com.duanyao.xanaduyonder.SystemBackToast"))
                    toast.CallStatic("setVisible", activity, visible);
            }
            catch (Exception error) { Debug.LogWarning("System back toast: " + error.Message); }
#else
            if (visible) Debug.Log("再按一次返回大厅");
#endif
        }

        private void HandleBackCore()
        {
            var splash = GetComponent<BrandSplash>();
            if (splash != null && splash.BlocksInput) return;
            if (activePage == Page.Lobby && lobbyView != null && lobbyView.HasDisplayOptions)
            { lobbyView.CloseDisplayOptions(); return; }
            if (activePage == Page.Zuma) { zumaPage.HandleSystemBack(ConfirmSystemBackExit); return; }
            if (modal != null)
            {
                if (!modalBackReturnsToLobby || ConfirmSystemBackExit()) dismissModal?.Invoke();
            }
            else if (activePage == Page.GoldMiner && goldMinerPage.HandleSystemBack(ConfirmSystemBackExit)) { }
            else if (activePage == Page.AircraftFire) aircraftFirePage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.FlappyBird) flappyBirdPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Dino) dinoPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Idiom && idiomPage.HandleBack()) { }
            else if (activePage == Page.Feihualing && feihualingPage.HandleBack()) { }
            else if (activePage == Page.Sudoku) sudokuPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Minesweeper) minesweeperPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Snake) snakePage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Sokoban) sokobanPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.LinkMatch) linkMatchPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.SlidingPuzzle) slidingPuzzlePage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.HappyBall) happyBallPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Tetris) tetrisPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.Gomoku) gomokuPage.HandleSystemBack(ConfirmSystemBackExit);
            else if (activePage == Page.ClassicBoards) boardPage.Back(ConfirmSystemBackExit);
            else if (activePage != Page.Lobby) { if (ConfirmSystemBackExit()) ShowLobby(); }
            else ShowDialog("退出应用？", null, "退出", Application.Quit, "取消");
        }
    }
}

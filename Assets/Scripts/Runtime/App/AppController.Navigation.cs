using System;
using UnityEngine;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private void SetActivePage(Page page)
        {
            activePage = page;
            lobbyPage.SetActive(page == Page.Lobby);
            gamePage?.SetActive(page == Page.Game2048);
        }

        private bool TryInitializeGameRoot(GameObject root, Action initialize)
        {
            try
            {
                initialize();
                return true;
            }
            catch (Exception error)
            {
                root.SetActive(false);
                if (Application.isPlaying) Destroy(root);
                else DestroyImmediate(root);
                var safeFrame = frame == null ? null : frame.GetComponent<SafeDesignFrame>();
                if (safeFrame != null && activePage == Page.Lobby) safeFrame.WidthOnly = true;
                Debug.LogWarning("Could not create game page: " + error);
                ShowInformation("暂时无法打开", "玩法资源未能加载，请返回大厅后重试。", "返回大厅", null);
                return false;
            }
        }

        private bool CanEnterFromLobby()
        {
            return activePage == Page.Lobby && modal == null && !paused && focused && !IsExternalGameRunning
                && (lobbyView == null || !lobbyView.HasDisplayOptions);
        }

        private void RefreshDepartingRecord(Page page)
        {
            switch (page)
            {
                case Page.Lobby: RefreshScores(); break;
                case Page.Game2048: Refresh2048Scores(); break;
                case Page.Jump: RefreshJumpBest(); break;
                case Page.Sheep: RefreshSheepRecord(); break;
                case Page.Idiom: RefreshIdiomRecord(); break;
                case Page.Watermelon: RefreshWatermelonRecord(); break;
                case Page.Sudoku: RefreshSudokuRecord(); break;
                case Page.Dino: RefreshDinoRecord(); break;
                case Page.GoldMiner: RefreshGoldMinerRecord(); break;
                case Page.Minesweeper: RefreshMinesweeperRecord(); break;
                case Page.Snake: RefreshSnakeRecord(); break;
                case Page.Sokoban: RefreshSokobanRecord(); break;
                case Page.LinkMatch: RefreshLinkMatchRecord(); break;
                case Page.SlidingPuzzle: RefreshSlidingPuzzleRecord(); break;
                case Page.HappyBall: RefreshHappyBallRecord(); break;
                case Page.Tetris: RefreshTetrisRecord(); break;
                case Page.FlappyBird: RefreshFlappyRecord(); break;
                case Page.AircraftFire: RefreshAircraftFireRecord(); break;
                case Page.Gomoku: RefreshGomokuRecord(); break;
            }
        }

        private void ShowLobby()
        {
            if (activePage == Page.Zuma && zumaPage != null && zumaPage.IsVisible)
            {
                zumaPage.Exit();
                return;
            }
            ResultPresentation.Clear(this);
            ResetBackExitConfirmation();
            CloseModal();
            switch (activePage)
            {
                case Page.Game2048: Settle2048Animation(); break;
                case Page.AircraftFire: LeaveAircraftFire(); break;
                case Page.Tetris: tetrisPage?.Leave(); break;
                case Page.FlappyBird: flappyBirdPage?.Leave(); break;
                case Page.HappyBall: happyBallPage?.Leave(); break;
                case Page.Dino: dinoPage?.Leave(); break;
                case Page.Jump: jumpPage?.Leave(); break;
                case Page.Sheep: sheepPage?.Leave(); break;
                case Page.Idiom: idiomPage?.Leave(); break;
                case Page.Feihualing: feihualingPage?.Leave(); break;
                case Page.Watermelon: watermelonPage?.Leave(); break;
                case Page.Sudoku: sudokuPage?.Leave(); break;
                case Page.Minesweeper: minesweeperPage?.Leave(); break;
                case Page.Gomoku: gomokuPage?.Leave(); break;
                case Page.Snake: snakePage?.Leave(); break;
                case Page.Sokoban: sokobanPage?.Leave(); break;
                case Page.LinkMatch: linkMatchPage?.Leave(); break;
                case Page.GoldMiner: LeaveGoldMiner(); break;
                case Page.SlidingPuzzle: slidingPuzzlePage?.Leave(); break;
                case Page.ClassicBoards: boardPage?.Leave(); break;
                case Page.BakeryBasket: bakeryPage?.Leave(); break;
            }
            RememberFailedCheckpoint(activePage);
            RetryOtherCheckpoints(activePage);
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            if (status != null) status.gameObject.SetActive(false);
            var departed = activePage;
            SetActivePage(Page.Lobby);
            RefreshDepartingRecord(departed);
            if (departed != Page.Lobby) lobbyView?.RestoreGameOrigin();
            SetStatus(saveWarning ?? "所有玩法离线可用 · 对局或最高纪录自动保存");
        }
    }
}

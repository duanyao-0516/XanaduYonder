using System;
using System.Collections.Generic;
using UnityEngine;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private void Update2048Records()
        {
            data.BestScore = Math.Max(data.BestScore, game.Score);
            for (int cell = 0; cell < 16; cell++) data.BestTile = Math.Max(data.BestTile, game.GetCell(cell));
        }

        private readonly HashSet<Page> pendingCheckpoints = new HashSet<Page>();

        private void RememberFailedCheckpoint(Page page)
        {
            if (FailedWrite(page)) pendingCheckpoints.Add(page);
            else pendingCheckpoints.Remove(page);
        }

        private bool FailedWrite(Page page)
        {
            // Some games also display recovery notices or navigation errors in their status text.
            switch (page)
            {
                case Page.AircraftFire: return aircraftFirePage?.NeedsCheckpointRetry == true;
                case Page.FlappyBird: return flappyBirdPage?.NeedsCheckpointRetry == true;
                case Page.Dino: return dinoPage?.NeedsCheckpointRetry == true;
                case Page.Gomoku: return gomokuPage?.NeedsCheckpointRetry == true;
                case Page.Zuma: return zumaPage?.NeedsCheckpointRetry == true;
                case Page.Idiom: return idiomPage?.NeedsCheckpointRetry == true;
                case Page.Feihualing: return feihualingPage?.NeedsCheckpointRetry == true;
                default: return PageSaveError(page) != null;
            }
        }

        private void Save()
        {
            RetryOtherCheckpoints(activePage);
            Checkpoint(activePage);
        }

        private void RetryPendingCheckpoints(bool currentAlreadyChecked)
        {
            if (currentAlreadyChecked) RememberFailedCheckpoint(activePage);
            else if (pendingCheckpoints.Contains(activePage)) Checkpoint(activePage);
            RetryOtherCheckpoints(activePage);
        }

        private void RetryOtherCheckpoints(Page current)
        {
            // Only known, failed writes survive a route change.
            if (pendingCheckpoints.Count != 0)
                foreach (var page in new List<Page>(pendingCheckpoints))
                    if (page != current) Checkpoint(page);
            if (saveFailed) SaveHostData();
            else AcknowledgeWebGameImportedPreferences();
        }

        private static readonly Page[] AllPages = (Page[])Enum.GetValues(typeof(Page));

        private string LobbySaveNotice()
        {
            // Read-only recovery notices (including protected or newer saves) also belong in the lobby.
            foreach (var page in AllPages)
            {
                var notice = PageSaveError(page);
                if (notice != null) return notice;
            }
            return aircraftFireLoadWarning ?? flappyLoadWarning;
        }

        private string PageSaveError(Page page)
        {
            switch (page)
            {
                case Page.AircraftFire: return aircraftFirePage?.SaveError;
                case Page.Tetris: return tetrisPage?.SaveError;
                case Page.FlappyBird: return flappyBirdPage?.SaveError;
                case Page.HappyBall: return happyBallPage?.SaveError;
                case Page.Dino: return dinoPage?.SaveError;
                case Page.Jump: return jumpPage?.SaveError;
                case Page.Sheep: return sheepPage?.SaveError;
                case Page.Idiom: return idiomPage?.SaveError;
                case Page.Feihualing: return feihualingPage?.SaveError;
                case Page.Watermelon: return watermelonPage?.SaveError;
                case Page.Sudoku: return sudokuPage?.SaveError;
                case Page.Minesweeper: return minesweeperPage?.SaveError;
                case Page.Zuma: return zumaPage?.SaveError;
                case Page.Gomoku: return gomokuPage?.SaveError;
                case Page.Snake: return snakePage?.SaveError;
                case Page.Sokoban: return sokobanPage?.SaveError;
                case Page.LinkMatch: return linkMatchPage?.SaveError;
                case Page.GoldMiner: return goldMinerPage?.SaveError;
                case Page.SlidingPuzzle: return slidingPuzzlePage?.SaveError;
                default: return null;
            }
        }

        private void Checkpoint(Page page)
        {
            switch (page)
            {
                case Page.AircraftFire: aircraftFirePage?.Save(); break;
                case Page.Tetris: tetrisPage?.Save(); break;
                case Page.FlappyBird: flappyBirdPage?.Save(); break;
                case Page.HappyBall: happyBallPage?.Save(); break;
                case Page.Dino: dinoPage?.Save(); break;
                case Page.Jump: jumpPage?.Save(); break;
                case Page.Sheep: sheepPage?.Save(); break;
                case Page.Idiom: idiomPage?.Save(); break;
                case Page.Feihualing: feihualingPage?.Save(); break;
                case Page.Watermelon: watermelonPage?.Save(); break;
                case Page.Sudoku: sudokuPage?.Save(); break;
                case Page.Minesweeper: minesweeperPage?.Save(); break;
                case Page.Zuma: zumaPage?.Save(); break;
                case Page.Gomoku: gomokuPage?.Save(); break;
                case Page.Snake: snakePage?.Save(); break;
                case Page.Sokoban: sokobanPage?.Save(); break;
                case Page.LinkMatch: linkMatchPage?.Save(); break;
                case Page.GoldMiner: goldMinerPage?.Save(); break;
                case Page.SlidingPuzzle: slidingPuzzlePage?.Save(); break;
                default: return;
            }
            RememberFailedCheckpoint(page);
        }

        // 2048 and shared preferences occupy the same atomic save file.
        private void SaveHostData()
        {
            if (store == null || game == null) return;
            data.Game = game.GetSnapshot();
            Update2048Records();
            string error;
            if (!store.TrySave(data, out error))
            {
                saveFailed = true;
                saveWarning = "进度暂未保存，请检查设备剩余空间。";
                Debug.LogWarning("XanaduYonder save failed: " + error);
                SetStatus(saveWarning);
            }
            else if (saveFailed)
            {
                saveFailed = false;
                saveWarning = null;
                SetStatus(activePage == Page.Snake || activePage == Page.Minesweeper || activePage == Page.Sokoban || activePage == Page.LinkMatch ? "" : "进度已保存。");
            }
            if (!saveFailed) AcknowledgeWebGameImportedPreferences();
            zumaPage?.CommonSettingsSaved(!saveFailed);
        }
    }
}

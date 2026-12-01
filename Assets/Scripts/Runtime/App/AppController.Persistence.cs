using System;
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

        // Checkpoint initialized games at navigation and lifecycle boundaries.
        private void Save()
        {
            aircraftFirePage?.Save();
            tetrisPage?.Save();
            flappyBirdPage?.Save();
            happyBallPage?.Save();
            dinoPage?.Save();
            jumpPage?.Save();
            sheepPage?.Save();
            idiomPage?.Save();
            if (activePage == Page.Feihualing) feihualingPage?.Save();
            watermelonPage?.Save();
            sudokuPage?.Save();
            minesweeperPage?.Save();
            zumaPage?.Save();
            gomokuPage?.Save();
            snakePage?.Save();
            sokobanPage?.Save();
            linkMatchPage?.Save();
            goldMinerPage?.Save();
            slidingPuzzlePage?.Save();
            SaveHostData();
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

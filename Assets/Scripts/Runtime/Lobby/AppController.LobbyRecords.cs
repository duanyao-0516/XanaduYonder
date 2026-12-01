using System;
using System.IO;
using UnityEngine;
using XanaduYonder.Core.LinkMatch;
using XanaduYonder.Core.Sokoban;
using XanaduYonder.Runtime.Jump;
using XanaduYonder.Runtime.Sheep;
using XanaduYonder.Runtime.Sudoku;
using XanaduYonder.Runtime.Minesweeper;
using XanaduYonder.Runtime.SlidingPuzzle;
using XanaduYonder.Runtime.LinkMatch;
using XanaduYonder.Runtime.Sokoban;
using XanaduYonder.Runtime.Snake;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private void LoadLobbyRecords()
        {
            string directory = Application.persistentDataPath;
            SetJumpRecord(new JumpSaveStore(directory).Load(out _)?.BestScore ?? 0);
            var sheep = new SheepSaveStore(directory).Load(out _);
            SetSheepRecord(sheep?.CompletedRuns ?? 0, sheep?.EndlessBest ?? 0);
            var sudoku = new SudokuProfileStore(directory).ReadLobbyPreview();
            SetSudokuRecord(sudoku?.CompletedCount ?? 0, sudoku?.CompletedCountForDifficulty(0) ?? 0,
                sudoku?.CompletedCountForDifficulty(1) ?? 0, sudoku?.CompletedCountForDifficulty(2) ?? 0,
                sudoku?.CompletedCountForDifficulty(3) ?? 0);
            var mines = new MinesweeperSaveStore(directory).Load(out _);
            long wins = 0;
            if (mines != null)
                foreach (var record in mines.Records) wins = MinesweeperSession.SaturatingAdd(wins, record.Wins);
            SetMinesweeperRecord(wins);
            var sliding = new SlidingPuzzleSaveStore(directory).ReadLobbyPreview();
            SetSlidingPuzzleRecord(sliding?.CompletedLevels.Length ?? 0);
            var link = new LinkMatchSaveStore(directory).ReadLobbyPreview();
            SetLinkMatchRecord(link == null ? 0 : new LinkMatchProfile(link).CompletedCount);

            if (HasRecord(directory, SnakeSaveStore.FileName))
            {
                var catalog = ReadCatalog("Snake/levels", SnakeCatalog.Parse);
                if (catalog == null) lobbyView.SetRecord("snake", "纪录暂时无法读取", "纪录待加载");
                else
                {
                    var snake = new SnakeSaveStore(directory, catalog).Load(out _);
                    SetSnakeRecord(snake?.BestScore ?? 0, snake?.CompletedCount ?? 0);
                }
            }
            else SetSnakeRecord(0, 0);

            if (HasRecord(directory, SokobanSaveStore.FileName))
            {
                var catalog = ReadCatalog("Sokoban/campaign", SokobanCatalog.Parse);
                if (catalog == null) lobbyView.SetRecord("sokoban", "纪录暂时无法读取", "纪录待加载");
                else
                {
                    var sokoban = new SokobanSaveStore(directory, catalog).ReadLobbyPreview();
                    SetSokobanRecord(sokoban?.CompletedLevelIds.Length ?? 0);
                }
            }
            else SetSokobanRecord(0);
        }

        private static T ReadCatalog<T>(string path, Func<string, T> parse) where T : class
        {
            try
            {
                var asset = Resources.Load<TextAsset>(path);
                if (asset != null) return parse(asset.text);
                Debug.LogWarning("Lobby record catalog missing: " + path);
            }
            catch (Exception error) { Debug.LogWarning("Lobby record catalog " + path + ": " + error.Message); }
            return null;
        }

        private static bool HasRecord(string directory, string filename)
        {
            string path = Path.Combine(directory, filename);
            return File.Exists(path) || File.Exists(path + ".bak");
        }

        private void SetJumpRecord(long best)
        {
            lobbyView?.SetRecord("jump", "你的最高纪录 " + best, "最高 " + best + " 分");
        }

        private void SetSheepRecord(long completed, long best)
        {
            lobbyView?.SetRecord("sheep", "通关 " + completed + " 次 · 无尽最高 " + best, "已通关 " + completed + " 次");
        }

        private void SetSudokuRecord(int completed, int beginner, int easy, int medium, int hard)
        {
            lobbyView?.SetRecord("sudoku", SudokuSummary(completed,
                beginner, easy,
                medium, hard), "已完成 " + completed + " 关");
        }

        private void SetMinesweeperRecord(long completed)
        {
            lobbyView?.SetRecord("minesweeper", completed == 0 ? "首击安全 · 三档挑战" : "累计胜局 " + completed + " · 三档独立纪录", completed == 0 ? "首击安全 · 三档挑战" : "累计胜局 " + completed);
        }

        private void SetSlidingPuzzleRecord(long completed)
        {
            lobbyView?.SetRecord("sliding-puzzle", "自由拼图 / 解锁闯关 · 已完成 " + completed + "/18 关", "已完成 " + completed + " 关");
        }

        private void SetLinkMatchRecord(long completed)
        {
            lobbyView?.SetRecord("link-match", completed == 0
                    ? "轻松 / 挑战 · 五档棋盘"
                    : "已完成 " + completed + "/" + (LinkMatchLevel.Count * 2) + " 关 · 轻松 / 挑战", completed == 0 ? "轻松 / 挑战" : "已完成 " + completed + " 关");
        }

        private void SetSokobanRecord(long completed)
        {
            lobbyView?.SetRecord("sokoban", "已完成 " + completed + "/108 关 · 随时撤回", "已完成 " + completed + " 关");
        }

        private void SetSnakeRecord(int best, int completed)
        {
            lobbyView?.SetRecord("snake","最高分 "+best+" · 闯关 "+completed+"/12",
                "最高 "+best+" 分 · "+completed+"/12 关");
        }
    }
}

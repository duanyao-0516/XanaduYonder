using UnityEngine;
using XanaduYonder.Runtime.Sudoku;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private SudokuPage sudokuPage;

        private bool BuildSudoku()
        {
            var root = UiFactory.Rect(frame, "Sudoku page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<SudokuPage>();
                page.Initialize(root, ShowLobby, OpenSettings,
                    () => activePage == Page.Sudoku && modal == null && !paused && focused,
                    () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus);
                page.Changed += RefreshSudokuRecord;
                page.gameObject.SetActive(false);
                sudokuPage = page;
            });
        }

        private void RefreshSudokuRecord()
        {
            if (sudokuPage != null) SetSudokuRecord(sudokuPage.CompletedCount, sudokuPage.CompletedCountForDifficulty(0), sudokuPage.CompletedCountForDifficulty(1), sudokuPage.CompletedCountForDifficulty(2), sudokuPage.CompletedCountForDifficulty(3));
        }

        private void EnterSudoku()
        {
            if (!CanEnterFromLobby()) return;
            if (sudokuPage == null && !BuildSudoku()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(true);
            SetActivePage(Page.Sudoku); sudokuPage.Enter();
        }

        private static string SudokuSummary(int completed, int beginner, int easy, int medium, int hard)
        {
            return "已完成 " + completed + "/2000 · 入门 " + beginner + " · 简单 " + easy +
                " · 中等 " + medium + " · 困难 " + hard;
        }
    }
}

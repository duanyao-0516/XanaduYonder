using System;
using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Sudoku;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.Sudoku;

namespace XanaduYonder.EditorTools
{
    public static partial class MiniGameUiChecks
    {
        private static void CheckSudokuDialogBranches(Fixture f, SudokuPage page, SudokuPuzzle puzzle)
        {
            GameObject Dialog() => Get<GameObject>(page, "dialog");
            void Capture(string slug, string expectedTitle)
            {
                Require(Dialog() != null && Dialog().GetComponentsInChildren<Text>().Any(label => label.text == expectedTitle),
                    "Sudoku renders the production dialog " + expectedTitle);
                var sheet = Dialog().GetComponentInChildren<DialogSheetLayout>();
                var panel = sheet != null ? sheet.Content : (RectTransform)Dialog().transform.Find("Sudoku dialog");
                var actions = panel.GetComponentsInChildren<DialogMenuButton>().Where(button => button.ActionGroup != null)
                    .Select(button => (RectTransform)button.transform)
                    .OrderByDescending(action => action.anchoredPosition.y).ToArray();
                var body = (RectTransform)panel.Find("Reading area");
                float bottomInset = panel.rect.height + actions.Last().anchoredPosition.y - actions.Last().rect.height;
                float topInset = -panel.GetComponentInChildren<Text>().rectTransform.anchoredPosition.y;
                Require(Mathf.Abs(topInset - bottomInset) < .5f && bottomInset >= 24 && bottomInset <= 36,
                    expectedTitle + " reserves matching top and bottom margins around its actual actions");
                float bodyToAction = -actions[0].anchoredPosition.y + body.anchoredPosition.y - body.rect.height;
                Require(bodyToAction >= 16 && bodyToAction <= 32, expectedTitle + " places its first action next to the reading area");
                var scroll = body.GetComponent<ScrollRect>();
                if (slug == "rules-selection") Require(scroll != null && scroll.content.rect.height > body.rect.height,
                    "The full Sudoku rules remain scrollable above their action");
                if (scroll == null) Require(Mathf.Abs(body.rect.height - Mathf.Ceil(body.GetComponentInChildren<Text>().preferredHeight)) < 1,
                    expectedTitle + " allocates only the measured short reading height");
                f.Capture("sudoku-dialog-" + slug);
            }
            void Click(string caption) => f.Click((RectTransform)FindCaption(Dialog().transform, caption).transform);
            void Outside(string state, Func<bool> check) => DialogScreenshotAudit.TapBackdrop(Dialog().transform, state, check);
            void ClickToolsHint() => f.Click((RectTransform)Get<Button>(page, "hintButton").transform);
            SudokuSession StartFresh()
            {
                Invoke(page, "StartLevel", puzzle, true);
                return Get<SudokuSession>(page, "session");
            }

            var session = StartFresh();
            var game = Get<GameObject>(page, "gameRoot");
            f.Click((RectTransform)Icon(game.transform, UiIconKind.Restart).transform);
            Capture("restart-playing", "重新开始这一局？");
            Outside("保留正在填写的原题", () => Dialog() == null && !session.Paused && session.Game.Puzzle.Id == puzzle.Id);
            f.Click((RectTransform)Get<Button>(page, "pauseButton").transform);
            var pause = Dialog();
            var privacy = pause.GetComponentInChildren<DialogSheetLayout>();
            Require(privacy != null && pause.GetComponent<Image>().color.a == 1, "The Sudoku board is concealed from the first opening frame.");
            privacy.AdvanceMotion(DialogSheetLayout.TransitionDuration * .5f);
            Require(pause.GetComponent<Image>().color.a == 1, "No digits show through the moving privacy sheet.");
            Capture("pause", "已暂停");
            Outside("恢复同一局", () => Dialog() == null && !session.Paused && session.Game.Puzzle.Id == puzzle.Id);
            f.Click((RectTransform)Get<Button>(page, "pauseButton").transform);
            Click("重开");
            Capture("restart-paused", "重新开始这一局？");
            Outside("返回不透明暂停面板", () => session.Paused && Dialog() != null && Dialog().GetComponent<Image>().color.a == 1);
            Click("继续");

            var profile = Get<SudokuProfile>(page, "profile");
            profile.Capture(session.Export());
            Invoke(page, "ReturnToSelection");
            var selection = Get<GameObject>(page, "selectionRoot");
            f.Click((RectTransform)Icon(selection.transform, UiIconKind.Book).transform);
            Capture("rules-selection", "数独玩法");
            Outside("返回原关卡列表", () => Dialog() == null && selection.activeInHierarchy);
            f.Click((RectTransform)Get<Button[]>(page, "levelButtons")[1].transform);
            Capture("replace-level", "替换这个难度的对局？");
            Outside("保留旧题与关卡列表", () => Dialog() == null && selection.activeInHierarchy &&
                profile.GetSlot(puzzle.Difficulty).Game.Puzzle.Id == puzzle.Id);

            session = StartFresh();
            int cell = Array.FindIndex(puzzle.Givens, digit => digit == 0);
            Invoke(page, "Pick", cell);
            Invoke(page, "Number", puzzle.Solution[cell] % 9 + 1);
            ClickToolsHint();
            Capture("hint-error-cell", "先处理红色数字");
            Outside("回到出错的格子，保留提示次数", () => Dialog() == null &&
                session.Controls.SelectedCell == cell && session.Game.HintsRemaining == 3);

            session = StartFresh();
            ClickToolsHint();
            Capture("hint-request", "查看一步解题帮助");
            Outside("取消后保留全部提示次数", () => Dialog() == null && session.Game.HintsRemaining == 3);
            ClickToolsHint();
            bool sawLoading = false;
            void CaptureLoading(Graphic overlay)
            {
                if (overlay.gameObject != Dialog() ||
                    !overlay.GetComponentsInChildren<Text>().Any(label => label.text == "正在推导下一步")) return;
                // A fast solver can finish before StartCoroutine first yields. Observe the complete
                // production loading card when the overlay binds its input, before starting that coroutine.
                Capture("hint-computing", "正在推导下一步");
                Outside("取消推导，原题与次数不变", () => Dialog() == null && session.CurrentHint == null &&
                    session.Game.HintsRemaining == 3 && Get<CancellationTokenSource>(page, "hintCancellation") == null);
                sawLoading = true;
            }
            DialogOutsideTap.Bound += CaptureLoading;
            try { Click("查看提示"); }
            finally { DialogOutsideTap.Bound -= CaptureLoading; }
            Require(sawLoading, "The solver shows its cancellable loading dialog");
            Require(Get<Coroutine>(page, "hintRoutine") == null, "Closing the pending hint prevents late solver delivery.");

            session = StartFresh();
            var failedRequest = session.BeginHint(-1);
            var failure = Task.FromException<SudokuHint>(new InvalidOperationException("Editor test of failed hint computation"));
            var failed = (IEnumerator)Invoke(page, "WaitForHint", failure, session, failedRequest, new CancellationTokenSource());
            Require(!failed.MoveNext(), "The completed failure follows the production solver failure path");
            Capture("hint-failure", "暂时未能生成提示");
            Outside("留在盘面且不扣次", () => Dialog() == null && session.Game.HintsRemaining == 3);

            for (int use = 0; use < 3; use++)
            {
                bool direct = use == 1;
                var request = session.BeginHint(-1);
                Require(request != null, "A fresh board revision accepts a new hint");
                var hint = SudokuHintEngine.Find(request.Puzzle, request.Values, request.PreferredCell,
                    CancellationToken.None, direct ? 0 : -1);
                Require(hint != null && hint.IsDirect == direct && session.AcceptHint(request, hint),
                    "The Sudoku engine and session accept the requested hint presentation");
                Invoke(page, "Refresh");
                ClickToolsHint();
                if (use < 2)
                {
                    string kind = direct ? "direct" : "logical";
                    Capture("hint-" + kind, "一步解题提示");
                    Outside("回到原盘并保留同一条未揭晓提示", () => Dialog() == null && session.CurrentHint != null &&
                        !session.CurrentHint.Revealed && session.Game.HintsRemaining == 2 - use);
                    ClickToolsHint();
                    Click(direct ? "直接揭晓这一格" : "揭晓");
                    Capture("hint-reveal-" + kind, "显示这一格的答案？");
                    Outside("返回同一条未揭晓的解释", () => Dialog() != null && session.CurrentHint != null && !session.CurrentHint.Revealed);
                    Click(direct ? "直接揭晓这一格" : "揭晓");
                    Click("揭晓");
                    Capture("hint-revealed-" + kind, "一步解题提示");
                    Outside("保留已揭晓的提示和扣次", () => Dialog() == null && session.CurrentHint != null &&
                        session.CurrentHint.Revealed && session.Game.HintsRemaining == 2 - use);
                    ClickToolsHint();
                }
                Click("填入这一格");
                Require(session.Game.IsCorrect(hint.Cell) && session.Game.HintsRemaining == 2 - use,
                    "Applying an accepted hint fills its cell without a second charge");
            }
            ClickToolsHint();
            Capture("hint-exhausted", "提示已用完");
            Outside("回到同一局，剩余次数为零", () => Dialog() == null && session.Game.HintsRemaining == 0);
        }
    }
}

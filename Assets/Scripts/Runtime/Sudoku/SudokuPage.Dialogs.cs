using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Sudoku;

namespace XanaduYonder.Runtime.Sudoku
{
    internal sealed partial class SudokuPage
    {
        private RectTransform ShowDialog(string title, string message, string primary, Action primaryAction,
            string secondary = null, Action secondaryAction = null, bool opaque = false,
            string more = null, Action moreAction = null, Action outsideAction = null, bool decision = false, bool rules = false)
        {
            CloseDialog();
            // Disable navigation as well as pointer input behind the modal.
            if (gameInput != null) gameInput.interactable = false;
            if (selectionInput == null) selectionInput = selectionRoot.AddComponent<CanvasGroup>();
            selectionInput.interactable = false;
            var overlay = UiFactory.Panel(root, "Sudoku dialog overlay", 0, 0, 720, 1320,
                opaque ? UiFactory.Paper : DialogUi.Scrim, false);
            UiFactory.Stretch(overlay.rectTransform); overlay.raycastTarget = true; dialog = overlay.gameObject;
            DialogBackdrop.CoverCanvas(overlay);
            overlay.gameObject.AddComponent<DialogFocusScope>().BlockBackground(root);
            DialogTypography.Attach(overlay);
            const float inset = 32, width = 532, bodyTop = 98, bodyGap = 16, actionHeight = 88, actionGap = 12;
            int count = 1 + (secondary == null ? 0 : 1) + (more == null ? 0 : 1);
            float footerHeight = count * actionHeight + (count - 1) * actionGap + inset;
            float maxHeight = Mathf.Min(900, overlay.rectTransform.rect.height - 2 * inset);
            float maxBodyHeight = Mathf.Max(40, maxHeight - bodyTop - bodyGap - footerHeight);
            var panel = DialogCorners.Panel(overlay.transform, "Sudoku dialog", 0, 0, 596, maxHeight, DialogUi.Surface, DialogCorners.Surface).rectTransform;
            panel.GetComponent<Image>().raycastTarget = true;
            UiFactory.Center(panel);
            var heading = UiFactory.Label(panel, title, inset, inset, width, 60, 32, UiFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var body = DialogUi.ScrollText(panel, message, inset, bodyTop, width, maxBodyHeight, 24, fitHeight: true, heading: heading);
            var actions = new DialogActionGroup(panel, inset, 0, width, actionHeight, actionGap);
            if (more != null) actions.Add(more, () => { CloseDialog(); moreAction(); });
            actions.Add(primary, () => { CloseDialog(); primaryAction?.Invoke(); }, true);
            if (secondary != null) actions.Add(secondary, () => { CloseDialog(); secondaryAction?.Invoke(); });
            dismissDialog = () => { CloseDialog(); if (secondaryAction != null) secondaryAction(); else primaryAction?.Invoke(); };
            if (!decision) DialogSheetLayout.Present(panel);
            body.GetComponentInParent<DialogReadingArea>().FitCard(actions, bodyGap, inset);
            DialogOutsideTap.Bind(overlay, () =>
            {
                if (outsideAction == null) { dismissDialog?.Invoke(); return; }
                CloseDialog();
                outsideAction();
            });
            if (rules) DialogReadingHeader.Attach(panel, body, heading);
            return panel;
        }
        private void CloseDialog()
        {
            if (gameInput != null) gameInput.interactable = true;
            if (selectionInput != null) selectionInput.interactable = true;
            if (dialog != null) { DialogSheetLayout.Release(dialog); dialog = null; }
            dismissDialog = null;
        }
        public void Back() { HandleSystemBack(null); }

        public void HandleSystemBack(Func<bool> confirmExit)
        {
            if (difficultyDropdown.IsExpanded) { difficultyDropdown.HideIfExpanded(); return; }
            if (dialog != null) { dismissDialog?.Invoke(); return; }
            BackExitConfirmation.Navigate(confirmExit, returnLobby, choosing ? null : (Action)ReturnToSelection);
        }
        private void Pause()
        {
            if (!visible || choosing) return;
            session.Pause(); CancelHint(); ClearFlash(); Save(); ShowPause();
        }
        private void ShowPause()
        {
            void Resume()
            {
                if (!session.Foreground) { ShowPause(); return; }
                session.Resume(); Refresh(); CheckEndState();
            }
            ShowDialog("已暂停", "计时已停止。", "继续", Resume, "返回关卡", ReturnToSelection, true, "重开", ConfirmRestart, Resume);
        }
        private void ConfirmRestart()
        {
            if (!visible || choosing) return;
            CancelHint();
            bool paused = session.Paused;
            ShowDialog("重新开始这一局？", "回到本题最初的盘面，清空填写与草稿。\n\n错误、计时和三次提示重新开始；历史通关记录保留。", "重新开始", () => StartLevel(session.Game.Puzzle, true),
                "取消", () => { if (paused) ShowPause(); else CheckEndState(); }, paused, decision: true);
        }
        private void ShowRules()
        {
            if (!visible || dialog != null || !acceptsInput() || !session.Foreground) return;
            difficultyDropdown.HideIfExpanded();
            bool resume = !choosing && !session.Paused;
            if (!choosing) { session.Pause(); CancelHint(); ClearFlash(); Save(); }
            ShowDialog("数独玩法", "基础规则\n每行、每列及每个九宫格中，1–9 各出现一次。每道题都有唯一解，不包含特殊变体。\n\n进度与按钮\n顶部的两个数为已填写格数 / 剩余空格数；只统计可填写的格子，错误数字计入已填写，铅笔草稿不计入。数字按钮下方的数值表示该数字还需正确填写的个数。工具依次为撤回、橡皮、铅笔和铃铛提示；铅笔按钮变为深绿色时表示已开启，铃铛旁是剩余提示次数。\n\n填写与高亮\n普通模式先选格，再选数字。选中格子的行、列和宫会变深；点击已有数字，可查看相同的数字与候选。题目给出的数字不可修改，你填写的正确数字也能擦除、替换和撤回。\n\n铅笔草稿\n开启铅笔模式时输入小候选数字，再点一次即可取消。与行、列、宫已有数字冲突的候选无法写入，红色闪动三次但不计错误。填入正确数字后，会自动删除同行、同列、同宫中的对应候选。橡皮可清空该格的候选。“快速”左侧的闪电铅笔可一次填全所有空格的合法候选，图标旁显示库存。初始赠送 1 支，每次通关再获得 1 支。撤回只恢复盘面。\n\n快速输入\n打开快速模式后先选数字，再连续点空格；已有数字不会被覆盖。某个数字全部填对后，自动跳到下一个待填数字，9 之后从 1 开始。点击已填完的数字仍可查看它在盘面上的位置。快速模式也可以配合铅笔使用。\n\n错误与提示\n正式填数出错会标红，累计 3 次结束本局。每局有 3 次提示，先定位并解释，必要时可以揭晓或填入一格；同一条提示重复查看不扣次。撤回不会退还错误或提示次数。\n\n难度与进度\n难度按解题需要的逻辑技巧划分，不按空格多少。每档 500 关，每个难度最多保存 1 场未完成对局；切换难度会保留其他对局。同一难度另开一关，会先确认替换。\n\n暂停与保存\n离开对局、切到后台或查看本页会停止计时。暂停时盘面被遮住；进度、草稿和已使用提示会自动保存。",
                choosing ? "返回关卡" : "返回对局", () => {
                    if (choosing) return;
                    if (!session.Foreground) { ShowPause(); return; }
                    if (resume) { session.Resume(); Refresh(); CheckEndState(); }
                    else ShowPause();
                }, rules: true);
        }
        public void CheckEndState()
        {
            if (!visible || choosing || session == null || dialog != null || !session.Foreground || session.Paused || resultDismissed) return;
            if (session.Game.Phase == SudokuPhase.Playing) return;
            CancelHint(); Save();
            var ended=session;var results=ResultPresentation.For(this,root);
            if(!results.Gate(ended,()=>visible&&!choosing&&session==ended&&dialog==null&&session.Foreground&&!session.Paused,
                ()=>{resultDismissed=false;CheckEndState();}))return;
            var puzzle = session.Game.Puzzle;
            bool won = session.Game.Phase == SudokuPhase.Won;
            string message = Difficulties[puzzle.Difficulty] + " · 第 " + puzzle.Level + " 关\n用时 " + FormatTime(session.ElapsedSeconds) +
                "\n错误 " + session.Game.Errors + "/3  ·  已用提示 " + (3 - session.Game.HintsRemaining) + "/3\n\n" +
                (won ? "获得魔法铅笔 ×1。" : "已累计三次错误，本局结束。\n重新挑战会重置本局。 ");
            void PresentResult()
            {
                string more = won && puzzle.Level < 500 ? "更多操作" : won ? "重玩" : "关卡";
                void OpenMore()
                {
                    if (!won) { ReturnToSelection(); return; }
                    if (puzzle.Level == 500) { StartLevel(puzzle, true); return; }
                    ShowDialog("本局操作", Difficulties[puzzle.Difficulty] + " · 第 " + puzzle.Level + " 关",
                        "重玩", () => StartLevel(puzzle, true), "返回结算", PresentResult, more: "关卡", moreAction: ReturnToSelection);
                }
                ShowDialog(won ? "恭喜通关" : "本局结束", message,
                    won ? puzzle.Level < 500 ? "下一关" : "返回关卡" : "重新挑战", () =>
                    {
                        if (won && puzzle.Level == 500) ReturnToSelection();
                        else StartLevel(won ? catalog.Get(puzzle.Difficulty, puzzle.Level + 1) : puzzle, true);
                    }, "查看盘面", () => results.Inspect(() => { resultDismissed = true; CloseDialog(); Refresh(); }),
                    more: more, moreAction: OpenMore);
            }
            PresentResult();
        }

        private void OpenHint()
        {
            if (!Interactive) return;
            ClearFlash(); inspectionDigit = 0; Refresh();
            int error = session.FirstError();
            if (error >= 0)
            {
                session.Controls.SelectedCell = error; Refresh();
                ShowDialog("先处理红色数字", "请先用橡皮擦除盘面中的红色数字，再查看解题提示。\n\n这次提醒不消耗提示次数。", "知道了", () => { }); return;
            }
            if (session.CurrentHint != null) { ShowHintCard(); return; }
            if (session.Game.HintsRemaining == 0)
            { ShowDialog("提示已用完", "本局的三次提示已经使用完毕。\n可以继续用候选草稿推导，或重新挑战这一关。", "继续思考", () => { }); return; }
            ShowDialog("查看一步解题帮助", "首次展示这条帮助会使用 1 次提示。\n\n定位、解题解释和填入这一格合计一次；同一盘面重新查看不重复扣次。\n\n当前剩余 " + session.Game.HintsRemaining + " 次。",
                "查看提示", StartHint, "取消", () => { }, decision: true);
        }
        private void StartHint()
        {
            CancelHint();
            var owner = session; var request = owner.BeginHint(owner.Controls.SelectedCell);
            if (request == null) { Refresh(); return; }
            var cancellation = new CancellationTokenSource(); hintCancellation = cancellation;
            var token = cancellation.Token;
            var task = Task.Run(() => SudokuHintEngine.Find(request.Puzzle, request.Values, request.PreferredCell, token, 200), token);
            task.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            ShowDialog("正在推导下一步", "正在分析当前盘面，稍等片刻。\n取消不会消耗提示次数。", "取消", () => { CancelHint(); Refresh(); });
            if (hintCancellation == cancellation)
                hintRoutine = StartCoroutine(WaitForHint(task, owner, request, cancellation));
        }
        private IEnumerator WaitForHint(Task<SudokuHint> task, SudokuSession owner, SudokuHintRequest request, CancellationTokenSource cancellation)
        {
            while (!task.IsCompleted) yield return null;
            hintRoutine = null;
            bool cancelled = cancellation.IsCancellationRequested;
            if (hintCancellation == cancellation) hintCancellation = null;
            cancellation.Dispose();
            if (cancelled || task.IsCanceled || owner != session || !visible || choosing) yield break;
            CloseDialog();
            if (task.IsFaulted)
            {
                Debug.LogWarning("Sudoku hint failed: " + task.Exception);
                ShowDialog("暂时未能生成提示", "本次没有消耗次数，请稍后重试。", "知道了", () => { }); yield break;
            }
            if (!owner.AcceptHint(request, task.Result)) { Refresh(); yield break; }
            Save(); Refresh(); ShowHintCard();
        }
        private void CancelHint()
        {
            session?.CancelHint();
            if (hintCancellation != null) { hintCancellation.Cancel(); hintCancellation.Dispose(); hintCancellation = null; }
            if (hintRoutine != null) { StopCoroutine(hintRoutine); hintRoutine = null; }
        }
        private void ShowHintCard()
        {
            var help = session.CurrentHint;
            if (help == null || !session.CanPlay) return;
            string location = "第 " + (help.Cell / 9 + 1) + " 行，第 " + (help.Cell % 9 + 1) + " 列";
            string text = "技巧：" + help.Technique + "\n\n" + help.Explanation;
            if (help.Revealed) text = location + " 可以填写 " + help.Digit + "。\n\n" + text;
            text += "\n\n本条帮助已计入使用次数；查看和应用不再扣次。";
            bool needReveal = help.IsDirect && !help.Revealed;
            Action reveal = () => ShowDialog("显示这一格的答案？", "将显示 " + location + " 的正确数字。\n不会额外消耗提示次数。", "揭晓", () => {
                session.RevealHint(); Save(); ShowHintCard();
            }, "返回解释", ShowHintCard, decision: true);
            ShowDialog("一步解题提示", text, needReveal ? "直接揭晓这一格" : "填入这一格", () => {
                if (needReveal) reveal();
                else { inspectionDigit = 0; Move(session.ApplyHint()); }
            }, "继续思考", () => { Refresh(); }, more: !help.Revealed && !needReveal ? "揭晓" : null, moreAction: reveal);
            RenderBoard(help.Evidence);
        }
    }
}

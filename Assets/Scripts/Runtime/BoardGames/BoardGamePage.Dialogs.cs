using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Core.BoardGames;

namespace XanaduYonder.Runtime.BoardGames
{
    internal sealed partial class BoardGamePage
    {
        private Action dismissSheet;
        private DialogSheetLayout activeSheet;
        private RectTransform settingsBody;
        private bool confirmSettingsUndo, showSettingsResult, showSetupInSettings;
        private float settingsPosition = 1;

        private void DrawPanel()
        {
            var block = DialogUi.ModalOverlay(view, "Board modal backdrop");
            if (panel == PanelKind.Setup || panel == PanelKind.Settings || panel == PanelKind.Lessons || panel == PanelKind.Rules || panel == PanelKind.Result)
            {
                const float sheetWidth = 540;
                Action back = panel == PanelKind.Result ? () => result.Inspect(ClosePanelImmediately) : (Action)ClosePanelImmediately;
                var body = DialogSheetLayout.Create(block, "Board modal sheet", sheetWidth, 540, back);
                activeSheet = body.GetComponentInParent<DialogSheetLayout>();
                dismissSheet = DialogSheetLayout.AfterClose(body, back);
                switch (panel)
                {
                    case PanelKind.Setup:
                        settingsBody = body;
                        DrawSetupSheet();
                        break;
                    case PanelKind.Settings:
                        settingsBody = body;
                        DrawSettings();
                        break;
                    case PanelKind.Lessons: DrawLessonDirectory(body, sheetWidth); break;
                    case PanelKind.Rules: DrawRules(body, sheetWidth); break;
                    case PanelKind.Result: DrawResult(body, sheetWidth); break;
                }
                return;
            }
            float width = Mathf.Min(644, ContentWidth);
            const float height = 340;
            DialogOutsideTap.Bind(block, ClosePanelImmediately);
            var surface = DialogCorners.Panel(block.transform, "Board modal sheet", (Width - width) * .5f,
                (Height - height) * .5f, width, height, DialogUi.Surface, DialogCorners.Surface);
            surface.raycastTarget = true;
            var sheet = surface.rectTransform;
            switch (panel)
            {
                case PanelKind.Replace:
                    DialogTitle(sheet, width, "开始新一局？");
                    string replacement = store.ProtectDamaged ? "确认后，该棋种将开始新的存档。" :
                        profile.Matches.ContainsKey(draft.Slot) ? "新局会替换同模式的棋局。其他模式仍可继续。" : "";
                    if (HasFormationProgress) replacement = "当前布阵将清空。" + replacement;
                    DialogText(sheet, width, 108, 92, replacement);
                    DialogPair(sheet, width, height, "取消", ClosePanel, "确认新局", BeginNew);
                    break;
                case PanelKind.Promote:
                    DialogTitle(sheet, width, "选择升变棋子");
                    string[] names = { "", "", "马", "象", "车", "后" };
                    var pieces = new DialogActionGroup(sheet, 26, 112, width - 52, 86, 8, columns: promotions.Length);
                    for (int i = 0; i < promotions.Length; i++)
                    {
                        BoardMove move = promotions[i];
                        pieces.Add(names[move.Choice], () =>
                        {
                            panel = PanelKind.None;
                            pendingMove = move;
                            Commit(move);
                        }, i == 0);
                    }
                    new DialogActionGroup(sheet, 26, height - 101, width - 52, 75).Add("取消", ClosePanel);
                    break;
                case PanelKind.Leave:
                    DialogTitle(sheet, width, "棋局尚未保存");
                    DialogText(sheet, width, 108, 90, "可重试保存，也可以直接返回大厅。");
                    DialogPair(sheet, width, height, "直接返回", leave, "重试保存", () =>
                    {
                        Save();
                        if (!saveFailed) leave(); else ClosePanel();
                    });
                    break;
            }
        }

        private string ResultSummary => match.Position.Status + " · 共 " + match.MoveCount + " 手";

        private void DrawResult(RectTransform body, float width)
        {
            DialogTitle(body, width, Outcome());
            var rows = new DialogSheetSections(body, 96, 30, 66, 8);
            rows.Body(ResultSummary);
            var actions = rows.ActionGroup(CanReplay ? 3 : 2);
            if (CanReplay) actions.Add("复盘本局", DialogSheetLayout.AfterClose(body, StartReplay));
            actions.Add("回看棋盘", ClosePanel);
            actions.Add("再来一局", DialogSheetLayout.AfterClose(body, () => { panel = PanelKind.None; OpenSetup(); }), true);
            rows.Finish();
        }

        private void DrawSetupSheet()
        {
            var body = settingsBody;
            DialogTitle(body, 540, "开局设置");
            var rows = new DialogSheetSections(body, 96, 30, 66, 8);
            DrawSetupOptions(rows, body, "取消", ClosePanel);
            rows.Finish();
        }

        private void DrawSetupOptions(DialogSheetSections rows, RectTransform sheet, string cancelLabel, Action cancel)
        {
            void RefreshOptions() { if (panel == PanelKind.Settings) DrawSettings(); else RedrawSetupSheet(); }
            void Choices(string title, string[] options, int selected, Action<int> select)
            {
                rows.Heading(title);
                const float height = 66;
                DialogChoices.Create(sheet, title + "选项", rows.Inset, rows.Reserve(height), rows.Width, height,
                    options, selected, select, 19);
            }
            Choices("对战模式", new[] { "人机对战", "本地双人" }, draft.Local ? 1 : 0, choice =>
            {
                bool local = choice == 1;
                int seats = local || game != BoardGameId.Checkers ? 2 : profile.Options.Seats;
                draft = new BoardMatchOptions(local, draft.Difficulty, seats);
                RefreshOptions();
            });
            if (!draft.Local)
            {
                Choices("电脑难度", new[] { "简单", "普通", "困难" }, (int)draft.Difficulty, choice =>
                {
                    draft = new BoardMatchOptions(false, (BoardDifficulty)choice, draft.Seats, draft.Human);
                    RefreshOptions();
                });
                rows.Body(DifficultyHint(game, draft.Difficulty));
                if (game == BoardGameId.Checkers)
                {
                    Choices("电脑人数", new[] { "1 台", "2 台", "3 台", "5 台" }, Array.IndexOf(BoardCatalog.CheckersSeats, draft.Seats), choice =>
                    {
                        draft = new BoardMatchOptions(false, draft.Difficulty, BoardCatalog.CheckersSeats[choice]);
                        RefreshOptions();
                    });
                }
                string[] sides = game == BoardGameId.Checkers ? Enumerable.Range(1, draft.Seats).Select(i => i.ToString()).ToArray() :
                    game == BoardGameId.Chess ? new[] { "白方", "黑方" } : game == BoardGameId.Army ? new[] { "红方", "绿方" } : new[] { "红方", "黑方" };
                Choices(game == BoardGameId.Checkers ? "你的席位" : "你的执棋", sides, draft.Human,
                    choice => draft = new BoardMatchOptions(false, draft.Difficulty, draft.Seats, choice));
            }
            else if (HasOpposingSeatLabels)
                Choices("双人棋盘方向", new[] { "固定方向", "随回合翻转" }, draft.Flip ? 1 : 0,
                    choice => draft = new BoardMatchOptions(true, draft.Difficulty, 2, 0, choice == 1));
            else rows.Body(game == BoardGameId.Army ? "两位玩家依次秘密布阵，换手时遮住整盘。" : "两位玩家从对角营出发。");
            var actions = rows.ActionGroup(2);
            actions.Add(game == BoardGameId.Army ? "开始布阵" : "开始对弈", DialogSheetLayout.AfterClose(sheet, RequestNew), true);
            actions.Add(cancelLabel, cancel);
        }

        private void RedrawSetupSheet()
        {
            float position = activeSheet.NormalizedPosition;
            string focus = FocusedRow(settingsBody);
            ClearRows(settingsBody);
            DrawSetupSheet();
            activeSheet.NormalizedPosition = position;
            RestoreFocusedRow(settingsBody, focus);
        }

        private static void ClearRows(RectTransform sheet)
        {
            for (int index = sheet.childCount - 1; index >= 0; index--)
            {
                var previous = sheet.GetChild(index).gameObject;
                previous.SetActive(false);
                previous.transform.SetParent(null, false);
                Destroy(previous);
            }
        }

        private void DrawSettings()
        {
            const float width = 540;
            var sheet = settingsBody;
            var layout = sheet.GetComponentInParent<DialogSheetLayout>();
            string focused = FocusedRow(sheet);
            if (sheet.childCount > 0) settingsPosition = layout.NormalizedPosition;
            ClearRows(sheet);
            DialogTitle(sheet, width, "对局设置");
            var rows = new DialogSheetSections(sheet, 96, 30, 66, 8);
            rows.Heading("落子与显示");
            bool immediate = !profile.ConfirmBoardMove;
            Text moveHelp = null;
            rows.Switch("单击落子", immediate, enabled =>
            {
                profile.ConfirmBoardMove = !enabled;
                ClearDraft();
                moveHelp.text = MoveHelp(enabled);
                SaveSettings();
            });
            moveHelp = rows.Body(MoveHelp(immediate), 19);
            rows.Switch("显示提示按钮", profile.HintsEnabled, _ => ToggleHints());
            rows.Switch("显示棋盘坐标", profile.ShowCoordinates, value => { profile.ShowCoordinates = value; SaveSettings(); });
            if (game == BoardGameId.Chess)
                rows.Switch("显示棋子汉字", profile.ShowChessNames, value => { profile.ShowChessNames = value; SaveSettings(); });
            rows.Heading("声音与触感");
            DialogUi.FeedbackSwitches(sheet, rows.Inset, rows.Reserve(66), rows.Width, 66, 14, sound(), haptics(),
                value => SetFeedback(true, value), value => SetFeedback(false, value));
            if (feedbackSaveFailed)
            {
                rows.Body("声音和触感设置暂未保存", 19);
                rows.Action("重试保存", () => SetFeedback(lastFeedbackWasSound, lastFeedbackWasSound ? sound() : haptics()));
            }
            void Command(string title, Action execute, bool enabled = true)
            {
                rows.Action(title, DialogSheetLayout.AfterClose(sheet, execute), enabled: enabled);
            }
            rows.Heading("对局管理");
            if (showSetupInSettings)
            {
                rows.Heading("开局设置");
                DrawSetupOptions(rows, sheet, "取消开局", () => { showSetupInSettings = false; DrawSettings(); });
            }
            else rows.Action("新一局", OpenSetup);
            if (InMatch)
            {
                if (game != BoardGameId.Army)
                {
                    if (confirmSettingsUndo)
                    {
                        rows.Body("请由 " + match.SideName(match.Position.CurrentSide) + " 确认撤回上一手。");
                        rows.Action("保留棋局", () => { confirmSettingsUndo = false; DrawSettings(); });
                        Command("同意撤回", Undo);
                    }
                    else if (match.Options.Local)
                        rows.Action("悔棋", () => { confirmSettingsUndo = true; DrawSettings(); }, enabled: match.CanUndo);
                    else Command("悔棋", Undo, match.CanUndo);
                }
                if (match.Terminal)
                {
                    rows.Action(showSettingsResult ? "收起结算" : "查看结算", () =>
                    {
                        showSettingsResult = !showSettingsResult;
                        DrawSettings();
                    }).name = "Settings result disclosure";
                    if (showSettingsResult)
                    {
                        rows.Heading(Outcome());
                        rows.Body(ResultSummary);
                    }
                }
                else Command("暂停", Pause, !paused);
            }
            if (CanClaimDraw) Command("申请和棋", ClaimDraw);
            Command("新手教程", StartTutorial);
            rows.Heading("继续其他对局");
            var savedMatches = profile.Matches.OrderBy(pair => pair.Key).Select(pair => pair.Value).Where(saved => saved != match);
            bool hasOther = false;
            foreach (var saved in savedMatches)
            {
                hasOther = true;
                rows.Entry(Mode(saved.Options) + (saved.Terminal ? " · 已结束" : " · " + saved.MoveCount + " 手"),
                    DialogSheetLayout.AfterClose(sheet, () => { ActivateMatch(saved, true); Save(); Render(); }));
            }
            if (!hasOther) rows.Body("暂无其他可继续的对局。", 19);
            if (InMatch)
            {
                DrawInlineRecord(rows, sheet);
                string replayLabel = game == BoardGameId.Army && !match.Terminal ? "终局后复盘" : "复盘本局";
                Command(replayLabel, () => { settingsPosition = layout.NormalizedPosition; StartReplay(); }, CanReplay);
            }
            if (saveFailed) rows.Action("重试棋局保存", () => { Save(); Render(); });
            rows.Action("完成", ClosePanel, primary: true);
            rows.Finish();
            layout.NormalizedPosition = settingsPosition;
            RestoreFocusedRow(sheet, focused);
        }

        private static string FocusedRow(RectTransform sheet)
        {
            var selection = EventSystem.current?.currentSelectedGameObject;
            return selection != null && selection.transform.IsChildOf(sheet) ? selection.name : null;
        }

        private static void RestoreFocusedRow(RectTransform sheet, string focused)
        {
            var events = EventSystem.current;
            if (focused == null || events == null || events.alreadySelecting) return;
            var next = sheet.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == focused && button.IsInteractable());
            if (next != null) events.SetSelectedGameObject(next.gameObject);
        }

        private string MoveHelp(bool immediate)
        {
            if (!immediate) return "选中棋子和落点，再点同一落点确认。";
            return game == BoardGameId.Checkers ? "点可停的落点即结束本手。关闭可分段连跳。" : "选中棋子后，点一次合法落点即走棋。";
        }

        private void SaveSettings()
        {
            bool previous = saveFailed;
            Save();
            if (previous != saveFailed) DrawSettings();
        }

        private static void DialogTitle(Transform sheet, float width, string title, float inset = 27) =>
            UiFactory.Label(sheet, title, inset, 20, width - 2 * inset, 77, 38, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);

        private static void DialogText(Transform sheet, float width, float y, float height, string text) =>
            UiFactory.Label(sheet, text, 28, y, width - 56, height, 24, UiFactory.Ink, TextAnchor.UpperLeft);

        private static void DialogPair(Transform sheet, float width, float height, string left, Action first, string right, Action second)
        {
            var actions = new DialogActionGroup(sheet, 26, height - 107, width - 52, 80, 10, columns: 2);
            actions.Add(left, first);
            actions.Add(right, second, true);
        }

    }
}

using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Sudoku;

namespace XanaduYonder.Runtime.Sudoku
{
    internal sealed partial class SudokuPage : MonoBehaviour
    {
        private static readonly GameContentColumn ContentColumn = new GameContentColumn(UiFactory.DesignWidth, 36);
        private const string QuickHelpSeenKey = "sudoku.quick-input-help-seen";
        private SudokuCatalog catalog;
        private SudokuSession session;
        private SudokuProfileStore store;
        private SudokuProfile profile;
        private bool sessionStarted;
        private SudokuBoardView board;
        private RectTransform root;
        private GameObject gameRoot, selectionRoot, dialog;
        private CanvasGroup gameInput, selectionInput;
        private Action returnLobby, openSettings, dismissDialog;
        private Func<bool> acceptsInput, soundEnabled, hapticsEnabled;
        private Action<string> setStatus;
        private GameFeedback feedback;
        private Text remainingText, errorsText, difficultyText, timerText, tipText, quickLabel, hintLabel, magicPencilLabel;
        private float magicPencilStockWidth;
        private UiIconGraphic pencilIcon;
        private Button undoButton, eraseButton, pencilButton, magicPencilButton, hintButton, quickButton, pauseButton;
        private readonly Button[] digits = new Button[9];
        private readonly Text[] digitCounts = new Text[9];
        private bool visible, choosing = true, saveFailed, resultDismissed;
        private string warning;
        private float saveElapsed;
        private int inspectionDigit;
        private int[] flashCells;
        private bool flashOn;
        private Coroutine flashRoutine, hintRoutine;
        private CancellationTokenSource hintCancellation;
        private static readonly string[] Difficulties = { "入门", "简单", "中等", "困难" };
        public event Action Changed;
        public int CompletedCount { get { return profile == null ? 0 : profile.CompletedCount; } }
        public int CompletedCountForDifficulty(int difficulty)
        {
            if (difficulty < 0 || difficulty >= 4) throw new ArgumentOutOfRangeException(nameof(difficulty));
            return profile == null ? 0 : profile.CompletedCountForDifficulty(difficulty);
        }
        public string SaveError { get { return saveFailed ? warning : null; } }
        private bool Interactive { get { return visible && !choosing && dialog == null && acceptsInput() && session.CanPlay; } }

        public void Initialize(RectTransform parent, Action lobby, Action settings, Func<bool> canInput,
            Func<bool> sound, Func<bool> haptics, GameFeedback commonFeedback, Action<string> status)
        {
            root = parent; returnLobby = lobby; openSettings = settings; acceptsInput = canInput;
            soundEnabled = sound; hapticsEnabled = haptics; feedback = commonFeedback; setStatus = status;
            var text = Resources.Load<TextAsset>("Sudoku/puzzles");
            if (text == null) throw new InvalidOperationException("The offline Sudoku bank is missing.");
            catalog = SudokuCatalog.Parse(text.text);
            for (int d = 0; d < 4; d++) if (catalog.Count(d) != 500) throw new InvalidOperationException("The Sudoku bank requires 500 levels per difficulty.");
            store = new SudokuProfileStore(Application.persistentDataPath);
            profile = store.Load(out warning) ?? new SudokuProfile();
            for (int d = 0; d < 4; d++)
            {
                var slot = profile.GetSlot(d);
                if (slot != null && !Matches(catalog.Get(d, slot.Game.Puzzle.Level), slot.Game.Puzzle))
                {
                    warning = "有一场数独与内置题库不一致，已移除该对局；其他对局和通关记录保留。";
                    profile.Slots[d] = null;
                }
            }
            selectedDifficulty = profile.SelectedDifficulty;
            levelPage = profile.Pages[selectedDifficulty];
            var saved = profile.GetSlot(selectedDifficulty);
            sessionStarted = saved != null;
            // A board preview keeps rendering simple, but is never captured until explicitly started.
            if (saved == null) saved = profile.CreateGame(catalog.Get(selectedDifficulty, 1));
            session = new SudokuSession(saved, true, profile);
            BuildSelection();
        }

        private static bool Matches(SudokuPuzzle a, SudokuPuzzle b)
        {
            if (a == null || b == null || a.Id != b.Id) return false;
            for (int i = 0; i < 81; i++) if (a.Givens[i] != b.Givens[i] || a.Solution[i] != b.Solution[i]) return false;
            return true;
        }

        private void BuildGame()
        {
            var page = UiFactory.Rect(root, "Sudoku game", 0, 0, 720, 1320); UiFactory.Stretch(page); gameRoot = page.gameObject;
            gameInput = gameRoot.AddComponent<CanvasGroup>();
            var nav = UiFactory.Band(page, "Navigation", 0, 92, 0);
            var slots = ContentColumn.Navigation();
            UiFactory.NavigationButton(nav, UiIconKind.Back, ReturnToSelection, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Restart, ConfirmRestart, slots);
            var brand = UiFactory.Label(nav, "XANADU / YONDER", 210, 34, 300, 58, 19, UiFactory.Muted, TextAnchor.MiddleCenter);
            ResultPresentation.For(this, root).SetReopenSlot(
                UiFactory.Rect(nav, "Result review slot", 244, 34, 232, 58), brand);
            UiFactory.NavigationButton(nav, UiIconKind.Book, ShowRules, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Settings, () => { if (Interactive) { CancelHint(); CloseDialog(); openSettings(); } }, slots);
            var heading = UiFactory.Band(page, "Heading", 108, 70, .03f);
            UiFactory.Label(heading, "数独", ContentColumn.Inset, 0, 200, 70, 49, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Label(heading, "九宫之间，找到唯一。", 240, 10, 444, 58, 25, UiFactory.Muted, TextAnchor.MiddleRight);
            var stats = UiFactory.Band(page, "Progress", 194, 74, .12f);
            remainingText = UiFactory.Label(stats, "", 36, 0, 210, 36, 25, UiFactory.Ink);
            errorsText = UiFactory.Label(stats, "", 36, 36, 210, 34, 22, UiFactory.Muted);
            difficultyText = UiFactory.Label(stats, "", 245, 0, 230, 70, 24, UiFactory.Accent, TextAnchor.MiddleCenter);
            timerText = UiFactory.Label(stats, "", 480, 16, 126, 50, 25, UiFactory.Ink, TextAnchor.MiddleRight);
            pauseButton = UiFactory.Button(stats, "Ⅱ", 620, 10, 64, 58, Pause);
            var stage = UiFactory.Band(page, "Sudoku board band", 280, 648, .30f);
            board = new SudokuBoardView(UiFactory.Rect(stage, "Sudoku board", ContentColumn.Inset, 0, 648, 648), Pick);
            var inputMode = UiFactory.Band(page, "Input mode", 940, 72, .61f);
            tipText = UiFactory.Label(inputMode, "", 36, 0, 314, 72, 20, UiFactory.Muted);
            tipText.resizeTextForBestFit = true; tipText.resizeTextMinSize = 16; tipText.resizeTextMaxSize = 20;
            magicPencilButton = UiFactory.IconButton(inputMode, UiIconKind.MagicPencil, 362, 0, 162, 72, UseMagicPencil);
            magicPencilButton.name = "魔法铅笔";
            var magicIcon = magicPencilButton.GetComponentInChildren<UiIconGraphic>();
            var iconSize = magicIcon.gameObject.AddComponent<LayoutElement>();
            iconSize.minWidth = iconSize.preferredWidth = magicIcon.rectTransform.rect.width;
            magicPencilLabel = UiFactory.Label(magicPencilButton.transform, "", 0, 0, 0, 72, 22, UiFactory.Ink, TextAnchor.MiddleCenter);
            magicPencilLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var iconAndStock = magicPencilButton.gameObject.AddComponent<HorizontalLayoutGroup>();
            iconAndStock.childAlignment = TextAnchor.MiddleCenter;
            iconAndStock.padding = new RectOffset(8, 8, 0, 0);
            iconAndStock.spacing = 8;
            iconAndStock.childControlWidth = true;
            iconAndStock.childControlHeight = false;
            iconAndStock.childForceExpandWidth = false;
            iconAndStock.childForceExpandHeight = false;
            magicPencilStockWidth = magicPencilButton.image.rectTransform.rect.width - iconAndStock.padding.horizontal
                - iconSize.preferredWidth - iconAndStock.spacing;
            quickButton = UiFactory.Button(inputMode, "快速 OFF", 536, 0, 148, 72, ToggleQuick);
            quickLabel = quickButton.GetComponentInChildren<Text>(); quickLabel.fontSize = 21;
            var tools = UiFactory.Band(page, "Sudoku tools", 1028, 72, .75f);
            undoButton = UiFactory.IconButton(tools, UiIconKind.Undo, 36, 0, 153, 72, () => { if (Interactive) { inspectionDigit = 0; Move(session.Undo()); } });
            eraseButton = UiFactory.IconButton(tools, UiIconKind.Eraser, 201, 0, 153, 72, () => { if (Interactive) { inspectionDigit = 0; Move(session.Erase()); } });
            pencilButton = UiFactory.IconButton(tools, UiIconKind.Pencil, 366, 0, 153, 72, TogglePencil);
            hintButton = UiFactory.IconButton(tools, UiIconKind.Bell, 531, 0, 153, 72, OpenHint);
            pencilIcon = pencilButton.GetComponentInChildren<UiIconGraphic>();
            hintButton.GetComponentInChildren<UiIconGraphic>().rectTransform.anchoredPosition = new Vector2(-15, 0);
            hintLabel = UiFactory.Label(hintButton.transform, "", 78, 0, 36, 72, 24, UiFactory.Ink, TextAnchor.MiddleCenter);
            var numbers = UiFactory.Band(page, "Number keypad", 1112, 108, .88f);
            for (int i = 0; i < 9; i++)
            {
                int digit = i + 1;
                digits[i] = UiFactory.Button(numbers, digit.ToString(), 36 + i * 72, 0, 64, 72, () => Number(digit));
                digits[i].GetComponentInChildren<Text>().fontSize = 38;
                digitCounts[i] = UiFactory.Label(numbers, "", 36 + i * 72, 75, 64, 30, 19, UiFactory.Muted, TextAnchor.MiddleCenter);
            }
        }

        public void Enter()
        {
            visible = true; gameObject.SetActive(true); ReturnToSelection();
            setStatus(warning ?? "四档难度 · 2,000 道离线数独 · 自动保存");
        }
        public void Leave()
        {
            if (session == null) return;
            difficultyDropdown.HideIfExpanded();
            CancelHint(); ClearFlash(); CloseDialog(); session.Pause(); Save(); visible = false; gameObject.SetActive(false);
        }
        public void SetForeground(bool foreground)
        {
            if (session == null) return;
            session.SetForeground(foreground);
            if (!foreground) { difficultyDropdown.HideIfExpanded(); CancelHint(); ClearFlash(); CloseDialog(); Save(); }
            if (visible && !choosing) { if (session.Paused) ShowPause(); else Refresh(); }
        }
        public void Save()
        {
            if (session == null || store == null) return;
            string error;
            if (sessionStarted) profile.Capture(session.Export());
            profile.SelectedDifficulty = selectedDifficulty;
            profile.Pages[selectedDifficulty] = levelPage;
            if (!store.TrySave(profile, out error))
            { saveFailed = true; warning = "数独进度暂未保存，请检查设备空间。"; Debug.LogWarning("Sudoku save failed: " + error); setStatus(warning); }
            else if (saveFailed) { saveFailed = false; warning = null; setStatus("数独进度已保存。"); }
            Changed?.Invoke();
        }
        private void Update()
        {
            if (visible)
            {
                bool input = dialog == null && acceptsInput();
                if (gameInput != null) gameInput.interactable = input;
                selectionInput.interactable = input;
            }
            if (!visible || choosing || session == null) return;
            session.Tick(Time.unscaledDeltaTime);
            timerText.text = FormatTime(session.ElapsedSeconds);
            if (session.CanPlay) { saveElapsed += Time.unscaledDeltaTime; if (saveElapsed >= 10) { saveElapsed = 0; Save(); } }
        }
        private void OnDestroy() { CancelHint(); }

        private void Pick(int cell)
        {
            if (!Interactive) return;
            inspectionDigit = 0;
            bool occupiedQuick = session.Controls.Quick && session.Game.ValueAt(cell) != 0;
            Move(session.SelectCell(cell));
            if (occupiedQuick) Tip("快速模式只填写空格；修改已有数字请先擦除或关闭快速模式。");
            else if (session.Controls.Quick && session.Controls.QuickDigit == 0) Tip("请先选择下方数字，再连续点空格填写。");
        }
        private void Number(int digit)
        {
            if (!Interactive) return;
            inspectionDigit = session.Controls.Quick ? 0 : digit;
            Move(session.SelectDigit(digit));
        }
        private void Move(SudokuMove move)
        {
            ClearFlash();
            if (move.Changed) { CancelHint(); Save(); feedback.Play(false, soundEnabled(), hapticsEnabled()); }
            Refresh();
            if (move.Conflicts.Length > 0) flashRoutine = StartCoroutine(Flash(move.Conflicts));
            if (move.Mistake) Tip("这个数字不正确；可用橡皮擦除。错误 " + session.Game.Errors + "/3");
            else if (move.RejectedNote) Tip("行、列或宫已有这个数字，候选未写入，不计错误。");
            CheckEndState();
        }
        private void UseMagicPencil()
        {
            if (!Interactive || profile.MagicPencils == 0) return;
            var move = session.UseMagicPencil();
            if (!move.Changed) { Tip("候选数已填全，魔法铅笔已保留。"); return; }
            Move(move);
            Tip("已填写所有空格的候选数。");
        }
        private void TogglePencil()
        {
            if (!Interactive) return;
            session.Controls.TogglePencil(); Save(); Refresh();
            Tip(session.Controls.Pencil ? "铅笔 ON：记录候选，再点同一候选可取消。" : "铅笔 OFF：填写正式数字。");
        }
        private void ToggleQuick()
        {
            if (!Interactive) return;
            bool enable = !session.Controls.Quick;
            if (!enable || PlayerPrefs.GetInt(QuickHelpSeenKey, 0) == 1)
            {
                SetQuickMode(enable);
                return;
            }
            ShowDialog("开启快速输入", "先选择下方数字，或点盘面中的正确数字，再连续点击空格填写。\n\n某个数字全部填对后，会自动选择下一个待填数字，9 之后从 1 开始。\n\n快速模式只填写空格，也可以配合铅笔使用。", "开启", () => SetQuickMode(true), "取消", () => { }, rules: true);
            PlayerPrefs.SetInt(QuickHelpSeenKey, 1);
            PlayerPrefs.Save();
        }
        private void SetQuickMode(bool enable)
        {
            inspectionDigit = 0;
            session.Controls.SetQuick(session.Game, enable);
            Save();
            Refresh();
        }
        private void Tip(string message) { tipText.text = message; }

        private void UpdateMagicPencilStock()
        {
            var stock = "×" + profile.MagicPencils;
            if (magicPencilLabel.text == stock) return;
            magicPencilLabel.text = stock;
            magicPencilLabel.fontSize = 22;
            while (magicPencilLabel.fontSize > 1 && magicPencilLabel.preferredWidth > magicPencilStockWidth)
                magicPencilLabel.fontSize--;
        }

        private void Refresh()
        {
            var game = session.Game; var controls = session.Controls;
            int filled = 0, remaining = 0;
            for (int cell = 0; cell < 81; cell++)
            {
                if (game.IsGiven(cell)) continue;
                if (game.ValueAt(cell) != 0) filled++; else remaining++;
            }
            remainingText.text = filled + "/" + remaining;
            errorsText.text = "错误 " + game.Errors + "/3";
            errorsText.color = game.Errors > 0 ? UiFactory.Hex("B34842") : UiFactory.Muted;
            var puzzle = game.Puzzle; difficultyText.text = Difficulties[puzzle.Difficulty] + "\n第 " + puzzle.Level + " 关";
            timerText.text = FormatTime(session.ElapsedSeconds);
            quickLabel.text = "快速 " + (controls.Quick ? "ON" : "OFF");
            pencilButton.GetComponent<Image>().color = controls.Pencil ? UiFactory.Accent : UiFactory.Hex("E7EDE4");
            pencilIcon.color = controls.Pencil ? Color.white : UiFactory.Ink;
            hintLabel.text = game.HintsRemaining.ToString();
            bool can = session.CanPlay;
            UpdateMagicPencilStock();
            magicPencilButton.interactable = can && profile.MagicPencils > 0;
            undoButton.interactable = can && game.CanUndo;
            eraseButton.interactable = can && controls.SelectedCell >= 0 && !game.IsGiven(controls.SelectedCell) &&
                (game.ValueAt(controls.SelectedCell) != 0 || game.NotesAt(controls.SelectedCell) != 0);
            pencilButton.interactable = hintButton.interactable = quickButton.interactable = pauseButton.interactable = can;
            for (int i = 0; i < 9; i++)
            {
                digits[i].interactable = can;
                digitCounts[i].text = game.RemainingDigit(i + 1).ToString();
                digits[i].GetComponent<Image>().color = controls.Quick && controls.QuickDigit == i + 1 ? UiFactory.Hex("B5D2B6") : UiFactory.Hex("E7EDE4");
                digits[i].GetComponentInChildren<Text>().color = game.RemainingDigit(i + 1) == 0 ? UiFactory.Muted : UiFactory.Accent;
            }
            if (!controls.Quick) Tip("先点选格子，再填写数字。");
            else if (controls.QuickDigit == 0) Tip("先选数字，再连续点空格。");
            else if (game.RemainingDigit(controls.QuickDigit) == 0) Tip("数字 " + controls.QuickDigit + " 已填完 · 查看盘面位置");
            else Tip("已选择 " + controls.QuickDigit + " · 连续点空格填写");
            RenderBoard();
        }
        private void RenderBoard(int[] evidence = null) { board.Render(session.Game, session.Controls, flashCells, flashOn, evidence, inspectionDigit); }
        private IEnumerator Flash(int[] cells)
        {
            flashCells = cells;
            for (int n = 0; n < 6; n++) { flashOn = n % 2 == 0; RenderBoard(); yield return new WaitForSecondsRealtime(.15f); }
            flashOn = false; flashCells = null; flashRoutine = null; RenderBoard();
        }
        private void ClearFlash()
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = null; flashOn = false; flashCells = null;
        }
        private static string FormatTime(double seconds)
        {
            var total = (long)seconds;
            return total >= 3600 ? (total / 3600) + ":" + (total / 60 % 60).ToString("00") + ":" + (total % 60).ToString("00") : (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}

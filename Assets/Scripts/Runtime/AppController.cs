using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Core;
using XanaduYonder.Runtime.Feihualing;
using XanaduYonder.Runtime.Dino;
using XanaduYonder.Runtime.HappyBall;
using XanaduYonder.Runtime.Tetris;
using XanaduYonder.Runtime.FlappyBird;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController : MonoBehaviour
    {
        private sealed class RandomSource : IRandomSource
        {
            private readonly System.Random random = new System.Random();
            public int Next(int maximum) { return random.Next(maximum); }
        }

        private readonly IRandomSource random = new RandomSource();
        private Game2048 game;
        private SaveData data;
        private LocalSaveStore store;
        private RectTransform canvasRoot;
        private RectTransform frame;
        private GameObject lobbyPage;
        private ScrollRect lobbyScroll;
        private LobbyView lobbyView;
        private bool startupComplete;
        private GameObject gamePage;
        private GameObject modal;
        private Action dismissModal;
        private BoardView board;
        private GameFeedback feedback;
        private Text scoreText;
        private Text bestText;
        private FeihualingPage feihualingPage;
        private Text status;
        private Text lobbyStatus;
        private enum Page { Lobby, Game2048, Jump, Sheep, Idiom, Sudoku, Watermelon, Minesweeper, Zuma, Dino, Gomoku, HappyBall, Sokoban, GoldMiner, SlidingPuzzle, Tetris, FlappyBird, LinkMatch, AircraftFire, Snake, BakeryBasket, ClassicBoards, Feihualing }
        private Page activePage;
        private bool inGame => activePage == Page.Game2048;
        private bool animating;
        private bool paused;
        private bool focused = true;
        private string saveWarning;
        private bool saveFailed;

        // Startup presentation may reveal the lobby only after the actual input route
        // and layout are ready. Reading this must not initialize pages or save again.
        internal bool LobbyReadyForInput
        {
            get
            {
                if (!startupComplete || activePage != Page.Lobby || paused || !focused || modal != null || IsExternalGameRunning ||
                    (lobbyView != null && lobbyView.HasDisplayOptions) ||
                    lobbyPage == null || !lobbyPage.activeInHierarchy || canvasRoot == null ||
                    !canvasRoot.gameObject.activeInHierarchy || lobbyScroll == null || !lobbyScroll.isActiveAndEnabled ||
                    !lobbyScroll.vertical || lobbyScroll.content == null || lobbyScroll.viewport == null)
                    return false;
                var canvas = canvasRoot.GetComponent<Canvas>();
                var raycaster = canvasRoot.GetComponent<GraphicRaycaster>();
                var group = canvasRoot.GetComponent<CanvasGroup>();
                var events = EventSystem.current;
                var input = events != null ? events.currentInputModule : null;
                return canvas != null && canvas.isActiveAndEnabled && raycaster != null && raycaster.isActiveAndEnabled &&
                    (group == null || (group.interactable && group.blocksRaycasts)) &&
                    events != null && events.isActiveAndEnabled && events.isFocused &&
                    input != null && input.isActiveAndEnabled && input.IsActive() &&
                    lobbyScroll.viewport.rect.width > 0 && lobbyScroll.viewport.rect.height > 0 &&
                    lobbyScroll.content.rect.width > 0 && lobbyScroll.content.rect.height > 0;
            }
        }

        private void Awake()
        {
            Input.backButtonLeavesApp = false;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
            if (UiFactory.Font == null) throw new InvalidOperationException("The bundled Chinese font is missing.");
            store = new LocalSaveStore(Application.persistentDataPath);
            data = store.Load(out saveWarning);
            tetrisPreview = new TetrisSaveStore(Application.persistentDataPath).Load();
            happyBallBest = new HappyBallSaveStore(Application.persistentDataPath).Load(out var happyBallWarning)?.BestScore ?? 0;
            bool initializeHostSave = data == null || saveWarning != null;
            if (data == null) data = new SaveData { Game = new Game2048(random).GetSnapshot() };
            LoadAircraftFireRecord();
            flappyBest = new FlappySaveStore(Application.persistentDataPath).Load(out flappyLoadWarning).BestScore;
            string dinoWarning;
            dinoPreview = new DinoSaveStore(Application.persistentDataPath).Load(out dinoWarning);
            game = new Game2048(data.Game, random);
            feedback = gameObject.AddComponent<GameFeedback>();
            BuildCanvas();
            BuildLobby();
            LoadLobbyRecords();
            var statusBand = UiFactory.Band(frame, "Status", 1278, 34, 1);
            status = UiFactory.Label(statusBand, "", 56, 0, 608, 34, 18, UiFactory.Muted, TextAnchor.MiddleCenter);
            ShowLobby();
            if (initializeHostSave) SaveHostData();
            SetStatus(saveWarning ?? "所有玩法离线可用 · 对局或最高纪录自动保存");
            startupComplete = true;
            RestoreWebGamePendingPreferences();
            Debug.Log("XanaduYonder ready; save=" + store.SavePath);
        }

        private void BuildCanvas()
        {
            var canvasObject = new GameObject("XanaduYonder UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvasRoot = (RectTransform)canvasObject.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UiFactory.DesignWidth, UiFactory.DesignHeight);
            scaler.matchWidthOrHeight = 0;
            var background = UiFactory.Panel(canvasObject.transform, "Background", 0, 0, 720, 1320, UiFactory.Paper, false);
            UiFactory.Stretch(background.rectTransform);
            frame = UiFactory.Rect(canvasObject.transform, "Safe area design frame", 0, 0, 720, 1320);
            Canvas.ForceUpdateCanvases();
            frame.gameObject.AddComponent<SafeDesignFrame>().Initialize(frame, canvasRoot);
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("UI Event System", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        }

        private RectTransform OpenTextGameModal(string title, float height, Action back)
        {
            var panel = CreateModal(title, height, back);
            SetModalBack(back);
            return panel;
        }

        private RectTransform OpenGameModal(string title, float height, Action back)
        {
            var panel = CreateReadingModal(title, height);
            SetModalBack(back);
            return panel;
        }

        private bool SetFeedbackSetting(bool soundSetting, bool enabled)
        {
            if (soundSetting) data.SoundEnabled = enabled;
            else data.HapticsEnabled = enabled;
            if (!data.SoundEnabled) feedback?.Stop();
            SaveHostData();
            return !saveFailed;
        }

        private bool BuildGame()
        {
            var root = UiFactory.Rect(frame, "2048 page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var navigation = UiFactory.Band(root, "Game navigation", 0, 92, 0);
                var column = GameContentColumn.Standard;
                var slots = column.Navigation();
                UiFactory.NavigationButton(navigation, UiIconKind.Home, ShowLobby, slots);
                var brand = UiFactory.Label(navigation, "XANADU / YONDER", 226, 34, 278, 58, 19, UiFactory.Muted, TextAnchor.MiddleCenter);
                ResultPresentation.For(this, root).SetReopenSlot(
                    UiFactory.Rect(navigation, "Result review slot", 244, 34, 232, 58), brand);
                UiFactory.NavigationButton(navigation, UiIconKind.Book, ShowHelp, slots);
                UiFactory.NavigationButton(navigation, UiIconKind.Settings, OpenSettings, slots);
                var introduction = UiFactory.Band(root, "Game introduction", 116, 156, .16f);
                UiFactory.Label(introduction, "2048", column.Inset, 0, column.Width, 111, 86, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Label(introduction, "每一次相遇，都让数字更进一步。", column.Inset, 114, column.Width, 42, 24, UiFactory.Muted);
                var scores = UiFactory.Band(root, "Game scores", 294, 102, .32f);
                var score = UiFactory.Panel(scores, "Current score", 56, 0, 296, 102, UiFactory.Hex("E7EDE4"));
                UiFactory.Label(score.transform, "本局分数", 20, 10, 256, 30, 19, UiFactory.Muted);
                var currentScore = UiFactory.Label(score.transform, "0", 20, 39, 256, 56, 37, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                var best = UiFactory.Panel(scores, "Best score", 368, 0, 296, 102, UiFactory.Hex("E7EDE4"));
                UiFactory.Label(best.transform, "最高纪录", 20, 10, 256, 30, 19, UiFactory.Muted);
                var record = UiFactory.Label(best.transform, "0", 20, 39, 256, 56, 37, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                currentScore.resizeTextForBestFit = record.resizeTextForBestFit = true;
                currentScore.resizeTextMinSize = record.resizeTextMinSize = 14;
                currentScore.resizeTextMaxSize = record.resizeTextMaxSize = 37;
                var boardBand = UiFactory.Band(root, "Game board", 422, 608, .48f);
                var boardImage = UiFactory.Panel(boardBand, "Swipe board", column.Inset, 0, column.Width, column.Width, UiFactory.Hex("BBCBB6"));
                boardImage.raycastTarget = true;
                var boardView = boardImage.gameObject.AddComponent<BoardView>();
                boardView.Initialize(Move, () => CanAcceptMove);
                var actions = UiFactory.Band(root, "Game actions", 1062, 76, .72f);
                DialogUi.ActionButton(actions, "重新开始", 212, 0, 296, 76, ConfirmRestart);
                var instructions = UiFactory.Band(root, "Game instructions", 1170, 44, .86f);
                UiFactory.Label(instructions, "上下左右滑动，相同数字合并。", 56, 0, 608, 44, 23, UiFactory.Muted, TextAnchor.MiddleCenter);
                scoreText = currentScore;
                bestText = record;
                board = boardView;
                gamePage = root.gameObject;
            });
        }

        private void EnterGame()
        {
            if (!CanEnterFromLobby()) return;
            if (gamePage == null && !BuildGame()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(true);
            SetActivePage(Page.Game2048);
            Refresh2048Page();
        }

        private void Refresh2048Page()
        {
            board.Render(game.GetSnapshot());
            Refresh2048Scores();
            SetStatus(saveWarning ?? "合成 2048，然后向更高的数字出发。");
            CheckEndState();
        }

        private void Move(Direction direction)
        {
            if (!CanAcceptMove) return;
            var result = game.Move(direction);
            if (!result.Changed) return;
            SaveHostData();
            Refresh2048Scores();
            feedback.Play(result.ScoreDelta > 0, data.SoundEnabled, data.HapticsEnabled);
            animating = true;
            StartCoroutine(AnimateMove(result));
        }

        private bool CanAcceptMove => inGame && modal == null && !animating && !paused && focused && !game.IsGameOver && !(game.HasWon && !game.HasAcknowledgedWin);

        private IEnumerator AnimateMove(MoveResult result)
        {
            yield return board.Animate(result, game.GetSnapshot());
            animating = false;
            SetStatus(saveWarning ?? (result.ScoreDelta > 0 ? "漂亮的合并！  +" + result.ScoreDelta : "继续寻找下一次相遇。"));
            CheckEndState();
        }

        private void CheckEndState()
        {
            if (activePage == Page.LinkMatch) { linkMatchPage?.CheckEndState(); return; }
            if (activePage == Page.Tetris) return;
            if (activePage == Page.SlidingPuzzle) { slidingPuzzlePage?.CheckEndState(); return; }
            if (activePage == Page.Snake) { snakePage?.CheckEndState(); return; }
            if (activePage == Page.Sokoban) { sokobanPage?.CheckEndState(); return; }
            if (activePage == Page.HappyBall) { happyBallPage?.CheckEndState(); return; }
            if (activePage == Page.Dino) return;
            if (activePage == Page.Gomoku) { gomokuPage?.CheckEndState(); return; }
            if (activePage == Page.Minesweeper) { minesweeperPage?.CheckEndState(); return; }
            if (activePage == Page.Watermelon) { watermelonPage?.CheckEndState(); return; }
            if (activePage == Page.Idiom) { idiomPage?.CheckEndState(); return; }
            if (activePage == Page.Feihualing) { feihualingPage?.CheckEndState(); return; }
            if (activePage == Page.Jump) { jumpPage.CheckEndState(); return; }
            if (activePage == Page.Sheep) { sheepPage.CheckEndState(); return; }
            if (activePage == Page.Sudoku) { sudokuPage.CheckEndState(); return; }
            if (!inGame || modal != null || paused || !focused) return;
            if(game.IsGameOver||(game.HasWon&&!game.HasAcknowledgedWin))
            {
                var ended=game;
                if(!ResultPresentation.For(this,(RectTransform)gamePage.transform).Gate(ended,
                    ()=>inGame&&modal==null&&!paused&&focused&&game==ended&&(game.IsGameOver||(game.HasWon&&!game.HasAcknowledgedWin)),CheckEndState))return;
            }
            if (game.HasWon && !game.HasAcknowledgedWin)
                ShowInformation("你好，2048！", "你已经完成这次挑战。\n还可以继续，看看数字能走多远。", "继续挑战", () =>
                {
                    ResultPresentation.Clear(this);
                    game.AcknowledgeWin();
                    SaveHostData();
                    CheckEndState();
                }, "查看最终局面", ()=>ResultPresentation.For(this,(RectTransform)gamePage.transform).Inspect(CloseModal));
            else if (game.IsGameOver)
                ShowInformation("这一局，很精彩。", "暂时没有可以移动的方块了。\n本局得分  " + game.Score, "再来一局", Restart, "查看最终局面", ()=>ResultPresentation.For(this,(RectTransform)gamePage.transform).Inspect(CloseModal));
        }

        private void ConfirmRestart()
        {
            ShowMessageDialog("重新开始这一局？", "当前棋盘将被清空，\n最高纪录和设置会保留。", "重新开始", Restart, "继续当前游戏", CheckEndState, true);
        }

        private void Restart()
        {
            ResultPresentation.Clear(this);
            Cancel2048Animation();
            CloseModal();
            game = new Game2048(random);
            SaveHostData();
            Refresh2048Page();
        }

        private void ShowHelp()
        {
            ShowRulesSheet("让相同的数字相遇", "滑动棋盘，相同方块相遇时合成两倍数字。\n每次有效移动后，会出现一个新方块。\n合成 2048 即可获胜，也能继续挑战。\n合并时有短触感；说明见大厅设置。", "知道了", CheckEndState);
        }

        private void Refresh2048Scores()
        {
            Update2048Records();
            if (scoreText != null) scoreText.text = game.Score.ToString();
            if (bestText != null) bestText.text = data.BestScore.ToString();
            lobbyView?.SetRecord("2048", "最高纪录 " + data.BestScore + " · 最高数字 " + data.BestTile, "最高 " + data.BestScore + " 分");
        }

        private void RefreshScores()
        {
            Refresh2048Scores();
            if (jumpPage != null) RefreshJumpBest();
            if (sheepPage != null) RefreshSheepRecord();
            RefreshIdiomRecord();
            RefreshWatermelonRecord();
            if (sudokuPage != null) RefreshSudokuRecord();
            RefreshDinoRecord();
            RefreshGoldMinerRecord();
            RefreshMinesweeperRecord();
            RefreshSnakeRecord();
            RefreshSokobanRecord();
            RefreshLinkMatchRecord();
            RefreshSlidingPuzzleRecord();
            RefreshHappyBallRecord();
            RefreshTetrisRecord();
            RefreshFlappyRecord();
            RefreshAircraftFireRecord();
            RefreshGomokuRecord();
        }

        private void SetStatus(string message)
        {
            string pageError = activePage == Page.Lobby ? LobbySaveNotice() : PageSaveError(activePage);
            var target = activePage == Page.Lobby ? lobbyStatus : status;
            // The normal footer is hidden in Minesweeper focus mode; preserve shared save errors there.
            if (activePage == Page.Snake) snakePage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.AircraftFire) aircraftFirePage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.Minesweeper) minesweeperPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.Tetris) tetrisPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.HappyBall) happyBallPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.Sokoban) sokobanPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.LinkMatch) linkMatchPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.SlidingPuzzle) slidingPuzzlePage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (activePage == Page.FlappyBird) flappyBirdPage?.SetHostSaveWarning(saveFailed ? saveWarning : null);
            if (target != null) target.text = saveFailed ? saveWarning : pageError ?? message;
        }

        private void StopAnimation()
        {
            switch (activePage)
            {
                case Page.AircraftFire: aircraftFirePage?.Suspend(); break;
                case Page.Tetris: tetrisPage?.Suspend(); break;
                case Page.FlappyBird: flappyBirdPage?.Suspend(); break;
                case Page.HappyBall: happyBallPage?.Suspend(); break;
                case Page.Dino: dinoPage?.Suspend(); break;
                case Page.Jump: jumpPage?.Suspend(); break;
                case Page.Sheep: sheepPage?.Suspend(); break;
                case Page.Idiom: idiomPage?.Suspend(); break;
                case Page.Watermelon: watermelonPage?.Suspend(); break;
                case Page.Minesweeper: minesweeperPage?.Suspend(); break;
                case Page.Zuma: zumaPage?.Suspend(); break;
                case Page.Gomoku: gomokuPage?.Suspend(); break;
                case Page.Snake: snakePage?.Suspend(); break;
                case Page.Sokoban: sokobanPage?.Suspend(); break;
                case Page.LinkMatch: linkMatchPage?.Suspend(); break;
                case Page.SlidingPuzzle: slidingPuzzlePage?.Suspend(); break;
                case Page.BakeryBasket: bakeryPage?.Suspend(); break;
                case Page.Game2048: Settle2048Animation(); break;
            }
        }

        private void Cancel2048Animation()
        {
            feedback?.Stop();
            StopAllCoroutines();
            animating = false;
            board?.CancelGesture();
        }

        private void Settle2048Animation()
        {
            Cancel2048Animation();
            if (board != null && game != null) board.Render(game.GetSnapshot());
        }

        private void Update()
        {
            if (backExitPage != activePage) { ResetBackExitConfirmation(); backExitPage = activePage; }
            CheckMojiangReturn();
            if (IsExternalGameRunning) return;
            if (paused || (!focused && !IsTextKeyboardInForeground())) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleBack();
                return;
            }
            if (backExitConfirmation.IsPending && CompletedNonBackInput()) ResetBackExitConfirmation();
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Move(Direction.Left);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Move(Direction.Right);
            if (Input.GetKeyDown(KeyCode.UpArrow)) Move(Direction.Up);
            if (Input.GetKeyDown(KeyCode.DownArrow)) Move(Direction.Down);
        }
    }
}

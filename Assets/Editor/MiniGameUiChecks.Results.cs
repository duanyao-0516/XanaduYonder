using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core;
using XanaduYonder.Core.Jump;
using XanaduYonder.Core.Watermelon;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.Jump;
using XanaduYonder.Runtime.Watermelon;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    public static partial class MiniGameUiChecks
    {
        private static void CheckLobbySettings(Fixture fixture, AppController host, RectTransform content)
        {
            var opener = content.Find("Lobby header/Lobby settings").GetComponent<Button>();
            fixture.Click((RectTransform)opener.transform);
            var settings = Get<GameObject>(host, "modal");
            Require(settings != null, "The lobby settings button opens its bottom sheet");
            DialogSheetGeometryChecks.CheckFirstPresentation(settings.transform,
                phase => fixture.Capture("dialog-lobby-settings-" + phase, settleSheets: false));
            DialogTypographyChecks.CheckProductionSheet(FindCaption(settings.transform, "完成"), "设置", true);
            Require(settings.GetComponent<Image>().color == new Color(0f, 0f, 0f, .4f) && settings.GetComponent<Image>().raycastTarget,
                "The settings sheet dims the lobby with a 40% black pointer-blocking scrim");
            Require(!opener.IsInteractable(), "The covered lobby button rejects keyboard and gamepad submission");
            opener.OnSubmit(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
            Require(Get<GameObject>(host, "modal") == settings, "Submitting the background cannot replace the settings sheet");
            var sound = FindCaption(settings.transform, "声音").GetComponent<DialogSwitch>();
            var haptics = FindCaption(settings.transform, "触感").GetComponent<DialogSwitch>();
            Require(sound != null && haptics != null && sound != haptics, "Both feedback preferences have independent switches");
            CheckMenuFocus(sound.GetComponent<Button>(), haptics.GetComponent<Button>());
            var soundRect = (RectTransform)sound.transform;
            var hapticsRect = (RectTransform)haptics.transform;
            Require(Mathf.Approximately(soundRect.anchoredPosition.y, hapticsRect.anchoredPosition.y) &&
                hapticsRect.anchoredPosition.x > soundRect.anchoredPosition.x + soundRect.rect.width,
                "Sound and haptics have separate touch targets on the same row");
            var caption = sound.GetComponentInChildren<Text>();
            var track = (RectTransform)sound.transform.Find("Switch track");
            float gap = track.anchoredPosition.x - caption.rectTransform.anchoredPosition.x - caption.preferredWidth;
            Require(gap > 0 && gap <= caption.fontSize + 1, "The sound switch stays within one glyph of its label");
            var initial = haptics.Value;
            fixture.Click((RectTransform)haptics.transform);
            Require(haptics.Value != initial && Get<SaveData>(host, "data").HapticsEnabled == haptics.Value,
                "Tapping the preference row immediately changes the real setting");
            fixture.Capture("dialog-lobby-settings");
            var layout = settings.GetComponentInChildren<DialogSheetLayout>();
            Require(layout.Content.Find("Section 声音与触感说明") != null &&
                Array.Exists(layout.Content.GetComponentsInChildren<Text>(), text => text.text.Contains("系统媒体音量")),
                "System guidance appears inside the current feedback sheet");
            var done = (RectTransform)FindCaption(settings.transform, "完成").transform;
            layout.Reveal(done);
            Require(Get<GameObject>(host, "modal") == settings && haptics.Value != initial,
                "Reading the inline guidance keeps the current sheet and preference value");
            fixture.Click(done);
            DialogSheetGeometryChecks.CompleteDismissal(settings.transform);
            Require(Get<GameObject>(host, "modal") == null && opener.IsInteractable(), "Done restores the underlying lobby");
            Require(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == opener.gameObject,
                "Closing the last sheet restores focus to the lobby settings button");

            fixture.Click((RectTransform)opener.transform);
            var outside = Get<GameObject>(host, "modal");
            var sheet = outside.GetComponentInChildren<DialogSheetLayout>();
            var title = Array.Find(sheet.GetComponentsInChildren<Text>(), text => text.text == "设置");
            fixture.Click(title.rectTransform);
            Require(!sheet.IsDismissing, "Sheet whitespace keeps settings open");
            // The original trigger is behind the dimmer. Tap its screen position to dismiss.
            fixture.Click((RectTransform)opener.transform);
            var gate = outside.GetComponent<CanvasGroup>();
            Require(sheet.IsDismissing && gate != null && !gate.interactable && gate.blocksRaycasts &&
                !opener.IsInteractable(), "The backdrop closes the sheet, locks controls, and still owns pointer rays");
            float startY = sheet.transform.position.y;
            float duration = DialogSheetLayout.TransitionDuration;
            sheet.AdvanceMotion(duration / 2);
            float alpha = outside.GetComponent<Image>().color.a;
            Require(sheet.transform.position.y < startY && alpha > 0 && alpha < DialogUi.Scrim.a,
                "Halfway through dismissal the sheet has moved down and the scrim is partially transparent");
            fixture.Capture("dialog-lobby-settings-exit-middle", settleSheets: false);
            fixture.Click((RectTransform)opener.transform);
            Invoke(host, "HandleBack");
            Require(Get<GameObject>(host, "modal") == outside && !opener.IsInteractable(),
                "Repeated taps and Back during dismissal cannot reopen settings or confirm app exit");
            sheet.AdvanceMotion(duration * .49f);
            Require(sheet.IsDismissing && Get<GameObject>(host, "modal") == outside,
                "The owner remains in place just before the shared transition duration.");
            sheet.AdvanceMotion(duration * .011f);
            Require(Get<GameObject>(host, "modal") == null && opener.IsInteractable(),
                "At the same duration as opening, dismissal releases the surface and restores the lobby");

            fixture.Click((RectTransform)opener.transform);
            var interrupted = Get<GameObject>(host, "modal");
            sheet = interrupted.GetComponentInChildren<DialogSheetLayout>();
            sheet.AdvanceMotion(duration / 2);
            float interruptedY = sheet.transform.position.y;
            float interruptedAlpha = interrupted.GetComponent<Image>().color.a;
            Invoke(host, "HandleBack");
            Require(sheet.IsDismissing && Mathf.Approximately(interruptedY, sheet.transform.position.y) &&
                Mathf.Approximately(interruptedAlpha, interrupted.GetComponent<Image>().color.a),
                "Back halfway through opening reverses from the current visible position and opacity.");
            sheet.AdvanceMotion(duration * .49f);
            Require(sheet.IsDismissing && !opener.IsInteractable(), "A reversed sheet keeps blocking the underlying lobby.");
            sheet.AdvanceMotion(duration * .011f);
            Require(Get<GameObject>(host, "modal") == null && opener.IsInteractable(),
                "Reversing halfway through opening travels only the remaining distance.");
            fixture.Click((RectTransform)opener.transform);
            DialogScreenshotAudit.TapBackdrop(Get<GameObject>(host, "modal").transform, "回到大厅，设置入口恢复可用",
                () => Get<GameObject>(host, "modal") == null && opener.IsInteractable());

            int confirmed = 0;
            Action next = () => Invoke(host, "ShowDialog", "普通确认", null, "确认",
                (Action)(() => confirmed++), "取消", null);
            Invoke(host, "ShowInformation", "点击范围检查", "请查看本次操作。", "继续", next, null, null);
            var firstLayer = Get<GameObject>(host, "modal");
            fixture.Click((RectTransform)FindCaption(firstLayer.transform, "继续").transform);
            var replacement = Get<GameObject>(host, "modal");
            var submit = (RectTransform)FindCaption(replacement.transform, "确认").transform;
            var retiring = firstLayer.GetComponentInChildren<DialogSheetLayout>();
            Require(retiring.IsRetired && retiring.IsDismissing && replacement.GetComponent<DialogOutsideTap>().WaitingForExit,
                "A replacement alert waits behind the outgoing sheet");
            fixture.Click(submit, settleSheets: false);
            Invoke(host, "HandleBack");
            Require(confirmed == 0 && Get<GameObject>(host, "modal") == replacement,
                "A second touch and system Back cannot activate the replacement while the previous sheet exits");
            retiring.AdvanceDismissal(duration);
            fixture.Click(submit);
            Require(confirmed == 1 && Get<GameObject>(host, "modal") == null,
                "The replacement accepts exactly one confirmation after the sheet finishes");

            // The Sudoku builder creates the reading body before binding its scrim.
            Invoke(host, "ShowInformation", "点击范围检查", "请查看本次操作。", "继续", null, null, null);
            var outgoing = Get<GameObject>(host, "modal");
            DialogSheetGeometryChecks.CompletePresentation(outgoing.transform);
            Invoke(host, "CloseModal");
            var replacementShade = UiFactory.Panel(content, "Late-bound scrim", 0, 0, 720, 1320, DialogUi.Scrim, false);
            var replacementContent = UiFactory.Rect(replacementShade.transform, "Late-bound content", 0, 0, 596, 240);
            UiFactory.Label(replacementContent, "点击范围检查", 32, 20, 532, 65, 32, UiFactory.Ink);
            DialogSheetLayout.Present(replacementContent);
            DialogOutsideTap.Bind(replacementShade, () => { });
            var entering = replacementContent.GetComponentInParent<DialogSheetLayout>();
            entering.AdvanceMotion(duration);
            Require(entering.IsPresenting && Mathf.Approximately(replacementShade.color.a, 0),
                "A sheet with a late-bound scrim retains its complete entrance while the previous sheet exits");
            DialogSheetGeometryChecks.CompleteDismissal(outgoing.transform);
            entering.AdvanceMotion(duration * .5f);
            Require(entering.IsPresenting && replacementShade.color.a > 0 && replacementShade.color.a < DialogUi.Scrim.a,
                "The incoming sheet renders its own halfway position after the outgoing sheet releases it");
            entering.AdvanceMotion(duration);
            Object.DestroyImmediate(replacementShade.gameObject);

            void OpenReading() => Invoke(host, "ShowInformation", "点击范围检查", "请查看本次操作。", "继续", null, null, null);
            OpenReading();
            var visible = Get<GameObject>(host, "modal");
            DialogSheetGeometryChecks.CompletePresentation(visible.transform);
            OpenReading();
            var superseded = Get<GameObject>(host, "modal");
            OpenReading();
            var last = Get<GameObject>(host, "modal");
            Require(!superseded.activeSelf && last.GetComponent<DialogOutsideTap>().WaitingForExit && !opener.IsInteractable(),
                "Replacing a hidden second sheet discards it and keeps the third sheet behind the visible first sheet");
            DialogSheetGeometryChecks.CompleteDismissal(visible.transform);
            Require(!last.GetComponent<DialogOutsideTap>().WaitingForExit && !DialogSheetLayout.BlocksNavigation,
                "The third sheet can enter as soon as the first exits with no hidden sheet waiting on itself");
            DialogSheetGeometryChecks.CompletePresentation(last.transform);
            DialogScreenshotAudit.TapBackdrop(last.transform, "大厅操作恢复", () =>
                Get<GameObject>(host, "modal") == null && opener.IsInteractable() && !DialogSheetLayout.BlocksNavigation);
        }

        // Edit mode allows a real AppController move without Awake opening player saves.
        public static void CheckHostSaveIsolation()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run the save isolation check in edit mode.");
            var directory = Path.Combine(Path.GetTempPath(), "xanadu-host-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var root = new GameObject("Save isolation fixture", typeof(RectTransform));
            var oldFont = UiFactory.Font;
            try
            {
                UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
                var shell = root.AddComponent<AppController>();
                var game = new Game2048(new GameSnapshot { cells = new[] { 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } },
                    Get<IRandomSource>(shell, "random"));
                var store = new LocalSaveStore(directory);
                var data = new SaveData { Game = game.GetSnapshot(), SoundEnabled = false, HapticsEnabled = false };
                Require(store.TrySave(data, out var error), error);
                Set(shell, "data", data);
                Set(shell, "game", game);
                Set(shell, "store", store);
                Set(shell, "frame", (RectTransform)root.transform);
                Set(shell, "canvasRoot", (RectTransform)root.transform);
                Set(shell, "feedback", root.AddComponent<GameFeedback>());
                Set(shell, "activePage", Enum.Parse(typeof(AppController).GetNestedType("Page", System.Reflection.BindingFlags.NonPublic), "Game2048"));
                Invoke(shell, "BuildGame");

                var jump = root.AddComponent<JumpPage>();
                Set(jump, "feedback", Get<GameFeedback>(shell, "feedback"));
                var jumpStore = new JumpSaveStore(directory);
                var jumpGame = new JumpGame(923u);
                var jumpData = new JumpSaveData { Game = jumpGame.GetSnapshot() };
                Require(jumpStore.TrySave(jumpData, out error), error);
                var jumpBefore = File.ReadAllText(jumpStore.SavePath);
                Set(jump, "game", jumpGame);
                Set(jump, "store", jumpStore);
                Set(jump, "data", jumpData);
                Set(shell, "jumpPage", jump);

                Invoke(shell, "Move", Direction.Left);
                Require(store.Load(out _).Game.score == 4, "A valid 2048 swipe persists the merged score");
                Require(File.ReadAllText(jumpStore.SavePath) == jumpBefore && !File.Exists(jumpStore.SavePath + ".bak"),
                    "A 2048 swipe must not rewrite the Jump save or rotate its backup");

                Directory.CreateDirectory(store.SavePath + ".tmp");
                Require(!(bool)Invoke(shell, "SetFeedbackSetting", false, true), "The host reports a failed preference save");
                Require(!store.Load(out _).HapticsEnabled, "Failed writes preserve the previous preference");
                Directory.Delete(store.SavePath + ".tmp");
                Require((bool)Invoke(shell, "SetFeedbackSetting", false, true), "Retrying the preference save succeeds");
                Require(store.Load(out _).HapticsEnabled && File.Exists(store.SavePath + ".bak"), "The retry persists haptics and a recoverable host backup");
                Require(!File.Exists(jumpStore.SavePath + ".bak"), "Preference writes and retries leave other games untouched");
                ClearEditorTiles(shell);
                Invoke(shell, "Restart");
                Require(store.Load(out _).Game.score == 0 && store.Load(out _).BestScore == 4, "Restarting resets the current score and keeps the record");
                Require(!File.Exists(jumpStore.SavePath + ".bak"), "Restarting 2048 keeps the Jump save untouched");
                ClearEditorTiles(shell);
                var gamePage = Get<GameObject>(shell, "gamePage");
                Array.Find(gamePage.GetComponentsInChildren<Button>(), button => button.name == "Settings button").onClick.Invoke();
                var settings = Get<GameObject>(shell, "modal");
                var toggle = Array.Find(settings.GetComponentsInChildren<Button>(), button => button.name.StartsWith("触感", StringComparison.Ordinal));
                toggle.onClick.Invoke();
                Require(!store.Load(out _).HapticsEnabled && !toggle.GetComponent<DialogSwitch>().Value &&
                    toggle.GetComponentInChildren<Text>().text == "触感",
                    "The switch persists the new value and keeps its stable caption");
                Require(Get<GameObject>(shell, "modal") == settings && !File.Exists(jumpStore.SavePath + ".bak"),
                    "The settings sheet remains open and no unrelated save is written");
                var untouchedTime = File.GetLastWriteTimeUtc(jumpStore.SavePath);
                Invoke(shell, "OnApplicationFocus", false);
                Invoke(shell, "OnApplicationPause", true);
                Invoke(shell, "OnApplicationPause", false);
                Invoke(shell, "OnApplicationFocus", true);
                Invoke(shell, "OnApplicationQuit");
                Require(!File.Exists(jumpStore.SavePath + ".bak") && File.GetLastWriteTimeUtc(jumpStore.SavePath) == untouchedTime,
                    "Focus, pause, resume and exit leave a healthy inactive Jump primary and backup untouched");

                // This fixture continues with a new interaction after simulating application exit.
                Invoke(shell, "OnApplicationPause", false);
                var pageType = typeof(AppController).GetNestedType("Page", System.Reflection.BindingFlags.NonPublic);
                var jumpRoute = Enum.Parse(pageType, "Jump");
                Directory.CreateDirectory(jumpStore.SavePath + ".tmp");
                Invoke(shell, "Checkpoint", jumpRoute);
                Require(jump.SaveError != null, "An active Jump write failure retains its retry");
                Directory.Delete(jumpStore.SavePath + ".tmp");
                Invoke(shell, "Save");
                Require(jump.SaveError == null && File.Exists(jumpStore.SavePath + ".bak"),
                    "A later lifecycle checkpoint retries the failed owner after changing routes");
                var recoveredTime = File.GetLastWriteTimeUtc(jumpStore.SavePath);
                Invoke(shell, "Save");
                Require(File.GetLastWriteTimeUtc(jumpStore.SavePath) == recoveredTime,
                    "After recovery the inactive game is removed from the retry set");
                Invoke(shell, "CloseModal");
                Set(shell, "activePage", Enum.Parse(pageType, "Lobby"));
                var partialRoot = new GameObject("Interrupted initial construction");
                Action interrupted = () => throw new InvalidOperationException("Injected page initialization failure");
                Require(!(bool)Invoke(shell, "TryInitializeGameRoot", partialRoot, interrupted),
                    "A failed first-entry construction reports the resource error");
                Require(partialRoot == null && Get<GameObject>(shell, "modal") != null,
                    "The half-built page is removed before showing the dismissible error");
                Invoke(shell, "CloseModal");
                Require((bool)Invoke(shell, "CanEnterFromLobby"), "The lobby can retry the same entry after dismissing the error");
                var retryRoot = new GameObject("Successful second construction");
                retryRoot.transform.SetParent(root.transform, false);
                bool initialized = false;
                Require((bool)Invoke(shell, "TryInitializeGameRoot", retryRoot, (Action)(() => initialized = true)) && initialized,
                    "The second initializer executes on a fresh root");
                Debug.Log("HOST_SAVE_ISOLATION_PASS");
            }
            finally
            {
                Object.DestroyImmediate(root);
                UiFactory.Font = oldFont;
                Directory.Delete(directory, true);
            }
        }

        // The engine defers tile destruction in a player. An edit-mode fixture must
        // release the preceding render before invoking another action that redraws.
        private static void ClearEditorTiles(AppController shell)
        {
            var tiles = Get<List<RectTransform>>(Get<BoardView>(shell, "board"), "tiles");
            foreach (var tile in tiles) Object.DestroyImmediate(tile.gameObject);
            tiles.Clear();
        }

        private static void Check2048Terminals(Fixture fixture)
        {
            foreach (string outcome in new[] { "won", "lost", "won-and-blocked" })
            {
                var inert = new GameObject("2048 terminal shell"); inert.SetActive(false);
                var shell = inert.AddComponent<AppController>();
                var pageRoot = fixture.Page("2048 host");
                Set(shell, "frame", pageRoot); Set(shell, "canvasRoot", pageRoot);
                var random = Get<IRandomSource>(shell, "random");
                int[] cells = outcome == "won" ? new[] { 2048, 16, 4, 2, 512, 8, 2, 0, 128, 4, 0, 0, 64, 2, 0, 0 }
                    : new[] { 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2, 4, 8, 16, 32, 64 };
                if (outcome == "won-and-blocked") cells[0] = 2048;
                var game = new Game2048(new GameSnapshot { cells = cells, score = 20148 }, random);
                var data = new SaveData { Game = game.GetSnapshot(), BestScore = 20148, BestTile = outcome == "lost" ? 1024 : 2048 };
                Set(shell, "game", game); Set(shell, "data", data);
                Set(shell, "activePage", Enum.Parse(typeof(AppController).GetNestedType("Page", System.Reflection.BindingFlags.NonPublic), "Game2048"));
                Set(shell, "focused", true);
                Invoke(shell, "BuildGame");
                Get<BoardView>(shell, "board").Render(game.GetSnapshot());
                Get<Text>(shell, "scoreText").text = game.Score.ToString();
                Get<Text>(shell, "bestText").text = data.BestScore.ToString();
                var footer = UiFactory.Label(UiFactory.Band(pageRoot, "Status", 1278, 34, 1), "进度已保存。", 56, 0, 608, 34, 18, UiFactory.Muted, TextAnchor.MiddleCenter);
                Set(shell, "status", footer);
                try
                {
                    if (outcome == "won")
                    {
                        Invoke(shell, "ConfirmRestart");
                        fixture.Capture("2048-restart-confirmation");
                        DialogScreenshotAudit.TapBackdrop(Get<GameObject>(shell, "modal").transform, "取消重开，保留棋盘",
                            () => Get<GameObject>(shell, "modal") == null && game.Score == 20148);
                        CheckRulesNavigation(fixture, shell, pageRoot.Find("2048 page/Game navigation"), "让相同的数字相遇");
                    }
                    Invoke(shell, "CheckEndState");
                    CaptureHostTerminal(fixture, shell, shell, pageRoot, "terminal-2048-" + outcome);
                    if (outcome == "won-and-blocked")
                    {
                        fixture.Click((RectTransform)FindCaption(pageRoot, "继续挑战").transform);
                        Require(game.HasAcknowledgedWin && game.IsGameOver, "2048 acknowledged win reveals the same blocked board");
                        CaptureHostTerminal(fixture, shell, shell, pageRoot, "terminal-2048-after-win-blocked");
                    }
                }
                finally { Invoke(shell, "CloseModal"); Object.DestroyImmediate(pageRoot.gameObject); Object.DestroyImmediate(inert); }
            }
        }

        private static void CheckWatermelonTerminals(Fixture fixture)
        {
            for (int theme = 0; theme < 3; theme++)
            foreach (bool won in new[] { true, false })
            {
                var inert = new GameObject("Watermelon terminal shell"); inert.SetActive(false);
                var shell = inert.AddComponent<AppController>();
                var root = fixture.Page("Watermelon terminal page");
                Set(shell, "frame", root); Set(shell, "canvasRoot", root);
                var page = root.gameObject.AddComponent<WatermelonPage>();
                var snapshot = new WatermelonGame(123).GetSnapshot();
                snapshot.Score = 2048; snapshot.NextId = 5;
                snapshot.Balls = new[] {
                    new WatermelonBallState { Id = 1, Level = won ? 9 : 2, X = 2, Y = won ? 1 : 6.1f, Age = 3, Contacted = true },
                    new WatermelonBallState { Id = 2, Level = won ? 9 : 4, X = 4, Y = 1, Age = 3, Contacted = true },
                    new WatermelonBallState { Id = 3, Level = 3, X = 1, Y = .5f, Age = 3, Contacted = true },
                    new WatermelonBallState { Id = 4, Level = 5, X = 5, Y = .7f, Age = 3, Contacted = true }
                };
                var game = new WatermelonGame(snapshot);
                if (won) Require(game.TryMerge(1, 2, out _), "Watermelon fixture reaches the goal through the real merge rule");
                else for (int tick = 0; tick < 8; tick++) game.Advance(.25f);
                Require(won ? game.HasWatermelon : game.GameOver, "Watermelon fixture reaches its actual terminal condition");
                var data = new WatermelonSaveData { Theme = theme, Game = game.GetSnapshot(), BestScore = game.Score };
                Set(page, "game", game); Set(page, "data", data); Set(page, "artwork", new WatermelonArtwork());
                Set(page, "visible", true); Set(page, "lobby", (Action)(() => {}));
                Set(page, "acceptsInput", (Func<bool>)(() => Get<GameObject>(shell, "modal") == null));
                Set(page, "soundEnabled", (Func<bool>)(() => false)); Set(page, "hapticsEnabled", (Func<bool>)(() => false));
                Set(page, "feedback", root.gameObject.AddComponent<GameFeedback>());
                Set(page, "dialog", (Action<string, string, string, Action, string, Action>)((a,b,c,d,e,f) => Invoke(shell, "ShowDialog", a,b,c,d,e,f)));
                Set(page, "showInformation", (Action<string, string, string, Action, string, Action>)((a,b,c,d,e,f) => Invoke(shell, "ShowInformation", a,b,c,d,e,f)));
                Set(page, "openModal", (Func<string,float,Action,RectTransform>)((a,b,c) => (RectTransform)Invoke(shell, "OpenGameModal", a,b,c)));
                Set(page, "closeModal", (Action)(() => Invoke(shell, "CloseModal")));
                Set(page, "status", (Action<string>)(_ => {}));
                Invoke(page, "Build", root, (Action)(() => {}));
                Invoke(page, "Render", game.GetSnapshot());
                try
                {
                    if (theme == 0 && won)
                    {
                        var playing = new WatermelonGame(snapshot);
                        Set(page, "game", playing);
                        Invoke(page, "Render", playing.GetSnapshot());
                        fixture.Click((RectTransform)FindCaption(root.Find("Watermelon actions"), "暂停").transform);
                        var shade = Get<GameObject>(page, "pauseOverlay");
                        Require(shade.activeInHierarchy, "Watermelon pause covers the live board");
                        fixture.Capture("watermelon-pause");
                        int count = playing.BallCount;
                        DialogScreenshotAudit.TapBackdrop(shade.transform, "恢复原水果盘", () =>
                            !shade.activeSelf && playing.BallCount == count);
                        Require(!shade.activeSelf && playing.BallCount == count, "Tapping the pause scrim resumes without dropping a fruit");
                        fixture.Click((RectTransform)FindCaption(root.Find("Watermelon actions"), "重新开始").transform);
                        var confirmRestart = Get<GameObject>(shell, "modal");
                        Require(confirmRestart != null, "Watermelon restart requests confirmation");
                        DialogScreenshotAudit.CaptureCurrent(confirmRestart.transform);
                        DialogScreenshotAudit.TapBackdrop(confirmRestart.transform, "取消重开并保留水果", () =>
                            Get<GameObject>(shell, "modal") == null && playing.BallCount == count);
                        Require(Get<GameObject>(shell, "modal") == null && playing.BallCount == count,
                            "Cancelling the restart preserves the fruit and score");
                        Set(page, "game", game);
                        Invoke(page, "Render", game.GetSnapshot());
                        CheckRulesNavigation(fixture, shell, root.Find("Watermelon navigation"), "合成图鉴 · " + WatermelonArtwork.ThemeNames[theme]);
                    }
                    page.CheckEndState();
                    CaptureHostTerminal(fixture, shell, page, root, "terminal-watermelon-theme-" + theme + (won ? "-goal" : "-lost"));
                    Require(!Get<bool>(page, "manuallyPaused"), "Terminal inspection did not substitute a paused-board cover");
                    Require(game.Score == data.BestScore, "Watermelon inspection does not replay scoring");
                }
                finally { Invoke(shell, "CloseModal"); Object.DestroyImmediate(root.gameObject); Object.DestroyImmediate(inert); }
            }
        }

        private static void CheckRulesNavigation(Fixture fixture, AppController shell, Transform navigation, string rulesTitle)
        {
            var home = (RectTransform)Icon(navigation, UiIconKind.Home).transform;
            var rules = (RectTransform)Icon(navigation, UiIconKind.Book).transform;
            var settings = (RectTransform)Icon(navigation, UiIconKind.Settings).transform;
            Require(home.anchoredPosition == new Vector2(56, -34) &&
                rules.anchoredPosition == new Vector2(536, -34) && settings.anchoredPosition == new Vector2(606, -34),
                navigation.name + " aligns Home, rules and settings across game pages");
            Require(home.sizeDelta == new Vector2(58, 58) && rules.sizeDelta == home.sizeDelta && settings.sizeDelta == home.sizeDelta,
                navigation.name + " preserves the complete navigation touch targets");
            fixture.Click(rules);
            var modal = Get<GameObject>(shell, "modal");
            Require(modal != null && Array.Exists(modal.GetComponentsInChildren<Text>(), t => t.text == rulesTitle) && modal.GetComponentInChildren<DialogSheetLayout>() != null,
                navigation.name + " opens its own game rules");
            DialogScreenshotAudit.TapBackdrop(modal.transform, "回到同一玩法", () => Get<GameObject>(shell, "modal") == null);
        }

        private static void CaptureHostTerminal(Fixture fixture, AppController shell, MonoBehaviour page, RectTransform root, string name)
        {
            var result = page.GetComponent<ResultPresentation>();
            Require(result != null && Get<GameObject>(shell, "modal") == null, name + " delays only the result overlay");
            fixture.Capture(name + "-waiting");
            result.Advance(0); result.Advance(.81f);
            Require(Get<GameObject>(shell, "modal") != null, name + " presents a real host result dialog");
            fixture.Capture(name + "-result");
            DialogScreenshotAudit.TapBackdrop(Get<GameObject>(shell, "modal").transform, "回看可重开的原终局",
                () => Get<GameObject>(shell, "modal") == null && FindCaption(root, "查看结算").interactable);
            fixture.Capture(name + "-inspect");
            fixture.CheckReviewLayout(root);
            fixture.Click((RectTransform)FindCaption(root, "查看结算").transform);
            Require(Get<GameObject>(shell, "modal") != null, name + " reopens the same real result");
            fixture.Capture(name + "-reopen");
        }
    }
}

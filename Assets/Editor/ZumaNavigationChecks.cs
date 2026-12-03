using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XanaduYonder.Core.Zuma;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.Zuma;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    // Runs production page coroutines with the direction-ready callback controlled by the fixture.
    // This checks presentation handoff, not Android's physical orientation delivery.
    [InitializeOnLoad]
    public static class ZumaNavigationChecks
    {
        private const string Pending = "Xanadu.ZumaNavigationChecks.Pending";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly StringBuilder Report = new StringBuilder();
        private static int assertions, cases, failures;

        static ZumaNavigationChecks() { EditorApplication.playModeStateChanged += StateChanged; }
        public static void Run()
        {
            SessionState.SetBool(Pending, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        private static void StateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            new GameObject("Zuma navigation checks").AddComponent<Runner>().StartCoroutine(AfterFrame());
        }
        private static IEnumerator AfterFrame()
        {
            yield return null;
            assertions = cases = failures = 0; Report.Clear(); var oldFont = UiFactory.Font;
            try
            {
                UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
                Check("exit retains the old canvas until the lobby handoff", ExitRetainsCanvas);
                Check("stale exit cannot release a newer presentation", StaleExit);
                Check("unfinished canvas cannot cover the host", HiddenConstruction);
                Check("entry publishes only a complete selection", ReadySelection);
                using (var sizes = new DialogGameViewSize())
                {
                    foreach (var size in new[] { new Vector2Int(1320, 720), new Vector2Int(1582, 720), new Vector2Int(2400, 1080) })
                    {
                        sizes.Set(size.x, size.y);
                        for (int frame = 0; frame < 10 && (Screen.width != size.x || Screen.height != size.y); frame++)
                            yield return null;
                        yield return CheckRendered("landscape reading and backdrop behavior at " + size, fixture => PauseSettings(fixture, size));
                        foreach (var control in new[] { "Home button", "主菜单" })
                            yield return CheckRendered("real exit from " + control + " at " + size, f => TapSelectionExit(f, control));
                    }
                }
                yield return CheckRendered("real corrupt-save error is presented before host hides", ReadySaveError);
                Check("Back cancels entry once without publishing a stale page", CancelEntry);
                Check("inactive Zuma cannot rotate another active game on resume", InactiveOrientation);
                Check("exit cancels an already-pressed skin button", PendingSkinButton);
                Check("exit blocks an already-pressed standard button", PendingStandardButton);
                Report.AppendLine("LIMITS: production Unity objects/coroutines; direction readiness is controlled, no device orientation or physical input.");
                Report.AppendLine((failures == 0 ? "ZUMA_NAVIGATION_CHECKS_PASS: " : "ZUMA_NAVIGATION_CHECKS_FAIL: ") + cases + " cases, " + assertions + " assertions, " + failures + " failures");
            }
            finally
            {
                UiFactory.Font = oldFont;
                var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../artifacts/logs"));
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "zuma-navigation-checks.txt"), Report.ToString());
                Debug.Log(Report.ToString()); EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
        }

        private static void ExitRetainsCanvas(Fixture f)
        {
            var canvas = f.AttachVisibleCanvas();
            var routine = (IEnumerator)Invoke(f.Page, "ExitRoutine", 7);
            Require(routine.MoveNext(), "Exit starts the direction wait");
            Require(f.OrientationRequests.Count == 1 && f.OrientationRequests[0] == ScreenOrientation.Portrait,
                "Explicit Zuma exit still requests portrait");
            Require(Get<GameObject>(f.Page, "canvasObject") == canvas && canvas.activeSelf,
                "The last Zuma picture stays visible throughout the direction wait");
            Require(!canvas.GetComponent<GraphicRaycaster>().enabled, "Retained picture cannot dispatch old dialog actions");
            Require(f.LobbyReturns == 0, "Lobby is not announced before readiness");
            CompleteDirection(routine, true);
            Require(!routine.MoveNext(), "Exit finishes after readiness");
            Require(f.LobbyReturns == 1 && Get<GameObject>(f.Page, "canvasObject") == null && !f.Page.IsVisible,
                "Canvas cleanup and one lobby handoff finish in the same continuation");
        }

        private static void StaleExit(Fixture f)
        {
            var canvas = f.AttachVisibleCanvas();
            var routine = (IEnumerator)Invoke(f.Page, "ExitRoutine", 7);
            Require(routine.MoveNext(), "Old exit reaches its wait");
            Set(f.Page, "navigationToken", 8);
            CompleteDirection(routine, true);
            Require(!routine.MoveNext(), "Superseded exit ends");
            Require(Get<GameObject>(f.Page, "canvasObject") == canvas && canvas.activeSelf && f.LobbyReturns == 0,
                "A stale callback cannot remove the active presentation or return the lobby");
        }

        private static void HiddenConstruction(Fixture f)
        {
            Set(f.Page, "assets", new ZumaAssets());
            Invoke(f.Page, "BuildCanvas");
            Require(!Get<GameObject>(f.Page, "canvasObject").activeSelf,
                "An unfinished Zuma canvas stays hidden while the host is still visible");
        }

        private static void ReadySelection(Fixture f)
        {
            var notifications = 0;
            SubscribeReady(f.Page, () =>
            {
                notifications++;
                var canvas = Get<GameObject>(f.Page, "canvasObject");
                Require(canvas != null && canvas.activeSelf, "New page is active before the host is hidden");
                Require(canvas.transform.Find("1280x720 safe game frame/Zuma scene/Map preview") != null,
                    "The actual selection content exists before the ready notification");
            });
            Set(f.Page, "data", ZumaSaveData.CreateNew());
            var routine = (IEnumerator)Invoke(f.Page, "EnterRoutine", 7);
            Require(routine.MoveNext(), "Entry first waits for orientation");
            Require(f.OrientationRequests.Count == 1 && f.OrientationRequests[0] == ScreenOrientation.LandscapeLeft,
                "Explicit Zuma entry still requests landscape");
            Require(Get<GameObject>(f.Page, "canvasObject") == null && notifications == 0,
                "Waiting entry leaves host presentation ownership intact");
            CompleteDirection(routine, true);
            Require(!routine.MoveNext(), "Ready entry completes");
            Require(notifications == 1 && !Get<bool>(f.Page, "transition"), "Exactly one complete selection is published");
            Require(!routine.MoveNext() && notifications == 1, "Completed entry cannot notify twice");
        }

        private static IEnumerator ReadySaveError(Fixture f)
        {
            Directory.CreateDirectory(f.Directory);
            File.WriteAllText(Path.Combine(f.Directory, "zuma-v1.json"), "{bad-json");
            var notifications = 0;
            SubscribeReady(f.Page, () =>
            {
                notifications++;
                Require(Get<ZumaView>(f.Page, "view").HasDialog, "Real load failure has its recovery dialog before handoff");
                Require(Get<GameObject>(f.Page, "canvasObject").activeSelf, "Recovery UI is visible before host hides");
            });
            var routine = (IEnumerator)Invoke(f.Page, "EnterRoutine", 7);
            Require(routine.MoveNext(), "Error fixture waits for orientation"); CompleteDirection(routine, true);
            Require(!routine.MoveNext() && notifications == 1, "A completed error page is published once");
            var canvas = Get<GameObject>(f.Page, "canvasObject").GetComponent<Canvas>();
            DialogScreenshotAudit.CaptureOverlay(canvas);
            Invoke(f.Page, "ConfirmReset");
            DialogScreenshotAudit.CaptureOverlay(canvas);
            yield return null;
            TapScrim(canvas, "返回存档恢复，损坏文件仍在", () =>
                canvas.GetComponentsInChildren<Text>().Any(t => t.text == "存档读取失败") &&
                File.ReadAllText(Path.Combine(f.Directory, "zuma-v1.json")) == "{bad-json");
            Require(canvas.GetComponentsInChildren<Text>().Any(t => t.text == "存档读取失败") &&
                File.ReadAllText(Path.Combine(f.Directory, "zuma-v1.json")) == "{bad-json",
                "Dismissing rebuild returns to recovery with the damaged save intact.");
            yield return null;
            TapScrim(canvas, "回大厅并保留损坏存档", () =>
                Get<bool>(f.Page, "leaving") && File.ReadAllText(Path.Combine(f.Directory, "zuma-v1.json")) == "{bad-json");
            Require(Get<bool>(f.Page, "leaving") && File.ReadAllText(Path.Combine(f.Directory, "zuma-v1.json")) == "{bad-json",
                "Dismissing recovery returns toward the lobby without overwriting the damaged save.");
        }

        private static IEnumerator PauseSettings(Fixture f, Vector2Int size)
        {
            Set(f.Page, "store", new ZumaSaveStore(f.Directory,
                id => (XanaduYonder.Core.Zuma.ZumaLevelDefinition)Invoke(f.Page, "ResolveLevel", id)));
            Set(f.Page, "data", ZumaSaveData.CreateNew());
            var routine = (IEnumerator)Invoke(f.Page, "EnterRoutine", 7);
            Require(routine.MoveNext(), "Settings fixture enters the real Zuma presentation.");
            CompleteDirection(routine, true);
            Require(!routine.MoveNext(), "The map selection is ready.");
            var canvas = Get<GameObject>(f.Page, "canvasObject").GetComponent<Canvas>();
            foreach (var label in canvas.GetComponentsInChildren<ZumaBitmapText>())
                Require(label.GetComponent<CanvasRenderer>() != null, "Selection bitmap text owns its renderer before a menu opens.");
            Require(Screen.width == size.x && Screen.height == size.y, "The fixture renders at the requested landscape size.");
            DialogScreenshotAudit.SetGameViewSize(canvas, size);
            if (EventSystem.current == null) canvas.gameObject.AddComponent<EventSystem>();
            var profile = Get<ZumaSaveData>(f.Page, "data").Profile;
            string map = profile.LastMapId, difficulty = profile.LastDifficultyId;
            Button SelectionButton(string name) => canvas.GetComponentsInChildren<Button>().Single(b => b.name == name);
            var originals = canvas.GetComponentsInChildren<ZumaSkinButton>();
            Require(originals.Length == 8 && originals.All(b => b.GetComponentInChildren<RawImage>().texture.name == "menu"),
                "All four temple choices and the four bottom navigation controls retain their original atlas skins.");
            Require(canvas.GetComponentsInChildren<GameNavigationTarget>().Length == 2 &&
                canvas.GetComponentsInChildren<UiIconGraphic>().Length == 2,
                "Only the two shared icon targets appear above the temple.");
            TapButton(canvas, SelectionButton("下一张地图"));
            Require(profile.LastMapId != map, "Original NEXT changes the map.");
            TapButton(canvas, SelectionButton("上一张地图"));
            Require(profile.LastMapId == map, "Original BACK restores the previous map.");
            foreach (var choice in ZumaHelpContent.Difficulties)
            {
                TapButton(canvas, SelectionButton(choice.Chinese));
                Require(profile.LastDifficultyId == choice.Id && SelectionButton(choice.Chinese)
                    .GetComponent<MenuAccessibilityDetails>().Selected, "Atlas and accessible selection follow " + choice.English);
            }
            TapButton(canvas, SelectionButton(ZumaHelpContent.Difficulties.Single(d => d.Id == difficulty).Chinese));
            CaptureView(canvas, size, "zuma-original-menu", "selection");
            TapButton(canvas, SelectionButton("Book button"));
            var reader = canvas.GetComponentInChildren<DialogSheetLayout>();
            Require(reader != null, "The Zuma book opens a landscape reading sheet.");
            foreach (string tab in new[] { "基本玩法", "英文对照", "难度说明" })
            {
                reader.GetComponentsInChildren<Button>().Single(b => b.GetComponentInChildren<Text>()?.text == tab).onClick.Invoke();
                Require(canvas.GetComponentInChildren<DialogSheetLayout>() == reader, "Changing chapters retains the reading sheet.");
                DialogSheetGeometryChecks.CompletePresentation(canvas.transform);
                DialogScreenshotAudit.CaptureSection(reader.transform, tab + " · 开头");
                reader.Reveal(reader.GetComponentsInChildren<Button>().Single(b => b.name == "关闭").GetComponent<RectTransform>());
                DialogScreenshotAudit.CaptureSection(reader.transform, tab + " · 末尾");
            }
            yield return null;
            TapScrim(canvas, "回选关页并保留地图、难度", () =>
                !Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaGame>(f.Page, "game") == null && profile.LastMapId == map &&
                profile.LastDifficultyId == difficulty);
            Require(!Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaGame>(f.Page, "game") == null &&
                profile.LastMapId == map && profile.LastDifficultyId == difficulty, "Closing help preserves the selected map and difficulty.");
            TapButton(canvas, SelectionButton("开始游戏"));
            var originalGame = Get<ZumaGame>(f.Page, "game");
            for (int tick = 0; tick < 600 && originalGame.Snapshot().Phase == "intro"; tick++) originalGame.Tick();
            var before = originalGame.Snapshot();
            Require(before.Phase == "play", "PLAY starts a live session.");
            var swap = canvas.GetComponentsInChildren<ZumaSkinButton>().Single(b => b.GetComponentInChildren<ZumaBitmapText>() != null);
            TapButton(canvas, swap);
            var swapped = originalGame.Snapshot();
            Require(swapped.Revision == before.Revision + 1 && swapped.Frog.CurrentColor == before.Frog.NextColor &&
                swapped.Frog.NextColor == before.Frog.CurrentColor && swapped.Bullets.Length == before.Bullets.Length,
                "Real SWAP exchanges the two balls exactly once and does not fire.");
            TapButton(canvas, canvas.GetComponentsInChildren<ZumaSkinButton>().Single(b => b != swap));
            Require(!Get<bool>(f.Page, "running") && canvas.GetComponentInChildren<DialogSheetLayout>() != null &&
                originalGame.Snapshot().Bullets.Length == swapped.Bullets.Length, "Original MENU pauses without firing.");
            DialogScreenshotAudit.CaptureOverlay(canvas);
            Invoke(f.Page, "ShowFeedbackSettings");
            var sheet = canvas.GetComponentInChildren<DialogSheetLayout>();
            Require(sheet != null && sheet.GetComponentInParent<RectMask2D>() == null,
                "The settings surface is outside the letterboxed gameplay mask.");
            DialogSheetGeometryChecks.CompletePresentation(canvas.transform);
            DialogScreenshotAudit.CaptureOverlay(canvas);
            yield return null;
            TapScrim(canvas, "回到暂停菜单", () => canvas.GetComponentsInChildren<Button>().Any(b => b.name == "继续游戏") &&
                !Get<bool>(f.Page, "running"));
            Require(canvas.GetComponentInChildren<DialogSheetLayout>() != null && canvas.GetComponentsInChildren<Button>().Any(b => b.name == "继续游戏") &&
                !Get<bool>(f.Page, "running"), "The pause menu returns exactly once.");
            yield return null;
            TapScrim(canvas, "恢复原对局", () => Get<bool>(f.Page, "running") && !Get<ZumaView>(f.Page, "view").HasDialog);
            Require(Get<bool>(f.Page, "running") && !Get<ZumaView>(f.Page, "view").HasDialog, "Tapping out of pause resumes the same run.");
            var game = Get<ZumaGame>(f.Page, "game");
            var snapshot = game.Snapshot();
            var level = (ZumaLevelDefinition)Invoke(f.Page, "ResolveLevel", snapshot.MapId);
            Invoke(f.Page, "ShowSelection");
            Invoke(f.Page, "ShowContinuePrompt");
            DialogScreenshotAudit.CaptureOverlay(canvas);
            yield return null;
            TapScrim(canvas, "回选关页并保留旧档", () =>
                !Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaSaveData>(f.Page, "data").Session.SessionId == snapshot.SessionId);
            Require(!Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaSaveData>(f.Page, "data").Session != null,
                "Dismissing the saved-game sheet preserves the previous session on map selection.");
            TapButton(canvas, SelectionButton("开始游戏"));
            DialogScreenshotAudit.CaptureOverlay(canvas);
            yield return null;
            TapScrim(canvas, "取消换局并保留旧档", () =>
                !Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaSaveData>(f.Page, "data").Session.SessionId == snapshot.SessionId);
            Require(!Get<ZumaView>(f.Page, "view").HasDialog && Get<ZumaSaveData>(f.Page, "data").Session.SessionId == snapshot.SessionId,
                "Dismissing the new-game confirmation preserves the old session.");
            TapButton(canvas, SelectionButton("开始游戏"));
            TapButton(canvas, SelectionButton("继续对局"));
            Require(Get<ZumaGame>(f.Page, "game").Snapshot().SessionId == snapshot.SessionId && Get<bool>(f.Page, "running"),
                "PLAY can continue the original saved session after browsing the map.");
            // Exercise both terminal presentations with snapshots accepted by the production restore validator.
            for (int batch = 0; batch < 150 && game.Snapshot().Phase != "lost"; batch++)
                for (int tick = 0; tick < 200; tick++) game.Tick();
            snapshot = game.Snapshot();
            Require(snapshot.Phase == "lost", "An unattended real run reaches the loss condition.");
            foreach (bool won in new[] {false, true})
            {
                if (won)
                {
                    snapshot.SessionId = Guid.NewGuid().ToString("N");
                    snapshot.ResultCommitted = false; snapshot.ResultAcknowledged = false;
                    snapshot.Phase = "won"; snapshot.EndReached = false; snapshot.Generating = false;
                    snapshot.OutroInitialized = true; snapshot.OutroPosition = level.PathLength;
                    snapshot.Score = ZumaDifficulty.Get(snapshot.DifficultyId).GaugeScore + 100;
                }
                var restored = ZumaGame.Restore(level, snapshot);
                Invoke(f.Page, "ShowRun", level, restored, false);
                Invoke(f.Page, "ShowResult");
                DialogScreenshotAudit.CaptureOverlay(canvas);
                var score = canvas.GetComponentInChildren<DialogSheetLayout>();
                CheckTextSampling(score);
                score.GetComponentsInChildren<Button>().Single(b => b.name == "成绩明细").onClick.Invoke();
                DialogSheetGeometryChecks.CompleteDismissal(score.transform);
                DialogScreenshotAudit.CaptureOverlay(canvas);
                var detail = canvas.GetComponentInChildren<DialogSheetLayout>();
                CheckTextSampling(detail);
                if (!won && size.x == 1582)
                {
                    var label = detail.GetComponentsInChildren<Text>().Single(t => t.text == "成绩明细");
                    var sampled = label.GetComponent<DialogSampledText>();
                    float initialDensity = sampled.RenderedPixelsPerUnit;
                    var typography = detail.GetComponentInParent<DialogTypography>();
                    typography.SetTextScale(2);
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    DialogSheetGeometryChecks.CompletePresentation(detail.transform);
                    Require(detail.CanScroll && detail.NormalizedPosition >= .98f,
                        "An oversized sheet starts at its title even with an initial action selected.");
                    detail.NormalizedPosition = .4f;
                    float position = detail.NormalizedPosition;
                    var readerFocus = detail.GetComponentsInChildren<Text>().Single(t => t.text == "最高连击");
                    var accessibility = detail.GetComponentInParent<MenuAccessibility>();
                    accessibility.FocusNode(readerFocus);
                    Require(Get<Component>(accessibility, "focused") == readerFocus,
                        "Touch exploration focuses a score label independently of UGUI selection.");
                    using (var expanded = new DialogGameViewSize())
                    {
                        expanded.Set(2400, 1080);
                        for (int n = 0; n < 20 && Screen.width != 2400; n++) yield return null;
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        Require(detail == canvas.GetComponentInChildren<DialogSheetLayout>() &&
                            Get<ZumaGame>(f.Page, "game") == restored && !detail.IsPresenting &&
                            detail.GetComponentsInChildren<Text>().Single(t => t.text == "成绩明细") == label &&
                            sampled.RenderedPixelsPerUnit > initialDensity && Get<Component>(accessibility, "focused") == readerFocus,
                            "Expanding the Android window redraws the same visible score details with denser glyphs.");
                        CheckTextSampling(detail);
                        Require(!detail.CanScroll || Mathf.Abs(detail.NormalizedPosition - position) < .06f,
                            $"Detail reading position survives expansion ({position:F2} to {detail.NormalizedPosition:F2}).");
                        CaptureView(canvas, new Vector2Int(2400, 1080), "zuma-live-details", "expanded");
                        var last = detail.GetComponentsInChildren<DialogMenuButton>().Single();
                        DialogMenuButton.SelectByKeyboard(last, EventSystem.current);
                        last.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Down });
                    }
                    for (int n = 0; n < 20 && Screen.width != size.x; n++) yield return null;
                    yield return null;
                    var focused = EventSystem.current.currentSelectedGameObject;
                    var scroller = detail.GetComponentInChildren<ScrollRect>();
                    var corners = new Vector3[4];
                    ((RectTransform)focused.transform).GetWorldCorners(corners);
                    Require(focused.name == "返回成绩" && corners.All(c =>
                        scroller.viewport.rect.Contains(scroller.viewport.InverseTransformPoint(c), true) ||
                        Mathf.Abs(scroller.viewport.InverseTransformPoint(c).y - scroller.viewport.rect.yMin) < 1),
                        "The deliberately focused trailing action remains visible in the reduced window.");
                    CheckTextSampling(detail);
                    typography.SetTextScale(1);
                }
                yield return null;
                TapScrim(canvas, "回原成绩面板", () =>
                    canvas.GetComponentsInChildren<Button>().Any(b => b.name == "成绩明细") && Get<ZumaGame>(f.Page, "game") == restored);
                Require(canvas.GetComponentsInChildren<Button>().Any(b => b.name == "成绩明细"), "Dismissing the score details returns to the match result.");
                yield return null;
                TapScrim(canvas, "回看未确认的终局", () =>
                    Get<ZumaGame>(f.Page, "game") == restored && !restored.Snapshot().ResultAcknowledged &&
                    !Get<ZumaView>(f.Page, "view").HasDialog);
                Require(Get<ZumaGame>(f.Page, "game") == restored && !restored.Snapshot().ResultAcknowledged &&
                    !Get<ZumaView>(f.Page, "view").HasDialog, "Dismissing the result preserves its unacknowledged terminal field.");
            }
        }

        private static void TapScrim(Canvas canvas, string destination, Func<bool> reached)
        {
            var shade = canvas.GetComponentInChildren<DialogOutsideTap>();
            Require(shade != null, "The current Zuma window has a dismissible scrim.");
            DialogScreenshotAudit.TapBackdrop(shade.transform, destination, reached);
        }

        private static void CancelEntry(Fixture f)
        {
            var notifications = 0; SubscribeReady(f.Page, () => notifications++);
            Set(f.Page, "data", ZumaSaveData.CreateNew());
            var routine = (IEnumerator)Invoke(f.Page, "EnterRoutine", 7);
            Require(routine.MoveNext(), "Cancelable entry is awaiting direction");
            f.Page.HandleBack();
            int token = Get<int>(f.Page, "navigationToken");
            Require(token > 7, "Back invalidates pending entry immediately");
            f.Page.HandleBack(); f.Page.Exit();
            Require(Get<int>(f.Page, "navigationToken") == token, "Repeated Back/Exit does not restart the exit wait");
            CompleteDirection(routine, true);
            Require(!routine.MoveNext() && notifications == 0 && Get<GameObject>(f.Page, "canvasObject") == null,
                "Late entry readiness cannot build a stale canvas after cancellation");
        }

        private static void InactiveOrientation(Fixture f)
        {
            Set(f.Page, "visible", false); Set(f.Page, "transition", false);
            f.Page.HostActivity(false);
            f.Page.HostActivity(true);
            Require(f.OrientationRequests.Count == 0,
                "Inactive Zuma never requests an orientation when another game resumes");
        }

        private static void TapButton(Canvas canvas, Button button)
        {
            WithRenderedCanvas(canvas, (camera, _) =>
            {
                var rect = (RectTransform)button.transform;
                var pointer = new PointerEventData(EventSystem.current) {
                    position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)),
                    button = PointerEventData.InputButton.Left, pointerId = 0, eligibleForClick = true
                };
                var hits = new List<RaycastResult>();
                canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
                Require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject) == button.gameObject,
                    "The topmost rendered hit dispatches to " + button.name + " at " + pointer.position + "; hits: " +
                        string.Join(", ", hits.Select(hit => hit.gameObject.name)));
                pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
                int count = 0;
                void Count() => count++;
                button.onClick.AddListener(Count);
                pointer.pointerPress = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Require(count == 0, "Press waits for release on " + button.name);
                ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerClickHandler);
                Require(count == 1, "One touch activates " + button.name + " exactly once.");
                if (button != null) button.onClick.RemoveListener(Count);
            });
        }

        private static IEnumerator TapSelectionExit(Fixture f, string name)
        {
            Set(f.Page, "data", ZumaSaveData.CreateNew());
            var enter = (IEnumerator)Invoke(f.Page, "EnterRoutine", 7);
            Require(enter.MoveNext(), "A fresh selection waits for orientation.");
            CompleteDirection(enter, true);
            Require(!enter.MoveNext(), "The real selection is ready for " + name);
            var canvas = Get<GameObject>(f.Page, "canvasObject").GetComponent<Canvas>();
            if (EventSystem.current == null) canvas.gameObject.AddComponent<EventSystem>();
            TapButton(canvas, canvas.GetComponentsInChildren<Button>().Single(b => b.name == name));
            Require(Get<bool>(f.Page, "leaving") && f.OrientationRequests.Last() == ScreenOrientation.Portrait &&
                !canvas.GetComponent<GraphicRaycaster>().enabled, "The exit starts one protected return to the lobby.");
            yield break;
        }

        private static void CheckTextSampling(DialogSheetLayout sheet)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var text in sheet.GetComponentsInChildren<Text>())
            {
                if (text.canvasRenderer.cull) continue; // The GPU receives this mesh only after reveal.
                var rect = text.rectTransform;
                float displayPixels = Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null, rect.position),
                    RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(Vector3.up)));
                float raster = text.GetComponent<DialogSampledText>().RenderedPixelsPerUnit;
                Require(raster + .01f >= displayPixels,
                    $"{text.text} uses {raster} font atlas pixels per unit at {displayPixels:F2} display pixels.");
            }
        }

        private static void CaptureView(Canvas canvas, Vector2Int size, string folder, string name)
        {
            var root = Environment.GetEnvironmentVariable("XANADU_DIALOG_AUDIT");
            if (string.IsNullOrEmpty(root)) return;
            var directory = Path.Combine(root, folder);
            Directory.CreateDirectory(directory);
            WithRenderedCanvas(canvas, (_, target) =>
            {
                var previousTarget = RenderTexture.active;
                var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(directory, $"{name}-{size.x}x{size.y}.png"), image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previousTarget;
                    Object.DestroyImmediate(image);
                }
            });
        }

        private static void WithRenderedCanvas(Canvas canvas, Action<Camera, RenderTexture> inspect)
        {
            var camera = new GameObject("Zuma render fixture", typeof(Camera)).GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            try
            {
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.planeDistance = 1;
                canvas.worldCamera = camera;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                inspect(camera, target);
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(camera.gameObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void PendingSkinButton(Fixture f)
        {
            var canvas = f.AttachVisibleCanvas(); var commands = 0;
            var button = ZumaArt.Button(canvas.transform, Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                100, 100, 180, 72, () => commands++);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new UnityEngine.EventSystems.PointerEventData(null) {
                pointerId = -1,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            Require(RectTransformUtility.RectangleContainsScreenPoint(rect, pointer.position), "Late release fixture hits the real skin button");
            button.OnPointerDown(pointer);
            var routine = (IEnumerator)Invoke(f.Page, "ExitRoutine", 7);
            Require(routine.MoveNext(), "Pressed skin fixture reaches exit wait");
            button.OnPointerUp(pointer);
            Require(commands == 0, "Cached pointerUp cannot trigger an old RESET/RETRY action while exiting");
            Require(button.gameObject.activeInHierarchy, "Canceling a press preserves the old button image");
        }

        private static void PendingStandardButton(Fixture f)
        {
            var canvas = f.AttachVisibleCanvas(); var commands = 0;
            var button = UiFactory.Button(canvas.transform, "Old dialog action", 100, 100, 180, 72, () => commands++);
            var pointer = new UnityEngine.EventSystems.PointerEventData(null) { pointerId = -1 };
            button.OnPointerDown(pointer);
            var routine = (IEnumerator)Invoke(f.Page, "ExitRoutine", 7);
            Require(routine.MoveNext(), "Pressed standard fixture reaches exit wait");
            button.OnPointerUp(pointer); button.OnPointerClick(pointer);
            Require(commands == 0, "Cached click cannot trigger an old standard-button action while exiting");
            Require(button.gameObject.activeInHierarchy, "Disabling input preserves the old standard button image");
        }

        private static void CompleteDirection(IEnumerator routine, bool ready)
        {
            var callback = (Action<bool>)routine.Current.GetType().GetField("completed", Fields).GetValue(routine.Current);
            callback(ready);
        }
        private static void SubscribeReady(ZumaPage page, Action callback)
        {
            var ready = typeof(ZumaPage).GetEvent("PresentationReady", Fields);
            Require(ready != null, "Page exposes a complete-presentation handoff");
            ready.AddEventHandler(page, callback);
        }
        private static void Check(string name, Action<Fixture> check)
        {
            cases++;
            try { using (var f = new Fixture()) check(f); Report.AppendLine("PASS " + name); }
            catch (Exception e) { failures++; Report.AppendLine("FAIL " + name + "\n" + e); }
        }
        private static IEnumerator CheckRendered(string name, Func<Fixture, IEnumerator> run)
        {
            cases++;
            using (var fixture = new Fixture())
            {
                var steps = run(fixture);
                while (true)
                {
                    bool more;
                    try { more = steps.MoveNext(); }
                    catch (Exception e) { failures++; Report.AppendLine("FAIL " + name + "\n" + e); yield break; }
                    if (!more) break;
                    yield return steps.Current;
                }
                Report.AppendLine("PASS " + name);
            }
        }
        private static void Require(bool condition, string message)
        { assertions++; if (!condition) throw new InvalidOperationException(message); }
        private static T Get<T>(object target, string name) { return (T)target.GetType().GetField(name, Fields).GetValue(target); }
        private static void Set(object target, string name, object value) { target.GetType().GetField(name, Fields).SetValue(target, value); }
        private static object Invoke(object target, string name, params object[] args)
        {
            try { return target.GetType().GetMethod(name, Fields).Invoke(target, args); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }
        private sealed class Fixture : IDisposable
        {
            internal readonly ZumaPage Page;
            internal readonly string Directory = Path.Combine(Path.GetTempPath(), "zuma-navigation-" + Guid.NewGuid().ToString("N"));
            internal int LobbyReturns;
            internal readonly List<ScreenOrientation> OrientationRequests = new List<ScreenOrientation>();
            private readonly GameObject host = new GameObject("Zuma navigation fixture");
            internal Fixture()
            {
                Page = host.AddComponent<ZumaPage>(); Page.enabled = false;
                Page.Initialize(() => LobbyReturns++, () => false, () => false, (a, b) => true, null);
                Set(Page, "requestOrientation", (Action<ScreenOrientation>)OrientationRequests.Add);
                Set(Page, "store", new ZumaSaveStore(Directory, id => null));
                Set(Page, "visible", true); Set(Page, "transition", true); Set(Page, "navigationToken", 7);
            }
            internal GameObject AttachVisibleCanvas()
            {
                var canvas = new GameObject("Existing Zuma picture", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                canvas.transform.SetParent(host.transform, false); Set(Page, "canvasObject", canvas); return canvas;
            }
            public void Dispose()
            {
                Set(Page, "store", null); Object.DestroyImmediate(host);
                if (System.IO.Directory.Exists(Directory)) System.IO.Directory.Delete(Directory, true);
            }
        }
        private sealed class Runner : MonoBehaviour { }
    }
}

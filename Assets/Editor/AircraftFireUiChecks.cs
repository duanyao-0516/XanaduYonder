using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Core.AircraftFire;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.AircraftFire;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    [InitializeOnLoad]
    public static class AircraftFireUiChecks
    {
        private const string Pending = "Xanadu.AircraftFireUiChecks.Pending";
        private static int checks;
        private static string output;
        static AircraftFireUiChecks() { EditorApplication.playModeStateChanged += StateChanged; }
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
            new GameObject("Aircraft UI checks").AddComponent<Runner>().StartCoroutine(Execute());
        }
        private sealed class Runner : MonoBehaviour { }
        private static IEnumerator Execute()
        {
            yield return null;
            output = Path.GetFullPath("artifacts/aircraft-fire-ui"); Directory.CreateDirectory(output);
            try
            {
                UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
                foreach (var size in new[] { new Vector2Int(720, 960), new Vector2Int(720, 1320), new Vector2Int(720, 1600) }) Check(size);
                var report = "AIRCRAFT_FIRE_UI_PASS: " + checks + " assertions; production UGUI + Camera.Render; isolated in-memory profile.\n";
                File.WriteAllText(Path.Combine(output, "report.txt"), report); Debug.Log(report); EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(output, "report.txt"), "AIRCRAFT_FIRE_UI_FAIL: " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        }
        private static void Check(Vector2Int size)
        {
            using (var f = new Fixture(size))
            {
                var home = 0; var allowed = true; var soundEnabled = false; Action closeSettings = null;
                var page = f.Root.gameObject.AddComponent<AircraftFirePage>();
                page.Initialize(f.Root, () => home++, done => { allowed = false; closeSettings = done; },
                    () => allowed, () => soundEnabled, () => false, null, new AircraftFireSaveData());
                page.enabled = false; page.Enter(); page.LayoutNow();
                Require(page.Game == null, "Lobby entry opens the original menu without creating a game");
                foreach (var name in new[] { "Aircraft help", "Aircraft settings", "Aircraft home", "经典模式", "关卡模式", "历史成绩" }) f.CheckHit(name);
                f.CheckActionColumn(f.Find("Aircraft original mode menu"), "经典模式", "关卡模式", "历史成绩");
                f.Capture("entry");
                page.LayoutEntryNavigation(30, 42, 58);
                var pageBounds = f.Bounds(f.Root);
                float scale = pageBounds.width / 640;
                foreach (var name in new[] { "Aircraft home", "Aircraft help", "Aircraft settings" })
                {
                    var visible = f.Find(name);
                    var surface = f.Bounds(visible);
                    var touch = f.Bounds(visible.GetComponent<GameNavigationTarget>().Hit);
                    Require(surface.yMax <= pageBounds.yMax - (58 + 35) * scale &&
                        touch.yMax <= pageBounds.yMax - 58 * scale + 1 &&
                        touch.xMin >= pageBounds.xMin + 30 * scale - 1 &&
                        touch.xMax <= pageBounds.xMax - 42 * scale + 1,
                        name + " and its complete touch target stay below the cutout and inside the side insets after rendering");
                    f.CheckHit(name);
                }
                f.Capture("entry-asymmetric-insets");
                page.LayoutNow();
                f.CheckEntryReader();
                f.Click("Aircraft help");
                Require(page.HasDialog && page.Game == null, "Entry help opens without starting gameplay");
                var behind = f.Find("经典模式").GetComponent<Button>();
                Require(!behind.IsInteractable(), "Entry actions reject keyboard navigation while help is open");
                ExecuteEvents.Execute(behind.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                Require(page.HasDialog && page.Game == null, "Submitting a previously selected mode cannot start a game behind help");
                page.Advance(.1f);
                Require(page.Game == null && !page.Pointer.HasOwner, "Help keeps the entry idle and releases pointer");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "知道了");
                var reading = f.Find("Reading area");
                var instructions = reading.GetComponentInChildren<Text>();
                Require(instructions.preferredHeight <= reading.rect.height + .5f, "Standard help shows its entire final line");
                f.Capture("help");
                f.Find("Aircraft Help overlay").GetComponent<DialogTypography>().SetTextScale(1.6f);
                f.ScrollToLastLine(reading, instructions);
                f.Capture("help-large-font-end", "大字号末段"); DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Help overlay"), "返回入口", () => !page.HasDialog && page.Game == null);
                Require(!page.HasDialog && page.Game == null, "Tapping outside help restores the entry");
                f.Click("Aircraft help"); f.Click("知道了");
                Require(!behind.IsInteractable() && DialogSheetLayout.BlocksNavigation,
                    "Dismissal prevents a second Submit or system Back from acting on the menu");
                ExecuteEvents.Execute(behind.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                Require(page.Game == null, "The previously focused mode cannot start while the sheet is leaving");
                DialogSheetGeometryChecks.CompleteRetiredSheets(f.Root);
                Require(behind.IsInteractable(), "Closing help releases the entry actions");
                f.Click("Aircraft settings");
                Require(closeSettings != null && page.Game == null, "Entry settings uses shared callback without starting gameplay");
                allowed = true; closeSettings();
                Require(!page.HasDialog && page.Game == null, "Closing settings returns to the entry");
                f.Click("历史成绩");
                Require(page.HasDialog && page.Game == null, "Records opens without creating a game");
                f.CheckScoreRows(new[] { "经典模式", "疯狂进攻", "关卡模式", "最高到达" }, "0", "0", "0", "尚无纪录");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "返回");
                f.Capture("records"); DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Records overlay"), "返回入口", () => !page.HasDialog && page.Game == null);
                Require(!page.HasDialog && page.Game == null, "Dismissing records preserves the entry");
                f.Click("经典模式");
                Require(page.Game.Mode == AircraftMode.Classic && page.Game.Phase == AircraftPhase.Running, "Classic menu action starts actual gameplay");
                var bounds = f.Bounds(page.Surface);
                Require(Mathf.Abs(bounds.width - size.x) < 1 && Mathf.Abs(bounds.height - size.y) < 1, "Battle fills full width and height");
                f.CheckHit("Aircraft pause");
                var heroX = page.Game.HeroX;
                var contact = f.Down(page.Surface, 10);
                contact.position += new Vector2(60, 0);
                ExecuteEvents.Execute(page.Surface.gameObject, contact, ExecuteEvents.dragHandler);
                Require(page.Game.HeroX > heroX, "Real UGUI drag moves the hero relatively");
                var other = f.Down(page.Surface, 11); other.position -= new Vector2(120, 0);
                var afterOwner = page.Game.HeroX;
                ExecuteEvents.Execute(page.Surface.gameObject, other, ExecuteEvents.dragHandler);
                Require(page.Game.HeroX == afterOwner, "Second touch cannot steal movement");
                ExecuteEvents.Execute(page.Surface.gameObject, contact, ExecuteEvents.pointerUpHandler);
                for (var i = 0; i < 300; i++) page.Advance(1f / 60);
                Require(page.Game.ElapsedTime > 4, "Simulation advances through gameplay");
                f.Capture("playing");
                page.SetForeground(false); page.SetForeground(true); page.Advance(.01f);
                Require(page.Game.Phase == AircraftPhase.Paused && page.HasDialog, "Background return remains paused");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "继续飞行", "重开选项", "主菜单");
                f.Capture("paused"); DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Pause overlay"), "恢复原对局", () => !page.HasDialog && page.Game.Phase == AircraftPhase.Running);
                Require(!page.HasDialog && page.Game.Phase == AircraftPhase.Running, "Outside pause resumes the same flight");
                f.Click("Aircraft pause"); f.Click("主菜单"); f.Click("关卡模式");
                Require(page.Game.Mode == AircraftMode.Level && page.Game.Stage == 1 && page.Game.Phase == AircraftPhase.Running, "Level menu action starts seven-stage game");
                f.Click("Aircraft pause");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "继续飞行", "重新开始", "主菜单");
                f.Click("继续飞行");
                typeof(AircraftGame).GetProperty("Stage").SetValue(page.Game, AircraftRules.StageCount);
                var boss = SpawnEnemy(page.Game, AircraftEnemyKind.Boss, AircraftGame.Width / 2, page.Game.Height - 172);
                typeof(AircraftEnemy).GetProperty("Hp").SetValue(boss, 30);
                typeof(AircraftGame).GetProperty("Bombs").SetValue(page.Game, 1);
                page.Advance(1f / 60); f.Click("Aircraft bomb");
                Require(page.Game.Phase == AircraftPhase.Completed, "Clearing the last boss completes the level run");
                for (int i = 0; i < 9; i++) page.Advance(.1f);
                f.CheckScoreRows(new[] { "本局得分", "最高纪录" }, page.Game.Score.ToString("N0"), page.BestScore.ToString("N0"));
                f.CheckActionColumn(f.Find("Aircraft dialog"), "再来一局", "主菜单");
                f.Capture("complete"); DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Result overlay"), "回看通关局面", () => !page.HasDialog && page.Game.Phase == AircraftPhase.Completed);
                Require(!page.HasDialog && page.Game.Phase == AircraftPhase.Completed, "Outside a win preserves the completed game for review");
                f.Click("Aircraft pause"); f.Click("主菜单"); f.Click("经典模式");
                f.Click("Aircraft pause"); f.Click("重开选项");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "重新开始", "疯狂进攻", "返回暂停菜单");
                f.Capture("restart"); DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Restart overlay"), "返回当前暂停菜单", () => page.HasDialog && page.Game.Phase == AircraftPhase.Paused);
                Require(page.HasDialog && page.Game.Phase == AircraftPhase.Paused, "Backing from restart options keeps the same game paused");
                f.Click("重开选项"); f.Click("疯狂进攻");
                Require(page.Game.Mode == AircraftMode.Classic && page.Game.Crazy, "Pause choice starts crazy classic difficulty");
                // Set up the final life, then use the real collision path. The page
                // must finish the original death frames before offering actions.
                typeof(AircraftGame).GetProperty("Lives").SetValue(page.Game, 1);
                typeof(AircraftGame).GetProperty("HeroInvulnerability").SetValue(page.Game, 0f);
                SpawnEnemy(page.Game, AircraftEnemyKind.Medium, page.Game.HeroX, page.Game.HeroY);
                page.Advance(1f / 60);
                Require(page.Game.Phase == AircraftPhase.GameOver && !page.HasDialog, "Terminal collision has a noninteractive animation tail");
                var firstDeath = f.Find("Hero explosion").GetComponent<Image>().sprite;
                page.Advance(.1f); page.Advance(.1f);
                Require(f.Find("Hero explosion").GetComponent<Image>().sprite != firstDeath, "Terminal explosion advances original sprite frames");
                for (var i = 0; i < 8; i++) page.Advance(.1f);
                Require(page.HasDialog, "Result appears after terminal animation");
                f.CheckScoreRows(new[] { "本局得分", "最高纪录" }, page.Game.Score.ToString("N0"), page.BestScore.ToString("N0"));
                f.CheckActionColumn(f.Find("Aircraft dialog"), "继续挑战 · 本局复活一次", "再来一局", "主菜单");
                f.Capture("result");
                var ended = page.Game;
                DialogScreenshotAudit.TapBackdrop(f.Find("Aircraft Result overlay"), "回看本次坠机，保留复活机会",
                    () => !page.HasDialog && page.Game == ended && ended.CanRevive && ended.Phase == AircraftPhase.GameOver);
                f.Click("Aircraft pause");
                f.Click("继续挑战 · 本局复活一次"); Require(page.Game.Phase == AircraftPhase.Running && page.Game.Lives == 3, "Offline revive starts real gameplay");
                typeof(AircraftGame).GetProperty("Lives").SetValue(page.Game, 1);
                typeof(AircraftGame).GetProperty("HeroInvulnerability").SetValue(page.Game, 0f);
                SpawnEnemy(page.Game, AircraftEnemyKind.Medium, page.Game.HeroX, page.Game.HeroY);
                page.Advance(1f / 60);
                for (int i = 0; i < 9; i++) page.Advance(.1f);
                Require(page.Game.Phase == AircraftPhase.GameOver && !page.Game.CanRevive, "A used revive cannot be repeated");
                f.CheckActionColumn(f.Find("Aircraft dialog"), "再来一局", "主菜单");
                f.Capture("result-after-revive", "复活已用尽");
                f.Click("主菜单"); f.Click("Aircraft home"); Require(home == 1, "Entry home reaches host exactly once");
                var sources = page.GetComponents<AudioSource>();
                foreach (var source in sources) source.mute = true;
                soundEnabled = true;
                f.Click("经典模式"); page.Advance(1f / 60);
                Require(sources.Any(source => source.loop && source.isPlaying), "The active run starts its own music source.");
                page.Leave(); Require(!page.gameObject.activeSelf, "Leave deactivates full-screen page");
                Require(sources.All(source => !source.isPlaying), "Leaving stops every game-owned audio source.");
            }
            CheckRecoveredRecords(size);
        }

        private static AircraftEnemy SpawnEnemy(AircraftGame game, AircraftEnemyKind kind, float x, float y)
        {
            return (AircraftEnemy)typeof(AircraftGame).GetMethod("SpawnEnemy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { kind, x, y, 0f });
        }

        private static void CheckRecoveredRecords(Vector2Int size)
        {
            string path = Path.Combine(Path.GetTempPath(), "aircraft-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            try
            {
                var store = new AircraftFireSaveStore(path);
                var previous = new AircraftFireSaveData { ClassicBestScore = long.MaxValue, CrazyBestScore = 120000, LevelBestScore = 9000, HighestStage = 7 };
                File.WriteAllText(store.SavePath + ".bak", AircraftFireSaveCodec.Encode(previous));
                using (var f = new Fixture(size))
                {
                    var page = f.Root.gameObject.AddComponent<AircraftFirePage>();
                    page.Initialize(f.Root, () => {}, _ => {}, () => true, () => false, () => false, null, initialStore: store);
                    page.enabled = false; page.Enter(); f.Click("历史成绩");
                    Require(page.SaveError != null, "A backup-only record offers retry");
                    f.Find("Aircraft Records overlay").GetComponent<DialogTypography>().SetTextScale(1.6f);
                    f.CheckScoreRows(new[] { "经典模式", "疯狂进攻", "关卡模式", "最高到达" },
                        long.MaxValue.ToString("N0"), 120000.ToString("N0"), 9000.ToString("N0"), "第 7 关");
                    f.CheckActionColumn(f.Find("Aircraft dialog"), "返回", "从备份修复主存档");
                    f.Capture("records-retry-large-font", "备份恢复与大字号");
                    f.Click("从备份修复主存档");
                    Require(page.HasDialog && page.SaveError == null && File.Exists(store.SavePath), "Retry restores the main file and keeps records open");
                    f.CheckActionColumn(f.Find("Aircraft dialog"), "返回");
                    f.Click("返回");
                    Require(!page.HasDialog && page.Game == null, "Returning from records keeps the original menu");
                }
                File.WriteAllText(store.SavePath, "damaged primary");
                File.WriteAllText(store.SavePath + ".bak", "damaged backup");
                using (var f = new Fixture(size))
                {
                    var page = f.Root.gameObject.AddComponent<AircraftFirePage>();
                    page.Initialize(f.Root, () => {}, _ => {}, () => true, () => false, () => false, null,
                        initialStore: new AircraftFireSaveStore(path));
                    page.enabled = false; page.Enter(); f.Click("历史成绩");
                    f.Find("Aircraft Records overlay").GetComponent<DialogTypography>().SetTextScale(1.6f);
                    f.CheckActionColumn(f.Find("Aircraft dialog"), "返回", "重新读取纪录");
                    var warning = f.Find("Record recovery note").GetComponent<Text>();
                    Require(warning.text.Contains("正分") && warning.text.Contains("原文件") &&
                        warning.cachedTextGenerator.characterCountVisible == warning.text.Length,
                        "Damaged data explains how to recover with every character visible");
                    f.Capture("records-damaged", "主备档均损坏");
                    f.Click("重新读取纪录");
                    Require(File.ReadAllText(store.SavePath) == "damaged primary" && File.ReadAllText(store.SavePath + ".bak") == "damaged backup" &&
                        !page.NeedsCheckpointRetry, "Rereading two damaged records keeps their bytes and avoids background writes");
                    File.WriteAllText(store.SavePath + ".bak", AircraftFireSaveCodec.Encode(previous));
                    f.Click("重新读取纪录");
                    Require(page.SaveError == null && page.BestScore == long.MaxValue &&
                        AircraftFireSaveCodec.TryDecode(File.ReadAllText(store.SavePath), out var recovered, out _) &&
                        recovered.HighestStage == 7, "Retry reloads a restored backup, merges all scores and repairs primary");
                    f.CheckActionColumn(f.Find("Aircraft dialog"), "返回");
                }
            }
            finally { Directory.Delete(path, true); }
        }

        private static void Require(bool pass, string reason) { if (!pass) throw new InvalidOperationException(reason); checks++; }
        private sealed class Fixture : IDisposable
        {
            internal readonly RectTransform Root;
            private readonly GameObject owner;
            private readonly Camera camera;
            private readonly RenderTexture target;
            private readonly EventSystem events;
            private readonly Vector2Int size;
            internal Fixture(Vector2Int size)
            {
                this.size = size; owner = new GameObject("Aircraft fixture");
                var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<RectTransform>();
                canvas.SetParent(owner.transform, false); canvas.sizeDelta = size;
                camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>(); camera.transform.SetParent(owner.transform, false);
                camera.enabled = false; camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true;
                camera.orthographicSize = size.y / 2f; camera.aspect = (float)size.x / size.y;
                camera.nearClipPlane = .1f; camera.farClipPlane = 100; camera.clearFlags = CameraClearFlags.SolidColor;
                target = new RenderTexture(size.x, size.y, 24); target.Create(); camera.targetTexture = target;
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; canvas.GetComponent<Canvas>().worldCamera = camera;
                Root = UiFactory.Rect(canvas, "Page", 0, 0, size.x, size.y); UiFactory.Stretch(Root);
                events = new GameObject("Events", typeof(EventSystem)).GetComponent<EventSystem>(); events.transform.SetParent(owner.transform, false);
            }
            internal RectTransform Find(string name)
            {
                foreach (RectTransform rect in Root.GetComponentsInChildren<RectTransform>()) if (rect.name == name) return rect;
                throw new InvalidOperationException("Missing active UI: " + name);
            }
            private void Flush() {
                DialogSheetGeometryChecks.CompleteRetiredSheets(Root);
                DialogSheetGeometryChecks.CompletePresentation(Root);
             Canvas.ForceUpdateCanvases(); camera.Render(); Canvas.ForceUpdateCanvases(); }
            internal Rect Bounds(RectTransform rect)
            {
                Flush(); var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                var a = RectTransformUtility.WorldToScreenPoint(camera, corners[0]); var b = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            private PointerEventData Pointer(RectTransform rect, int id)
            {
                Flush(); var data = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)), pointerId = id, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>(); events.RaycastAll(data, hits);
                Require(hits.Count > 0 && (hits[0].gameObject.transform == rect || hits[0].gameObject.transform.IsChildOf(rect)), "Raycast reaches " + rect.name);
                data.pointerCurrentRaycast = data.pointerPressRaycast = hits[0]; return data;
            }
            internal PointerEventData Down(RectTransform rect, int id)
            { var data = Pointer(rect, id); ExecuteEvents.ExecuteHierarchy(data.pointerCurrentRaycast.gameObject, data, ExecuteEvents.pointerDownHandler); return data; }
            internal void CheckHit(string name) { Pointer(Find(name), -1); }
            internal void CheckEntryReader()
            {
                var initial = AssistiveSupport.screenReaderStatusOverride;
                try
                {
                    AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
                    var entry = Find("Aircraft original entry").GetComponent<MenuAccessibility>();
                    Require(entry != null, "Aircraft menu publishes its own screen reader hierarchy");
                    Flush(); entry.Refresh();
                    var tree = AssistiveSupport.activeHierarchy;
                    var buttons = tree.rootNodes.Where(node => node.isActive && node.role == AccessibilityRole.Button).Select(node => node.label);
                    Require(buttons.SequenceEqual(new[] { "返回大厅", "玩法说明", "设置", "经典模式", "关卡模式", "历史成绩" }),
                        "The reader identifies all six entry controls in Chinese");
                    var records = Find("历史成绩").GetComponent<Button>();
                    Require(entry.Activate(records), "History opens from its screen reader action");
                    Flush();
                    var dialogReader = Find("Aircraft Records overlay").GetComponent<MenuAccessibility>();
                    dialogReader.Refresh();
                    Require(AssistiveSupport.activeHierarchy != tree && !entry.Activate(records),
                        "Only the foreground score card accepts a reader action");
                    Require(dialogReader.Activate(Find("返回").GetComponent<Button>()), "The reader closes records");
                    Flush();
                    entry.Refresh();
                    Require(AssistiveSupport.activeHierarchy == tree && events.currentSelectedGameObject == records.gameObject,
                        "Closing records returns the reader hierarchy and focus to the originating history button");
                }
                finally { AssistiveSupport.screenReaderStatusOverride = initial; }
            }
            internal void ScrollToLastLine(RectTransform reading, Text instructions)
            {
                var data = Pointer(reading, -1);
                var scroll = reading.GetComponent<ScrollRect>();
                Require(scroll != null && scroll.isActiveAndEnabled, "Large help text enables vertical scrolling");
                data.scrollDelta = Vector2.down * 1000;
                ExecuteEvents.ExecuteHierarchy(data.pointerCurrentRaycast.gameObject, data, ExecuteEvents.scrollHandler);
                var viewport = Bounds(reading);
                var content = Bounds(instructions.rectTransform);
                Require(Mathf.Abs(content.yMin - viewport.yMin) < 1 && content.height > viewport.height,
                    "Scrolling exposes the full final line of large help");
                Require(Bounds(Find("知道了")).yMax < viewport.yMin, "Help close action stays below the reading viewport");
            }
            internal void Click(string name)
            {
                var data = Pointer(Find(name), -1); var hit = data.pointerCurrentRaycast.gameObject;
                var clicked = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
                ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler);
                if (clicked != null) { ExecuteEvents.Execute(clicked, data, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(clicked, data, ExecuteEvents.pointerClickHandler); }
            }
            internal void CheckActionColumn(RectTransform owner, params string[] expected)
            {
                Flush();
                var buttons = owner.GetComponentsInChildren<Button>();
                Require(buttons.Select(button => button.name).SequenceEqual(expected), "Action order under " + owner.name);
                var first = Bounds((RectTransform)buttons[0].transform);
                var previous = first;
                float gap = 0;
                for (int i = 0; i < buttons.Length; i++)
                {
                    var button = buttons[i];
                    var bounds = Bounds((RectTransform)button.transform);
                    var caption = button.GetComponentInChildren<Text>();
                    var textBounds = Bounds(caption.rectTransform);
                    Require(Mathf.Abs(bounds.xMin - first.xMin) < 1 && Mathf.Abs(bounds.xMax - first.xMax) < 1 &&
                        Mathf.Abs(bounds.height - first.height) < 1, "Equal action edges and height: " + button.name);
                    Require(caption.alignment == TextAnchor.MiddleCenter && Vector2.Distance(textBounds.center, bounds.center) < 1,
                        "Action caption is centered in the touch target: " + button.name);
                    Require(caption.fontSize == buttons[0].GetComponentInChildren<Text>().fontSize &&
                        caption.cachedTextGenerator.characterCountVisible == caption.text.Length, "Uniform action type and full caption: " + button.name);
                    if (i > 0)
                    {
                        float actual = previous.yMin - bounds.yMax;
                        if (i == 1) gap = actual;
                        Require(actual > 0 && Mathf.Abs(actual - gap) < 1, "Consistent action spacing: " + button.name);
                    }
                    previous = bounds;
                }
                if (owner.name == "Aircraft dialog")
                {
                    var sheet = owner.GetComponentInParent<DialogSheetLayout>();
                    if (sheet != null) sheet.Reveal((RectTransform)buttons[buttons.Length - 1].transform);
                    var panel = Bounds(sheet == null ? owner : (RectTransform)sheet.transform);
                    var last = Bounds((RectTransform)buttons[buttons.Length - 1].transform);
                    Require(panel.yMin >= -.5f && panel.yMax <= size.y + .5f && last.yMin >= panel.yMin && last.yMax <= size.y,
                        "All dialog actions fit the visible window: " + string.Join(", ", expected));
                }
            }

            internal void CheckScoreRows(string[] keys, params string[] values)
            {
                Flush();
                var panel = Find("Aircraft dialog");
                var rows = panel.GetComponentsInChildren<Text>().Where(text => text.name == "Metric label")
                    .Select(text => text.transform.parent).ToArray();
                Require(rows.Length == keys.Length, "Each metric uses a separate key and value, without space padding");
                float left = 0, right = 0;
                var heading = Bounds(panel.Find("Dialog title") as RectTransform);
                var firstAction = Bounds((RectTransform)panel.GetComponentInChildren<Button>().transform);
                var previous = heading;
                for (int i = 0; i < rows.Length; i++)
                {
                    var label = rows[i].Find("Metric label").GetComponent<Text>();
                    var value = rows[i].Find("Metric value").GetComponent<Text>();
                    var keyRect = Bounds(label.rectTransform);
                    var valueRect = Bounds(value.rectTransform);
                    if (i == 0) { left = keyRect.xMin; right = valueRect.xMax; }
                    Require(label.text == keys[i] && value.text == values[i], "Metric contains its full persisted value: " + keys[i]);
                    Require(Mathf.Abs(keyRect.xMin - left) < 1 && Mathf.Abs(keyRect.xMin - heading.xMin) < 1 && Mathf.Abs(valueRect.xMax - right) < 1,
                        "Metric column edges align with their peers: " + keys[i]);
                    Require(label.alignment == TextAnchor.MiddleLeft && value.alignment == TextAnchor.MiddleRight &&
                        label.fontSize == value.fontSize && label.font == value.font && label.color == value.color && label.fontStyle == value.fontStyle,
                        "Metric keys and values share a single body type style");
                    Require(label.cachedTextGenerator.lineCount == 1 && value.cachedTextGenerator.lineCount == 1 &&
                        value.cachedTextGenerator.characterCountVisible == value.text.Length, "All digits appear on one line: " + value.text);
                    var line = Bounds((RectTransform)rows[i]);
                    Require(line.yMax < previous.yMin && line.yMin > firstAction.yMax, "A visible metric stays between the title and actions");
                    previous = line;
                }
            }

            internal void Capture(string name, string section = null)
            {
                if (section != null) DialogScreenshotAudit.CaptureSection(Find("Aircraft dialog"), section);
                Flush(); var previous = RenderTexture.active; RenderTexture.active = target;
                var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                try { image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(output, name + "-" + size.x + "x" + size.y + ".png"), image.EncodeToPNG()); }
                finally { Object.DestroyImmediate(image); RenderTexture.active = previous; }
            }
            public void Dispose() { camera.targetTexture = null; Object.DestroyImmediate(owner); target.Release(); Object.DestroyImmediate(target); }
        }
    }
}

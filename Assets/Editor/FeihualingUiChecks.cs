using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Runtime.Idiom;
using XanaduYonder.Core.Feihualing;
using XanaduYonder.Runtime.Feihualing;
using Object = UnityEngine.Object;
using XanaduYonder.Runtime;

namespace XanaduYonder.EditorTools
{
    [InitializeOnLoad]
    public static class FeihualingUiChecks
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private const string Pending = "Xanadu.FeihualingUiChecks.Pending";

        static FeihualingUiChecks() { EditorApplication.playModeStateChanged += StateChanged; }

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
            try { Verify(); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        public static void Verify()
        {
            var assembly = typeof(UiFactory).Assembly;
            var pageType = assembly.GetType("XanaduYonder.Runtime.Feihualing.FeihualingPage");
            Require(pageType != null, "The production Feihualing page is registered");
            var previousFont = UiFactory.Font;
            UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
            try
            {
                var asset = Resources.Load<TextAsset>(FeihualingCatalogReader.ResourcePath);
                Require(asset != null, "The packaged poetry library is available to the page");
                var catalog = FeihualingCatalogReader.Read(asset.bytes);
                foreach (var size in new[] { new Vector2(720, 880), new Vector2(720, 1320), new Vector2(900, 1582) })
                    CheckPage(pageType, catalog, size);
            }
            finally { UiFactory.Font = previousFont; }
            Debug.Log("FEIHUALING_UI_CHECKS_PASS: responsive layout, shared clues, back navigation, Speed saves, and poem reading sheet, scroll restoration, collection and stars");
        }

        private static void CheckPage(Type pageType, PoetryCatalog catalog, Vector2 size)
        {
            var rootObject = new GameObject("Feihualing UI fixture", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var root = (RectTransform)rootObject.transform;
            var workingDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "feihualing-ui-" + Guid.NewGuid());
            System.IO.Directory.CreateDirectory(workingDirectory);
            rootObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root.sizeDelta = size;
            RectTransform modal = null;
            try
            {
                var page = (FeihualingPage)rootObject.AddComponent(pageType);
                var lobbyVisits = 0;
                var host = new GameObject("Feihualing modal host");
                host.transform.SetParent(root, false);
                host.SetActive(false);
                var shell = host.AddComponent<AppController>();
                Set(shell, "canvasRoot", root);
                var createModal = typeof(AppController).GetMethod("CreateModal", Private);
                Func<string, float, Action, RectTransform> open = (title, height, back) =>
                {
                    modal = (RectTransform)createModal.Invoke(shell, new object[] {title, height, back});
                    modal.name = title;
                    return modal;
                };
                var createSheet = typeof(AppController).GetMethod("CreateSheet", Private);
                Func<string, float, Action, RectTransform> sheet = (title, height, back) =>
                {
                    modal = (RectTransform)createSheet.Invoke(shell, new object[] {title, height, back});
                    modal.name = title;
                    return modal;
                };
                Action close = () =>
                {
                    if (modal != null)
                    {
                        if (modal.gameObject.activeInHierarchy) DialogScreenshotAudit.CaptureCurrent(modal);
                        var shade = modal.GetComponentInParent<DialogFocusScope>(true).gameObject;
                        shade.SetActive(false);
                        Object.DestroyImmediate(shade);
                        Set(shell, "modal", null);
                    }
                    modal = null;
                };
                var settingsRequests = 0;
                page.Initialize(root, () => lobbyVisits++, () => settingsRequests++, () => modal == null, _ => { }, open, close, sheet);
                var answers = 0;
                page.AnswerAccepted += () => answers++;
                var store = new FeihualingSaveStore(workingDirectory, catalog);
                var profile = store.Load(out _) ?? new FeihualingProfile();
                var notebookStore = new FeihualingNotebookStore(workingDirectory);
                Require(notebookStore.LoadNotebook(out _), "Temporary notebook opens");
                Set(page, "notebookStore", notebookStore);
                Set(page, "catalog", catalog);
                Set(page, "store", store);
                Set(page, "profile", profile);
                page.Enter();
                pageType.GetMethod("LateUpdate", Private).Invoke(page, Array.Empty<object>());
                Canvas.ForceUpdateCanvases();

                var header = root.GetComponentsInChildren<RectTransform>()
                    .Single(rect => rect.name == "Feihualing header");
                var title = Find<Text>(header, "Feihualing centered title");
                Require(title != null && title.text == "飞花令" &&
                    Mathf.Abs(header.InverseTransformPoint(title.rectTransform.TransformPoint(title.rectTransform.rect.center)).x -
                        header.rect.center.x) < 1, "The plain title is centered in the game header");
                Require(title.transform.childCount == 0 && Find<Graphic>(header, "Five-petal blossom") == null,
                    "There is no decorative game logo beside the title");
                Require(Find<Button>(header, "Home button") != null && Find<Button>(header, "Back button") == null,
                    "Setup keeps the lobby Home action");
                var settingsButton = Find<Button>(header, "Settings button");
                GamePageColumnChecks.Aligned(Find<Button>(header, "Home button").transform, Find<ScrollRect>(root, "Feihualing setup").viewport, settingsButton.transform);
                Require(settingsButton != null && settingsButton.IsInteractable(), "Settings remains beside Help");
                settingsButton.onClick.Invoke();
                Require(settingsRequests == 1, "The shared settings callback still opens");
                Find<Button>(header, "Notebook button").onClick.Invoke();
                var notebook = Find<RectTransform>(root, "Poetry collection page");
                Require(modal == null && notebook != null && notebook.GetComponentsInChildren<Text>().Any(t => t.text.Contains("还没有")) &&
                    root.GetComponentsInChildren<DialogOutsideTap>().Length == 0 && !header.gameObject.activeInHierarchy,
                    "The empty collection is a second-level page with its own navigation.");
                CapturePage(root, "empty");
                Require(page.HandleBack() && header.gameObject.activeInHierarchy && Find<Button>(header, "Home button") != null,
                    "One Back returns from the empty collection to setup.");
                CheckRules(root, () => modal);
                Outside(modal, "从玩法说明返回开局页", () => modal == null && Find<Button>(header, "Home button") != null);
                Require(root.GetComponentsInChildren<Text>().Any(text => text.text == "月"), "The default opening card is 月");
                Require(page.ShowsAutoCompanionSetting && !page.AutoCompanionEnabled, "Solo Learning preference defaults to off");
                Click(root, "选题");
                var topicSheet = modal.GetComponentInParent<DialogSheetLayout>();
                Require(topicSheet != null && modal.GetComponentsInChildren<ScrollRect>().Length == 0,
                    "The topic directory uses one shared bottom sheet and its vertical viewport.");
                DialogSheetGeometryChecks.CompletePresentation(modal);
                Canvas.ForceUpdateCanvases();
                var row = (RectTransform)Buttons(modal, "月").Single().transform;
                var topmost = modal.GetComponentInParent<DialogOutsideTap>();
                Require(!topicSheet.IsPresenting && topmost.GetComponent<Graphic>().color.a > .3f &&
                    root.rect.Contains(root.InverseTransformPoint(row.TransformPoint(row.rect.center))),
                    "The selected topic row is visibly inside the canvas above its dimmed backdrop before recording.");
                DialogScreenshotAudit.CaptureCurrent(modal);
                profile.Drafts[profile.SelectedSlot] = "草稿";
                Require(page.HandleBack(), "System Back returns from topic selection.");
                if (Application.isPlaying)
                {
                    Require(modal != null && topicSheet.IsDismissing, "Runtime Back starts the topic sheet exit.");
                    topicSheet.AdvanceDismissal(1f);
                }
                Require(modal == null && profile.Drafts[profile.SelectedSlot] == "草稿",
                    "Cancelling topics preserves both the setup and current draft.");
                int selectionSlot = profile.SelectedSlot;
                string selection = profile.SelectedCards[selectionSlot];
                Click(root, "选题");
                var picker = modal.GetComponentInParent<DialogSheetLayout>();
                TapBackdropOverBook(modal);
                if (Application.isPlaying)
                {
                    Require(picker.IsDismissing, "Tapping the topic scrim starts the same exit as Back.");
                    picker.AdvanceDismissal(1f);
                }
                Require(modal == null && profile.SelectedSlot == selectionSlot && profile.SelectedCards[selectionSlot] == selection &&
                    profile.Drafts[selectionSlot] == "草稿" && Buttons(root, "选题").Length == 1 && lobbyVisits == 0,
                    "The actual scrim tap keeps the selected topic and its draft on the same setup screen.");
                Click(root, "选题");
                Outside(modal, "保留令题与草稿", () => modal == null && profile.SelectedSlot == selectionSlot &&
                    profile.SelectedCards[selectionSlot] == selection && profile.Drafts[selectionSlot] == "草稿");
                Click(root, "选题");
                Click(modal, "月");
                profile.Drafts[profile.SelectedSlot] = "旧草稿";
                Click(root, "换一题");
                Require(string.IsNullOrEmpty(profile.Drafts[profile.SelectedSlot]),
                    "Switching an empty slot to a different card clears its legacy draft");
                Click(root, "选题");
                Click(modal, "月");
                profile.Drafts[profile.SelectedSlot] = "床前";
                var setup = Find<ScrollRect>(root, "Feihualing setup");
                Require(setup.viewport.rect.height > 500 && setup.viewport.rect.height < size.y, "Setup can scroll inside the frame");
                Click(root, "同机双人");
                Require(!page.ShowsAutoCompanionSetting, "Duo mode never offers an automatic companion");
                Click(root, "开始学习");
                Require(Find<Button>(header, "Back button") != null && Find<Button>(header, "Home button") == null,
                    "A match handoff shows Back to setup");
                CheckRules(root, () => modal);
                Click(modal, "知道了");
                Require(modal == null && Find<InputField>(root, "Poetry input") == null,
                    "Closing rules during handoff still needs the next player to confirm");
                Click(root, "准备好了");
                pageType.GetMethod("EndLearning", Private).Invoke(page, null);
                Require(modal != null && modal.name == "结束这局学习？", "Learning can be ended or retained.");
                DialogTypographyChecks.CheckCompactText(modal, "已答的句子会保留");
                Outside(modal, "保留正在作答的学习局", () => modal == null && Find<InputField>(root, "Poetry input") != null);
                Click(root, "提示");
                Require(modal != null, "Learning prompts mount one modal");
                var hintModal = modal;
                var session = (PoetrySession)pageType.GetField("match", Private).GetValue(page);
                var targets = session.Hints();
                Require(targets.Count >= 2, "Catalog offers several clue targets");
                RequireHiddenTargets(modal, catalog, targets);
                var expand = Buttons(modal, "展开原诗");
                Require(expand.Length >= 2, "Hints list multiple separately expandable choices");
                expand[0].onClick.Invoke();
                Require(modal == hintModal && Buttons(modal, "收起原诗").Length == 1, "First original opens in the same hint modal");
                RequireHiddenTargets(modal, catalog, targets);
                Buttons(modal, "展开原诗")[0].onClick.Invoke();
                Require(modal == hintModal && Buttons(modal, "收起原诗").Length == 1, "Second original replaces the first expansion");
                RequireHiddenTargets(modal, catalog, targets);
                Click(modal, "查看诗句");
                var revealed = modal.GetComponentsInChildren<Text>().Single(t => t.text.StartsWith("本句 · "));
                Require(revealed.text == "本句 · " + catalog.DisplayAnswer(targets[1], session.Suggestion(targets[1])),
                    "Only the requested answer is revealed in its hint card.");
                DialogScreenshotAudit.CaptureSection(modal, "提示 · 查看具体诗句");
                Click(modal, "收起诗句");
                RequireHiddenTargets(modal, catalog, targets);
                Require(Buttons(modal, "填入输入框").Length == 0, "Hints cannot fill in an answer");
                Click(modal, "关闭");
                var input = root.GetComponentInChildren<InputField>();
                Require(input != null && input.text.Length == 0, "Closing leaves the draft unchanged");
                var draft = session.Suggestion(targets[0]);
                input.text = draft;
                input.onEndEdit.Invoke(draft);
                Require(input.text == draft && Find<InputField>(root, "Poetry input") != null, "IME end-edit leaves the draft for Send");
                Click(root, "发送");
                Require(root.GetComponentInChildren<InputField>() == null, "Handoff hides the previous player's composer");
                Click(root, "准备好了");
                Require(root.GetComponentsInChildren<Text>().Any(label => label.text.Contains("左方 1") && label.text.Contains("辅助 1")),
                    "An answer aided by a clue counts as assisted for its player");
                CheckSpeed(root, page, profile, () => modal);
                CheckSoloGoals(root, page, catalog, notebookStore, () => modal);
                CheckDuoCompetition(root, page, () => modal, store);
                Require(answers == 6, "Shared answer feedback fires for accepted player submissions only");
                var damagedDirectory = System.IO.Path.Combine(workingDirectory, "protected");
                System.IO.Directory.CreateDirectory(damagedDirectory);
                var damaged = new FeihualingSaveStore(damagedDirectory, catalog);
                System.IO.File.WriteAllText(damaged.SavePath, "unreadable-history");
                damaged.Load(out _);
                Require(damaged.NeedsRecovery, "An unreadable poetry save enters protected recovery.");
                Set(page, "store", damaged);
                pageType.GetMethod("StartupAction", Private).Invoke(page, null);
                Require(modal != null && modal.name == "处理本地进度？", "The recovery confirmation presents the protected history.");
                Outside(modal, "保留异常存档与恢复入口", () => modal == null && damaged.NeedsRecovery &&
                    System.IO.File.ReadAllText(damaged.SavePath) == "unreadable-history");
                Require(System.IO.File.ReadAllText(damaged.SavePath) == "unreadable-history", "Cancelling retains the original poetry file.");
                Set(page, "store", store);
                Require(lobbyVisits == 0 && page.HandleBack() && lobbyVisits == 1, "Only Back from setup opens the lobby");
                // A failed write keeps the only unsaved profile alive until a background retry succeeds.
                var pendingDirectory = store.SavePath + ".tmp";
                System.IO.Directory.CreateDirectory(pendingDirectory);
                profile.AutoCompanion = !profile.AutoCompanion;
                Set(page, "dirty", true);
                page.Leave();
                Require(page.SaveError != null && ReferenceEquals(pageType.GetField("catalog", Private).GetValue(page), catalog),
                    "Leaving after a failed write retains the catalog validator and progress.");
                System.IO.Directory.Delete(pendingDirectory);
                page.Save();
                Require(page.SaveError == null && pageType.GetField("catalog", Private).GetValue(page) == null &&
                    pageType.GetField("store", Private).GetValue(page) == null &&
                    pageType.GetField("profile", Private).GetValue(page) == null,
                    "A successful hidden retry drops the page references to the catalog.");
                var reloaded = new FeihualingSaveStore(workingDirectory, catalog).LoadProfile(out _);
                Require(reloaded != null && reloaded.AutoCompanion == profile.AutoCompanion,
                    "The retained preference was persisted before releasing the catalog.");
            }
            finally
            {
                Object.DestroyImmediate(rootObject);
                System.IO.Directory.Delete(workingDirectory, true);
            }
        }

        private static void CheckSpeed(Transform root, FeihualingPage page, FeihualingProfile profile, Func<RectTransform> modal)
        {
            Require(page.HandleBack(), "The learning page handles Back");
            Click(root, "竞速");
            Click(root, "开始竞速");
            var session = (PoetrySession)page.GetType().GetField("match", Private).GetValue(page);
            Require(session.Phase == PoetryPhase.Handoff && session.CurrentPlayer == 0, "Competition begins with left-player handoff");
            Require(root.GetComponentInChildren<InputField>() == null, "Competition topic and composer stay hidden until ready");
            Click(root, "准备好了");
            Require(session.Phase == PoetryPhase.Active && Find<Button>(root, "Poetry hint action") == null, "Speed has no hints");
            var checkpoint = profile.Matches[profile.SelectedSlot];
            Set(page, "saveClockAt", 0L);
            page.GetType().GetMethod("Update", Private).Invoke(page, Array.Empty<object>());
            Require(!ReferenceEquals(checkpoint, profile.Matches[profile.SelectedSlot]),
                "An active clock checkpoints without any new answer or draft");
            CheckRules(root, modal);
            Require(session.Phase == PoetryPhase.Paused && profile.Matches[profile.SelectedSlot].Phase == PoetryPhase.Paused,
                "Opening rules pauses the Speed clock and persists the paused phase");
            Click(modal(), "知道了");
            Require(session.Phase == PoetryPhase.Paused, "Closing rules does not restart the Speed clock");
            Click(root, "继续");
            var slot = profile.SelectedSlot;
            var now = (long)page.GetType().GetProperty("Now", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var remaining = session.Remaining(now + 1000);
            Require(page.HandleBack() && Find<Button>(root, "Home button") != null, "System Back goes directly to Speed setup");
            Require(profile.SelectedSlot == slot && profile.Matches[slot].Phase == PoetryPhase.Paused &&
                profile.Matches[slot].RemainingMilliseconds <= remaining, "Returning to setup immediately saves the spent Speed time");
            Click(root, "继续上次");
            session = (PoetrySession)page.GetType().GetField("match", Private).GetValue(page);
            Require(session.Phase == PoetryPhase.Paused, "Continuing a saved Speed match starts paused");
            Click(root, "继续");
            var input = Find<InputField>(root, "Poetry input");
            input.text = "床前明月光，疑是地上霜。";
            Click(root, "发送");
            Require(session.History.Count == 0 && input.text.Contains("疑是地上霜"), "A multiple-line answer keeps the draft");
            Require(root.GetComponentsInChildren<Text>().Any(label => label.text.Contains("一次输入一句")),
                "The multiple-line message explains the accepted answer unit");
            input.text = "床前明月光";
            Click(root, "发送");
            Require(session.Phase == PoetryPhase.Handoff && session.CurrentPlayer == 1, "Send passes the device to the other player");
            Click(root, "准备好了");
            var history = HistoryButton(root, "床前明月光");
            Require(history != null && history.IsInteractable(), "Speed history opens a full original during play");
            Find<InputField>(root, "Poetry input").text = "明月";
            TapComputerLine(history);
            var speedPoem = RequirePoemSheet(root);
            Require(!Buttons(root, "继续").Single().IsInteractable(), "The poem sheet blocks the paused match action");
            Outside(speedPoem, "从原诗回到同一暂停竞速局并保留双方答句", () =>
                modal() == null && session.Phase == PoetryPhase.Paused && session.History.Count == 1 && session.CurrentPlayer == 1);
            Click(root, "继续");
            Require(Find<InputField>(root, "Poetry input").text == "明月", "Returning from the original preserves the Speed draft");
            Click(root, "暂停");
            Require(session.Phase == PoetryPhase.Paused && root.GetComponentInChildren<InputField>() == null,
                "Pause hides the composer and stops the competition clock");
            checkpoint = profile.Matches[profile.SelectedSlot];
            Set(page, "saveClockAt", 0L);
            page.GetType().GetMethod("Update", Private).Invoke(page, Array.Empty<object>());
            Require(ReferenceEquals(checkpoint, profile.Matches[profile.SelectedSlot]), "A paused clock has no periodic writes");
            Click(root, "继续");
            Click(root, "接不上");
            Require(modal() != null && session.Phase == PoetryPhase.Active, "The Pass confirmation leaves the clock running");
            DialogTypographyChecks.CheckCompactText(modal(), "对方将赢得这一小局");
            int priorRound = session.Round, priorPlayer = session.CurrentPlayer;
            Outside(modal(), "保留当前小局和作答席位", () => modal() == null && session.Phase == PoetryPhase.Active &&
                session.Round == priorRound && session.CurrentPlayer == priorPlayer);
            Click(root, "接不上");
            Click(modal(), "确认接不上");
            Require(session.Phase == PoetryPhase.RoundOver && session.Wins(0) == 1, "Conceding credits one round to the other player");
            Click(root, "下一小局");
            Require(session.Phase == PoetryPhase.Handoff && session.Round == 2 && session.CurrentPlayer == 1,
                "Between-round navigation swaps the first player");
            CheckAbandon(root, modal, session, "竞速");
        }

        private static void CheckSoloGoals(Transform root, FeihualingPage page, PoetryCatalog catalog,
            FeihualingNotebookStore notebookStore, Func<RectTransform> modal)
        {
            var pageType = page.GetType();
            Require(page.HandleBack(), "Duo Speed handoff handles Back");
            Click(root, "单机");
            Click(root, "学习");
            Click(root, "开始学习");
            var session = (PoetrySession)pageType.GetField("match", Private).GetValue(page);
            var field = Find<InputField>(root, "Poetry input");
            Require(field.text == "床前", "Starting the same selected card in an empty slot restores the migrated draft");
            Require(Buttons(root, "陪练接一句").Length == 0, "Companion is a settings preference");
            field.text = "床前明月光";
            Click(root, "发送");
            Require(session.History.Count == 1 && !session.History[0].Companion, "Default-off companion stays silent");
            page.SetAutoCompanion(true);
            Require(session.History.Count == 2 && session.History[1].Companion, "Enabling companion immediately follows the player.");
            page.SetAutoCompanion(false);
            page.SetAutoCompanion(true);
            Require(session.History.Count == 2, "Changing the switch cannot answer an earlier companion.");
            field.text = session.History[1].Input == "海上生明月" ? "明月几时有" : "海上生明月";
            Click(root, "发送");
            Require(session.History.Count == 4 && session.History[3].Companion, "Enabled companion follows one valid human answer");
            Require(page.HandleBack(), "Solo Learning handles Back");
            Click(root, "竞技");
            Require(!page.ShowsAutoCompanionSetting, "Solo Competition uses the independent opponent");
            Click(root, "开始竞技");
            session = (PoetrySession)pageType.GetField("match", Private).GetValue(page);
            Require(session.Remaining(0) == -1 && Find<Text>(root, "Poetry countdown") == null,
                "Solo Competition has no clock");
            Click(root, "提示 3/3");
            Require(session.CompetitionHintsRemaining == 2 && session.Hints().Count == 1, "Competition spends one shared target to open");
            RequireHiddenTargets(modal(), catalog, session.Hints());
            Click(modal(), "展开原诗");
            RequireHiddenTargets(modal(), catalog, session.Hints());
            Click(modal(), "查看诗句");
            Require(session.CompetitionHintsRemaining == 2 && modal().GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("本句 · ")),
                "Revealing an already paid clue neither fills the composer nor spends another hint.");
            var closeIcon = Find<Button>(modal(), "Close button");
            Require(closeIcon != null, "The modal close icon is present");
            Outside(modal(), "回到同一回合并保留已用提示", () =>
                modal() == null && session.CompetitionHintsRemaining == 2 && session.Hints().Count == 1);
            Click(root, "提示 2/3");
            Require(session.CompetitionHintsRemaining == 2 && Buttons(modal(), "收起原诗").Length == 1,
                "Reopening the same turn preserves the clue and its expanded position");
            Click(modal(), "换一条");
            Click(modal(), "换一条");
            Require(session.CompetitionHintsRemaining == 0 && !Buttons(modal(), "换一条").Single().IsInteractable(),
                "Competition stops refreshing at the three-target limit");
            Click(modal(), "关闭");
            Click(root, "提示 0/3");
            Require(session.Hints().Count == 1 && session.CompetitionHintsRemaining == 0, "The last paid clue remains readable at zero");
            var hintedAnswer = session.Suggestion(session.Hints()[0]);
            Require(page.HandleBack() && modal() == null && Find<Button>(root, "Back button") != null, "System Back dismisses the clue first");
            field = Find<InputField>(root, "Poetry input");
            field.text = hintedAnswer;
            Click(root, "发送");
            Require(session.History.Count == 1 && Find<InputField>(root, "Poetry input") == null &&
                Find<Button>(root, "Poetry hint action") == null, "The offline opponent's turn has no clue action");
            Require(!session.History[0].Assisted, "Competition clues do not change the assisted tally");
            Set(page, "opponentDueAt", 1L);
            pageType.GetMethod("Update", Private).Invoke(page, Array.Empty<object>());
            Require(session.History.Count == 2 && session.History[1].Player == 1 &&
                !session.History[1].Companion && Find<InputField>(root, "Poetry input") != null,
                "Offline opponent responds once and returns the turn");
            Require(!Find<Button>(root, "Poetry hint action").IsInteractable(), "A later turn cannot reopen a spent hint");
            CheckNotebookGestures(root, page, catalog, session, notebookStore, modal);
            var own = HistoryButton(root, hintedAnswer);
            Require(own != null && own.IsInteractable(), "A human Competition answer also opens its full poem");
            Find<InputField>(root, "Poetry input").text = "暂存草稿";
            TapComputerLine(own);
            var ownPoem = RequirePoemSheet(root);
            var ownWork = catalog.Works[catalog.Lines[session.History[0].LineId].WorkIndex];
            if (!notebookStore.Contains(ownWork.Id)) Click(ownPoem, "收藏整首");
            Require(Buttons(ownPoem, "已收藏").Single().interactable == false && notebookStore.Contains(ownWork.Id),
                "The poem sheet saves the entire work directly");
            Outside(ownPoem, "从已收藏的原诗回到原答题草稿", () => modal() == null &&
                notebookStore.Contains(ownWork.Id) && Find<InputField>(root, "Poetry input").text == "暂存草稿");
            RequireSavedStar(HistoryButton(root, hintedAnswer), hintedAnswer);
            CheckLongSavedPoem(root, page, catalog, notebookStore, modal);
            Click(root, "接不上");
            Click(modal(), "确认接不上");
            Require(session.Phase == PoetryPhase.Finished && session.Winner == 1, "Conceding finishes Solo Competition");
            CheckRules(root, modal);
            Click(modal(), "知道了");
            Require(session.Phase == PoetryPhase.Finished && session.Winner == 1, "Rules close back to the same result");
            Require(Find<Button>(root, "Poetry hint action") == null, "The result has no clue action");
            var reviewed = Find<Button>(root, "Poetry computer line");
            Require(reviewed != null && reviewed.IsInteractable(), "Review retains the computer poem action");
            TapComputerLine(reviewed);
            var reviewedPoem = RequirePoemSheet(root);
            reviewedPoem.GetComponentsInChildren<Button>().Single(button => button.name.Contains("Close")).onClick.Invoke();
            reviewedPoem.GetComponentInParent<DialogSheetLayout>().AdvanceDismissal(1f);
            Require(modal() == null && session.Phase == PoetryPhase.Finished, "The close button returns to match review");
            Find<Button>(root, "Back button").onClick.Invoke();
            Require(Find<Button>(root, "Home button") != null && Buttons(root, "查看回顾").Length == 1,
                "The header arrow keeps the finished match available in setup");
        }

        private static void CheckNotebookGestures(Transform root, FeihualingPage page, PoetryCatalog catalog,
            PoetrySession session, FeihualingNotebookStore store, Func<RectTransform> modal)
        {
            var computerRow = Find<Button>(root, "Poetry computer line");
            Require(computerRow != null && computerRow.IsInteractable(), "The computer reply opens its original during Competition");
            var work = catalog.Works[catalog.Lines[session.History[1].LineId].WorkIndex];
            TapComputerLine(computerRow);
            var full = RequirePoemSheet(root);
            Require(full.GetComponentsInChildren<Text>().Any(text => text.text == "《" + work.Title + "》"),
                "Tapped original includes the computer poem's title");
            Require(store.Entries.Count == 0 && Buttons(full, "收藏整首").Length == 1,
                "A tap is read-only and exposes the collection action");
            Require(page.HandleBack(), "System Back closes the poem sheet");
            full.GetComponentInParent<DialogSheetLayout>().AdvanceDismissal(1f);
            Require(modal() == null, "System Back restores the match after the poem sheet exit");

            var hold = computerRow.GetComponent<FeihualingComputerLinePress>();
            var drag = PressComputerLine(computerRow);
            drag.dragging = true;
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            ReleaseComputerLine(computerRow, drag);
            Require(store.Entries.Count == 0 && Find<RectTransform>(root, "Poem verses") == null,
                "A drag neither saves nor opens a poem");

            var shifted = PressComputerLine(computerRow);
            var position = computerRow.transform.position;
            computerRow.transform.position = position + Vector3.up;
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            computerRow.transform.position = position;
            ReleaseComputerLine(computerRow, shifted);
            Require(store.Entries.Count == 0 && Find<RectTransform>(root, "Poem verses") == null,
                "A recycled viewport moving the row cancels the captured hold");

            var canceledByKeyboard = PressComputerLine(computerRow);
            var keyboard = page.GetComponent<IdiomKeyboardViewport>();
            Set(keyboard, "<IsVisible>k__BackingField", true);
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            Set(keyboard, "<IsVisible>k__BackingField", false);
            ReleaseComputerLine(computerRow, canceledByKeyboard);
            Require(store.Entries.Count == 0 && Find<RectTransform>(root, "Poem verses") == null,
                "Opening the keyboard cancels a pending hold");

            var rebound = PressComputerLine(computerRow);
            page.GetType().GetMethod("Render", Private).Invoke(page, new object[] { false });
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            ReleaseComputerLine(computerRow, rebound);
            Require(store.Entries.Count == 0 && Find<RectTransform>(root, "Poem verses") == null,
                "Rebinding a history row cancels its pending hold");

            var longPress = PressComputerLine(computerRow);
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            hold.Advance(Time.unscaledTimeAsDouble + 2);
            ReleaseComputerLine(computerRow, longPress);
            Require(Find<RectTransform>(root, "Poem verses") == null &&
                store.Entries.Count == 1 && store.Entries[0].Body == work.Body,
                "A long press saves the whole poem once without also opening it");
            var feedback = Find<Text>(root, "Poetry notebook feedback");
            Require(feedback != null && feedback.text == "已收藏这首诗词。", "A held contact gives one visible saved confirmation");
            longPress = PressComputerLine(computerRow);
            hold.Advance(Time.unscaledTimeAsDouble + 1);
            ReleaseComputerLine(computerRow, longPress);
            Require(store.Entries.Count == 1 && feedback.text == "这首诗词已收藏。",
                "Saving the same poem twice keeps one entry and acknowledges the duplicate");
            longPress = PressComputerLine(computerRow);
            Set(hold, "heldSince", Time.unscaledTimeAsDouble - .58);
            ReleaseComputerLine(computerRow, longPress);
            Require(Find<RectTransform>(root, "Poem verses") == null &&
                !longPress.eligibleForClick && store.Entries.Count == 1,
                "Release across the hold threshold saves instead of also becoming a tap");

            RequireSavedStar(computerRow, session.History[1].Input);
            CapturePage((RectTransform)root, "saved-star");
            Find<Button>(root, "Notebook button").onClick.Invoke();
            var list = Find<RectTransform>(root, "Poetry collection page");
            Require(list != null && modal() == null, "The game header opens a separate collection page");
            TapComputerLine(Buttons(list, "《" + work.Title + "》").Single());
            var verses = Find<RectTransform>(list, "Collected verses");
            Require(verses != null && verses.GetComponentsInChildren<Text>().Any(t => t.text.Contains("出处")) &&
                verses.GetComponentsInChildren<Text>().Any(t => t.text == work.Body.Split('\n')[0]),
                "The source and full poem expand inside the same card.");
            TapComputerLine(Buttons(list, "《" + work.Title + "》").Single());
            Require(Find<RectTransform>(list, "Collected verses") == null, "Tapping the card again collapses its poem.");
            Find<Button>(list, "Back button").onClick.Invoke();
            Require(modal() == null && Find<InputField>(root, "Poetry input") != null, "Back restores the active match.");
        }

        private static RectTransform RequirePoemSheet(Transform root)
        {
            var verses = Find<RectTransform>(root, "Poem verses");
            var sheet = verses == null ? null : verses.GetComponentInParent<DialogSheetLayout>();
            Require(sheet != null && root.GetComponentsInChildren<DialogOutsideTap>().Length == 1,
                "The original has one shared sheet and a single scrim");
            DialogSheetGeometryChecks.CompletePresentation(verses);
            Canvas.ForceUpdateCanvases();
            var surface = (RectTransform)sheet.transform;
            var bounds = (RectTransform)root;
            var corners = new Vector3[4];
            surface.GetWorldCorners(corners);
            Require(Mathf.Abs(bounds.InverseTransformPoint(corners[0]).y - bounds.rect.yMin) < 1 &&
                bounds.InverseTransformPoint(corners[1]).y < bounds.rect.yMax - 10,
                "The poem sheet touches the lower edge and exposes a real backdrop above it");
            DialogScreenshotAudit.CaptureCurrent(sheet.Content);
            return sheet.Content;
        }

        private static void CheckLongSavedPoem(Transform root, FeihualingPage page, PoetryCatalog catalog,
            FeihualingNotebookStore store, Func<RectTransform> modal)
        {
            var longPoem = catalog.Works.First(poem => poem.Body.Length > 1100 && poem.Body.Length < 2200 &&
                poem.Title.Length < 20 && !store.Contains(poem.Id));
            store.Add(longPoem, out _);
            foreach (var extra in catalog.Works.Where(poem => poem.Body.Length < 100 && poem.Id != longPoem.Id).Take(14))
                store.Add(extra, out _);
            Find<Button>(root, "Notebook button").onClick.Invoke();
            CapturePage((RectTransform)root, "collection-cards");
            int index = store.Entries.ToList().FindIndex(entry => entry.WorkId == longPoem.Id);
            IdiomVirtualList List() => (IdiomVirtualList)page.GetType().GetField("notebookList", Private).GetValue(page);
            List().SetOffset(index * 108);
            float offset = List().Offset;
            Require(offset > 0, "The selected saved poem is below the notebook's first viewport");
            var pageRoot = Find<RectTransform>(root, "Poetry collection page");
            TapComputerLine(Buttons(pageRoot, "《" + longPoem.Title + "》").Single());
            var body = Find<RectTransform>(pageRoot, "Collected verses");
            var scroll = Find<ScrollRect>(pageRoot, "Scrollable poetry notebook");
            Require(body != null && body.rect.height > scroll.viewport.rect.height * 2 && modal() == null,
                "Long poems expand in the collection's single scroll viewport.");
            CapturePage((RectTransform)root, "long-start");
            List().SetOffset(index * 108 + body.rect.height + 108 - scroll.viewport.rect.height);
            Canvas.ForceUpdateCanvases();
            var last = body.GetComponentsInChildren<Text>().Last().rectTransform;
            Require(scroll.viewport.rect.Contains(scroll.viewport.InverseTransformPoint(last.TransformPoint(last.rect.center))),
                "The final stanza is visible after scrolling within the collection.");
            CapturePage((RectTransform)root, "long-end");
            List().SetOffset(offset);
            TapComputerLine(Buttons(pageRoot, "《" + longPoem.Title + "》").Single());
            Require(Find<RectTransform>(pageRoot, "Collected verses") == null && Mathf.Abs(List().Offset - offset) < 1 && store.Contains(longPoem.Id),
                "A long card collapses back to its title and stays collected.");
            Require(page.HandleBack() && modal() == null && !pageRoot.gameObject.activeSelf &&
                Find<InputField>(root, "Poetry input").text == "暂存草稿", "System back keeps the draft in the original match.");
        }

        private static Button HistoryButton(Transform root, string answer) =>
            root.GetComponentsInChildren<Button>().SingleOrDefault(button => button.GetComponentsInChildren<Text>()
                .Any(label => label.name == "Poetry history answer" && label.text.StartsWith(answer, StringComparison.Ordinal)));

        private static void RequireSavedStar(Button button, string answer)
        {
            var label = Find<Text>(button.transform, "Poetry history answer");
            var star = Find<UiIconGraphic>(button.transform, "Poetry saved star");
            Require(label.text == answer && star != null && star.Kind == UiIconKind.Star &&
                ((Color32)star.color).Equals((Color32)UiFactory.Hex("D59C19")), "A saved answer draws a yellow five-point star");
            var answerPoints = HistoryTextVertices(label, button.transform);
            using var vertices = new VertexHelper();
            typeof(UiIconGraphic).GetMethod("OnPopulateMesh", Private, null, new[] { typeof(VertexHelper) }, null)
                .Invoke(star, new object[] { vertices });
            var starPoints = new Vector3[vertices.currentVertCount];
            for (var i = 0; i < starPoints.Length; i++)
            {
                var vertex = new UIVertex();
                vertices.PopulateUIVertex(ref vertex, i);
                starPoints[i] = button.transform.InverseTransformPoint(star.transform.TransformPoint(vertex.position));
            }
            Require(starPoints.Length >= 40, "Rounded star has curved corners at all five tips.");
            var gap = starPoints.Min(point => point.x) - answerPoints.Max(point => point.x);
            Require(Mathf.Abs(gap - label.fontSize * .5f) <= 1, $"The horizontal star gap is half a character, got {gap:0.00}");
            var centerDelta = ((starPoints.Min(point => point.y) + starPoints.Max(point => point.y)) -
                (answerPoints.Min(point => point.y) + answerPoints.Max(point => point.y))) * .5f;
            Require(Mathf.Abs(centerDelta) <= 1, $"The star is vertically centered on the answer ink, got {centerDelta:0.00}");
        }

        private static Vector3[] HistoryTextVertices(Text text, Transform parent)
        {
            using var generator = new TextGenerator();
            Require(generator.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size)),
                "UGUI generates the saved answer or star glyphs");
            return generator.verts.Where(vertex => vertex.position != Vector3.zero).Select(vertex =>
                parent.InverseTransformPoint(text.transform.TransformPoint(vertex.position / text.pixelsPerUnit))).ToArray();
        }

        private static PointerEventData PressComputerLine(Button button)
        {
            var press = new PointerEventData(EventSystem.current)
            {
                pointerId = -1, button = PointerEventData.InputButton.Left, eligibleForClick = true,
                position = new Vector2(100, 100)
            };
            ExecuteEvents.Execute(button.gameObject, press, ExecuteEvents.pointerDownHandler);
            return press;
        }

        private static void ReleaseComputerLine(Button button, PointerEventData press)
        {
            ExecuteEvents.Execute(button.gameObject, press, ExecuteEvents.pointerUpHandler);
            if (press.eligibleForClick) ExecuteEvents.Execute(button.gameObject, press, ExecuteEvents.pointerClickHandler);
        }

        private static void TapComputerLine(Button button)
        {
            ReleaseComputerLine(button, PressComputerLine(button));
        }

        private static void CheckDuoCompetition(Transform root, FeihualingPage page, Func<RectTransform> modal,
            FeihualingSaveStore store)
        {
            Click(root, "同机双人");
            Click(root, "开始竞技");
            Require(Find<Button>(root, "Poetry hint action") == null, "The next player must confirm before receiving clues");
            Click(root, "准备好了");
            Click(root, "提示 3/3");
            Click(modal(), "关闭");
            var field = Find<InputField>(root, "Poetry input");
            field.text = "床前明月光";
            Click(root, "发送");
            Require(Find<Button>(root, "Poetry hint action") == null, "Competition handoff hides clues");
            Click(root, "准备好了");
            Click(root, "提示 2/3");
            Click(modal(), "关闭");
            Find<Button>(root, "Back button").onClick.Invoke();
            Require(Find<Button>(root, "Home button") != null && Buttons(root, "继续上次").Length == 1,
                "The header arrow preserves the same unfinished slot");
            string before = System.IO.File.ReadAllText(store.SavePath);
            Click(root, "开始新局");
            Require(modal() != null && Buttons(modal(), "开始新局").Single().targetGraphic.color == DialogUi.Destructive,
                "Replacing an unfinished poetry slot requires an explicit destructive confirmation");
            Outside(modal(), "保留原有对局存档", () => modal() == null && System.IO.File.ReadAllText(store.SavePath) == before);
            Require(modal() == null && System.IO.File.ReadAllText(store.SavePath) == before,
                "Canceling replacement leaves the persisted poetry profile intact");
            Click(root, "继续上次");
            Click(root, "提示 1/3");
            var session = (PoetrySession)page.GetType().GetField("match", Private).GetValue(page);
            Require(session.CompetitionHintsRemaining == 1, "The shared allowance and current clue survive a return to setup");
            Click(modal(), "关闭");
            Require(page.HandleBack(), "Duo Competition returns to setup");
            Click(root, "开始新局");
            Click(modal(), "开始新局");
            var saved = store.Load(out _);
            var fresh = saved.Matches[saved.SelectedSlot];
            Require(modal() == null && fresh.Phase == PoetryPhase.Handoff &&
                fresh.History.Length == 0 && fresh.CompetitionHintLines.Length == 0 &&
                saved.Matches.Count(match => match != null) > 1,
                "Confirmed new game starts a clean handoff, persists the slot, and keeps the other matches");
            session = (PoetrySession)page.GetType().GetField("match", Private).GetValue(page);
            CheckAbandon(root, modal, session, "竞技");
            Require(page.HandleBack(), "The replacement match returns to setup");
        }

        private static void CheckAbandon(Transform root, Func<RectTransform> modal, PoetrySession session, string goal)
        {
            var phase = session.Phase;
            var history = session.History.Count;
            var wins = new[] { session.Wins(0), session.Wins(1) };
            Click(root, "结束" + goal);
            var card = modal();
            Require(card != null && card.name == "结束整场" + goal + "？", "The gate opens the correct full-match confirmation");
            DialogScreenshotAudit.CaptureCurrent(card);
            Outside(card, "取消结束比赛，保留回合、诗句和比分", () => modal() == null && session.Phase == phase &&
                session.Outcome == PoetryOutcome.None && session.History.Count == history && session.Wins(0) == wins[0] && session.Wins(1) == wins[1]);
            Require(modal() == null && session.Phase == phase && session.Outcome == PoetryOutcome.None &&
                session.History.Count == history && session.Wins(0) == wins[0] && session.Wins(1) == wins[1],
                "The backdrop preserves the original gate, answers and round scores");
            Click(root, "结束" + goal);
            Click(modal(), "确认结束");
            Require(modal() == null && session.Phase == PoetryPhase.Finished && session.Outcome == PoetryOutcome.Abandoned &&
                session.History.Count == history && session.Wins(0) == wins[0] && session.Wins(1) == wins[1],
                "Only confirmation abandons the whole match and preserves its recorded history");
        }

        private static void Outside(RectTransform panel, string destination, Func<bool> verify) =>
            DialogScreenshotAudit.TapBackdrop(panel.GetComponentInParent<DialogOutsideTap>().transform, destination, verify);

        private static void TapBackdropOverBook(RectTransform content)
        {
            var canvas = content.GetComponentInParent<Canvas>().rootCanvas;
            var root = (RectTransform)canvas.transform;
            var book = (RectTransform)Find<Button>(root, "Book button").transform;
            var shade = content.GetComponentInParent<DialogOutsideTap>();
            DialogSheetGeometryChecks.CompletePresentation(shade.transform);
            WithFrame(canvas, (camera, _) =>
            {
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                    pointerId = -1, position = RectTransformUtility.WorldToScreenPoint(camera, book.TransformPoint(book.rect.center)) };
                var hits = new List<RaycastResult>();
                canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
                var hit = hits.Count == 0 ? null : hits[0].gameObject;
                Require(hit != null && (hit == shade.gameObject || hit.transform.parent == shade.transform && hit.GetComponent<DialogBackdrop>() != null),
                    "The ray over the underlying rules button hits the active scrim. Actual hit: " + (hit != null ? hit.name : "none"));
                Debug.Log("FEIHUALING_SCRIM_HIT " + content.name + " over " + book.name + " -> " + hit.name);
                pointer.pointerPressRaycast = pointer.pointerCurrentRaycast = hits[0];
                pointer.pointerPress = ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerDownHandler);
                Require(pointer.pointerPress == shade.gameObject && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == pointer.pointerPress,
                    "The active scrim owns the actual pointer press and click.");
                ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerClickHandler);
            });
        }

        private static void CapturePage(RectTransform root, string name)
        {
            var output = Environment.GetEnvironmentVariable("XANADU_DIALOG_AUDIT");
            if (string.IsNullOrEmpty(output)) return;
            var directory = System.IO.Path.Combine(output, "poetry-pages");
            System.IO.Directory.CreateDirectory(directory);
            WithFrame(root.GetComponentInParent<Canvas>().rootCanvas, (_, target) =>
            {
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    image.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, $"{name}-{target.width}x{target.height}.png"), image.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(image); }
            });
        }

        private static void WithFrame(Canvas canvas, Action<Camera, RenderTexture> inspect)
        {
            var root = (RectTransform)canvas.transform;
            var cameraOwner = new GameObject("Feihualing pointer camera", typeof(Camera));
            var camera = cameraOwner.GetComponent<Camera>();
            var previous = canvas.worldCamera;
            var previousTarget = RenderTexture.active;
            var target = new RenderTexture(Mathf.RoundToInt(root.rect.width), Mathf.RoundToInt(root.rect.height), 24);
            try
            {
                camera.enabled = false;
                camera.transform.position = root.TransformPoint(root.rect.center) - root.forward * 10;
                camera.transform.rotation = root.rotation;
                camera.orthographic = true;
                camera.orthographicSize = root.TransformVector(Vector3.up * root.rect.height * .5f).magnitude;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = UiFactory.Paper;
                target.Create();
                camera.targetTexture = target;
                camera.aspect = target.width / (float)target.height;
                canvas.worldCamera = camera;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                inspect(camera, target);
            }
            finally
            {
                canvas.worldCamera = previous;
                camera.targetTexture = null;
                RenderTexture.active = previousTarget;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraOwner);
            }
        }

        private static void CheckRules(Transform root, Func<RectTransform> currentModal)
        {
            var button = Find<Button>(root, "Book button");
            Require(button != null && button.IsInteractable(), "The upper-right book opens rules");
            button.onClick.Invoke();
            var panel = currentModal();
            Require(panel != null && panel.name == "飞花令 · 玩法说明", "The shared modal presents the poetry rules");
            var scroll = panel.GetComponentInChildren<DialogReadingArea>().GetComponent<ScrollRect>();
            Require(scroll != null && scroll.vertical && scroll.content.rect.height > scroll.viewport.rect.height,
                "The rules can scroll independently of the page");
            var copy = string.Join("\n", scroll.content.GetComponentsInChildren<Text>().Select(label => label.text));
            var topics = new[] { "单字令", "字位令", "双字令", "主题令", "60 秒", "30 秒",
                "单机 · 学习", "同机双人 · 学习", "单机 · 竞技", "同机双人 · 竞技", "单机 · 竞速", "同机双人 · 竞速" };
            foreach (var topic in topics)
                Require(copy.Contains(topic), "Rules explain " + topic);
        }

        private static void RequireHiddenTargets(Transform modal, PoetryCatalog catalog, System.Collections.Generic.IReadOnlyList<int> targets)
        {
            var labels = modal.GetComponentsInChildren<Text>();
            foreach (var lineId in targets)
                Require(labels.All(label => !label.text.Contains(catalog.Text(lineId))),
                    "Neither the context nor its expanded source reveals a current target");
        }

        private static void Click(Transform root, string caption)
        {
            var match = Buttons(root, caption);
            Require(match.Length == 1, $"Exactly one active '{caption}' button is present (found {match.Length})");
            Require(match[0].IsInteractable(), $"'{caption}' can be pressed");
            var sheet = match[0].GetComponentInParent<DialogSheetLayout>();
            if (sheet != null)
            {
                DialogSheetGeometryChecks.CompletePresentation(sheet.transform);
                sheet.Reveal((RectTransform)match[0].transform);
                DialogScreenshotAudit.CaptureCurrent(sheet.transform);
            }
            match[0].onClick.Invoke();
            if (sheet != null && sheet.IsDismissing) sheet.AdvanceDismissal(1f);
        }

        private static Button[] Buttons(Transform root, string caption) => root.GetComponentsInChildren<Button>()
            .Where(button => button.name == caption || button.GetComponentsInChildren<Text>().Any(text => text.text == caption)).ToArray();

        private static T Find<T>(Transform root, string name) where T : Component =>
            root.GetComponentsInChildren<T>().SingleOrDefault(component => component.gameObject.name == name);

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, Private).SetValue(target, value);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

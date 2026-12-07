using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Runtime;
using XanaduYonder.Core;
using XanaduYonder.Core.Sudoku;
using XanaduYonder.Runtime.Jump;
using XanaduYonder.Runtime.ZhaoyunAdou;
using XanaduYonder.Runtime.LevelDevil;
using XanaduYonder.Runtime.CutTheRope;
using XanaduYonder.Runtime.Sheep;
using XanaduYonder.Runtime.Sudoku;
using Object = UnityEngine.Object;

namespace XanaduYonder.EditorTools
{
    // Uses the real host builder without running Awake or opening any game store.
    [InitializeOnLoad]
    public static class LobbyDesignChecks
    {
        private const string Pending = "Xanadu.LobbyDesignChecks.Pending";
        private const string PreferenceKey = "xanadu.lobby.display.v1";
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly StringBuilder report = new StringBuilder();
        private static int checks;
        private static string output;

        static LobbyDesignChecks() { EditorApplication.playModeStateChanged += StateChanged; }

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
            new GameObject("Lobby design checks runner").AddComponent<Runner>().StartCoroutine(RunAfterFrame());
        }

        private static IEnumerator RunAfterFrame() { yield return null; Execute(); }

        private static void Execute()
        {
            int exit = 0;
            bool hadPreference = PlayerPrefs.HasKey(PreferenceKey);
            int previousPreference = PlayerPrefs.GetInt(PreferenceKey, 0);
            const string noString = "__lobby_preference_type_probe__";
            string previousString = PlayerPrefs.GetString(PreferenceKey, noString);
            float previousFloat = PlayerPrefs.GetFloat(PreferenceKey, float.NaN);
            var previousFont = UiFactory.Font;
            output = Path.GetFullPath(Path.Combine(Application.dataPath, "../artifacts/lobby-design"));
            Directory.CreateDirectory(output);
            try
            {
                report.Length = 0; checks = 0;
                UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
                Require(UiFactory.Font != null, "Bundled font loads");
                CheckPreferences();
                foreach (int height in new[] { 1320, 1582 })
                using (var fixture = new Fixture(height))
                {
                    CheckModes(fixture);
                    CheckRecords(fixture);
                    CheckOptions(fixture);
                    CheckZhaoyunAdouLifecycle(fixture);
                    CheckCutTheRopeLifecycle(fixture);
                    CheckMojiangLifecycle(fixture);
                    CheckReturnOrigins(fixture);
                    report.AppendLine("PASS production lobby at 720x" + height);
                }
                report.AppendLine("LOBBY_DESIGN_CHECKS_PASS: " + checks + " assertions");
            }
            catch (Exception error)
            {
                exit = 1;
                report.AppendLine("LOBBY_DESIGN_CHECKS_FAIL after " + checks + " assertions\n" + error);
                Debug.LogException(error);
            }
            finally
            {
                if (hadPreference && previousString != noString) PlayerPrefs.SetString(PreferenceKey, previousString);
                else if (hadPreference && !float.IsNaN(previousFloat)) PlayerPrefs.SetFloat(PreferenceKey, previousFloat);
                else if (hadPreference) PlayerPrefs.SetInt(PreferenceKey, previousPreference);
                else PlayerPrefs.DeleteKey(PreferenceKey);
                PlayerPrefs.Save();
                UiFactory.Font = previousFont;
                File.WriteAllText(Path.Combine(output, "report.txt"), report.ToString());
                Debug.Log(report.ToString());
                EditorApplication.Exit(exit);
            }
        }

        private static readonly string[] Names = { "Sudoku", "Minesweeper", "SlidingPuzzle", "Sokoban", "Gomoku", "ArmyChess", "Xiangqi", "Chess", "ChineseCheckers", "Mojiang", "CutTheRope", "ZhaoyunAdou",
            "2048", "Watermelon", "BakeryBasket", "Sheep", "LinkMatch", "Zuma", "Tetris", "Jump", "Dino", "FlappyBird", "Snake", "HappyBall", "Gold Miner", "LevelDevil", "BombIt", "AircraftFire", "Idiom", "Feihualing" };
        private static readonly string[] Routes = { "EnterSudoku", "EnterMinesweeper", "EnterSlidingPuzzle", "EnterSokoban", "EnterGomoku", "EnterArmyChess", "EnterXiangqi", "EnterChess", "EnterChineseCheckers", "EnterMojiang", "EnterCutTheRope", "EnterZhaoyunAdou",
            "EnterGame", "EnterWatermelon", "EnterBakeryBasket", "EnterSheep", "EnterLinkMatch", "EnterZuma", "EnterTetris", "EnterJump", "EnterDino", "EnterFlappyBird", "EnterSnake", "EnterHappyBall", "EnterGoldMiner", "EnterLevelDevil", "EnterBombIt", "EnterAircraftFire", "EnterIdiom", "EnterFeihualing" };
        private static readonly int[] Ordinals = { 6, 7, 14, 12, 10, 29, 30, 31, 32, 34, 21, 23, 1, 4, 28, 3, 17, 8, 15, 2, 9, 16, 26, 11, 13, 22, 27, 20, 5, 33 };
        internal static IReadOnlyList<string> ExpectedNames => Names;
        internal static IReadOnlyList<string> ExpectedRoutes => Routes;
        internal static IReadOnlyList<int> ExpectedOrdinals => Ordinals;

        private static string Category(int i) { return i < 12 ? "逻辑策略" : i < 19 ? "合成消除" : i < 28 ? "敏捷挑战" : "文字语言"; }

        private static void CheckReturnOrigins(Fixture f)
        {
            var view = (LobbyView)f.View;
            var entries = view.Entries;
            var actions = entries.Select(entry => entry.Enter).ToArray();
            var readerStatus = AssistiveSupport.screenReaderStatusOverride;
            var pageType = typeof(AppController).GetNestedType("Page", BindingFlags.NonPublic);
            var localPage = Enum.Parse(pageType, "Sudoku");
            ((RectTransform)Property(f.Host, "frame")).gameObject.AddComponent<SafeDesignFrame>();
            try
            {
                // CheckModes verifies the original bindings. Isolate the navigation callbacks here
                // so checking every card never plays a round or opens an external Activity.
                foreach (var entry in entries)
                {
                    switch (entry.ObjectName)
                    {
                        case "CutTheRope": entry.Enter = () => Invoke(f.Host, "SetCutTheRopeLobbyInput", false); break;
                        case "ZhaoyunAdou": case "LevelDevil": case "BombIt": case "Mojiang":
                            entry.Enter = () => Invoke(f.Host, "SetExternalGameLobbyInput", false); break;
                        default: entry.Enter = () => Invoke(f.Host, "SetActivePage", localPage); break;
                    }
                }
                foreach (int mode in new[] { 0, 1, 2 })
                {
                    view.SetMode((LobbyDisplayMode)mode);
                    foreach (var entry in entries)
                    {
                        var card = FindCard(view.transform, entry.ObjectName);
                        f.ShowCard(card);
                        float before = f.Scroll.content.anchoredPosition.y;
                        card.GetComponent<Button>().onClick.Invoke();
                        f.Events.SetSelectedGameObject(null);
                        f.Scroll.content.anchoredPosition = Vector2.zero;
                        if (!view.gameObject.activeInHierarchy) Invoke(f.Host, "ShowLobby");
                        else if (entry.ObjectName == "CutTheRope") Invoke(f.Host, "SetCutTheRopeLobbyInput", true);
                        else Invoke(f.Host, "SetExternalGameLobbyInput", true);
                        Require(f.Events.currentSelectedGameObject == card.gameObject, entry.Id + " restores focus in layout " + mode);
                        Near(f.Scroll.content.anchoredPosition.y, before, entry.Id + " restores the original list position");
                    }
                }
                var origin = entries.Single(entry => entry.ObjectName == "CutTheRope");
                var oldCard = FindCard(view.transform, origin.ObjectName);
                var reader = view.GetComponent<MenuAccessibility>();
                AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
                reader.Refresh();
                var viewport = f.Scroll.viewport;
                float edgeOffset = CardTop(f.Scroll.content, oldCard) + oldCard.rect.height - 8;
                f.Scroll.content.anchoredPosition = new Vector2(0, edgeOffset);
                f.Flush();
                var tap = RectTransformUtility.WorldToScreenPoint(f.Camera,
                    viewport.TransformPoint(new Vector2(viewport.rect.center.x, viewport.rect.yMax - 4)));
                Require(RectTransformUtility.RectangleContainsScreenPoint(oldCard, tap, f.Camera) &&
                    !RectTransformUtility.RectangleContainsScreenPoint(viewport, f.ScreenPoint(oldCard), f.Camera),
                    "Only the card edge is visible, and it is a real touch target.");
                using (var driver = new LobbyInputTestDriver(f.Events)) driver.Tap(tap);
                Require(!f.Scroll.enabled, "Tapping the visible card edge enters its external launcher.");
                f.Scroll.content.anchoredPosition = Vector2.zero;
                Invoke(f.Host, "SetCutTheRopeLobbyInput", true);
                Near(f.Scroll.content.anchoredPosition.y, edgeOffset, "Returning keeps the partially visible card at the original pixel.");
                var node = AssistiveSupport.activeHierarchy.rootNodes.Single(n => n.label == origin.Name && n.role == AccessibilityRole.Button);
                Require(node.isActive && ReferenceEquals(Property(reader, "focused"), oldCard.GetComponent<Button>()) &&
                    Property(reader, "pendingFocus") == null, "The external return restores the visible card in the existing reader hierarchy.");
                f.ShowCard(oldCard);
                Require(reader.Activate(oldCard.GetComponent<Button>()), "The screen reader opens the real card.");
                view.SetMode(LobbyDisplayMode.Directory);
                Invoke(f.Host, "SetCutTheRopeLobbyInput", true);
                var replacement = FindCard(view.transform, origin.ObjectName);
                Require(replacement != oldCard && f.Events.currentSelectedGameObject == replacement.gameObject &&
                    RectTransformUtility.RectangleContainsScreenPoint(f.Scroll.viewport, f.ScreenPoint(replacement), f.Camera),
                    "External return finds the original game in a rebuilt lobby and brings it into view");
                var replacementNode = AssistiveSupport.activeHierarchy.rootNodes.Single(n => n.label == origin.Name && n.role == AccessibilityRole.Button);
                Require(replacementNode != node && replacementNode.isActive && ReferenceEquals(Property(reader, "focused"), replacement.GetComponent<Button>()) &&
                    Property(reader, "pendingFocus") == null, "The rebuilt native hierarchy focuses the new card with the same game name.");
            }
            finally
            {
                AssistiveSupport.screenReaderStatusOverride = readerStatus;
                for (int i = 0; i < entries.Count; i++) entries[i].Enter = actions[i];
            }
        }

        private static object Property(object owner, string name)
        {
            var property = owner.GetType().GetProperty(name, Members);
            return property != null ? property.GetValue(owner) : owner.GetType().GetField(name, Members).GetValue(owner);
        }
        private static object Invoke(object owner, string name, params object[] args)
        {
            var method = owner.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
            return method.Invoke(owner, args);
        }
        internal static Component View(AppController host)
        {
            var field = typeof(AppController).GetField("lobbyView", Members);
            Require(field != null && field.GetValue(host) is Component,
                "Production lobby exposes a real display-mode view and selectable Double/Directory/Single entry");
            return (Component)field.GetValue(host);
        }
        internal static void SetModeForCheck(AppController host, int mode)
        {
            var view = View(host);
            var method = view.GetType().GetMethod("SetMode", Members);
            method.Invoke(view, new[] { Enum.ToObject(method.GetParameters()[0].ParameterType, mode) });
        }
        internal static RectTransform FindCard(Transform root, string name)
        {
            return root.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == name + " game card" && ActiveWithin(root, r));
        }
        internal static bool ActiveWithin(Transform root, Transform child)
        {
            for (var current = child; current != null && current != root; current = current.parent)
                if (!current.gameObject.activeSelf) return false;
            return true;
        }
        internal static Text RecordForCheck(AppController host, string name)
        {
            return FindCard(View(host).transform, name).GetComponentsInChildren<Text>(true).Single(t => t.name == "Game record");
        }
        internal static float CardTop(RectTransform content, RectTransform card)
        {
            return -content.InverseTransformPoint(card.TransformPoint(new Vector3(card.rect.xMin, card.rect.yMax))).y;
        }
        private static RectTransform Named(Transform root, string name)
        {
            return root.GetComponentsInChildren<RectTransform>().Single(r => r.name == name);
        }

        private static void CheckPreferences()
        {
            PlayerPrefs.DeleteKey(PreferenceKey);
            using (var f = new Fixture(1320))
            {
                Require(Convert.ToInt32(Property(f.View, "Mode")) == 0, "Missing preference defaults to Double");
                Require(!PlayerPrefs.HasKey(PreferenceKey), "Building the default lobby does not write display preferences");
            }
            foreach (int stored in new[] { 0, 1, 2, -1, 99 })
            {
                PlayerPrefs.SetInt(PreferenceKey, stored);
                using (var f = new Fixture(1320))
                    Require(Convert.ToInt32(Property(f.View, "Mode")) == (stored >= 0 && stored <= 2 ? stored : 0),
                        "Saved display mode is restored or safely defaulted: " + stored);
                Require(PlayerPrefs.GetInt(PreferenceKey) == stored, "Reading preferences never rewrites their stored value");
            }
            PlayerPrefs.SetString(PreferenceKey, "");
            using (var f = new Fixture(1320)) Require(Convert.ToInt32(Property(f.View, "Mode")) == 0, "An empty legacy preference defaults to Double");
            PlayerPrefs.DeleteKey(PreferenceKey);
        }

        private static void CheckModes(Fixture f)
        {
            Require(Named(f.View.transform, "Display options button").GetComponent<Button>() != null, "Visible display entry is a real UGUI button");
            var count = f.View.GetComponentsInChildren<Text>().Single(t => t.text == "全部游戏 · " + Names.Length + " 款");
            Require(count.GetComponentInParent<Button>() == null, "All-games count is static text");
            Require(!f.View.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("自定义排序")), "Lobby has no custom-order action");
            var scroll = f.Scroll;
            var status = Property(f.View, "StatusLabel");
            for (int mode = 0; mode < 3; mode++)
            {
                SetModeForCheck(f.Host, mode); f.Flush();
                Require(ReferenceEquals(scroll, f.Scroll) && ReferenceEquals(status, Property(f.View, "StatusLabel")), "Changing mode keeps the scroll and status owners stable");
                var cards = f.View.GetComponentsInChildren<Button>().Where(b => b.name.EndsWith(" game card", StringComparison.Ordinal)).ToArray();
                Require(cards.Length == Names.Length, "Display mode " + mode + " contains all " + Names.Length + " actual entries");
                for (int i = 0; i < cards.Length; i++)
                {
                    var card = (RectTransform)cards[i].transform;
                    Require(card.name == Names[i] + " game card", "Fixed category order retains " + Names[i] + " in mode " + mode);
                    Require(card.GetComponentsInChildren<Button>().Length == 1, Names[i] + " has a single whole-card entry");
                    LobbyInputTestDriver.CheckBinding(cards[i], f.Host, Routes[i], Require);
                    var title = Named(card, "Game name").GetComponent<Text>();
                    if (mode != 1)
                        DialogTypographyChecks.CheckControlContrast(cards[i], Named(card, "Game record").GetComponent<Text>(), 4.5f);
                    Require(Mathf.Abs(title.fontSize * title.transform.localScale.y - (mode == 2 ? 24 : mode == 1 ? 13 : 14)) < .1f, "Approved title font for " + Names[i]);
                    Require(card.rect.height >= (mode == 2 ? 143 : mode == 1 ? 48 : 66) - .01f, "Approved minimum card height for " + Names[i]);
                    if (mode != 2)
                    {
                        var icon = Named(card, "Game icon");
                        var iconImage = icon.GetComponent<Image>();
                        Require(iconImage != null && iconImage.sprite != null, Names[i] + " has its compact artwork");
                        if (Names[i] == "Feihualing")
                        {
                            var flower = Resources.Load<Sprite>("Lobby/Icons/feihualing");
                            Require(flower != null && iconImage.sprite == flower && iconImage.color == Color.white &&
                                iconImage.preserveAspect && !iconImage.raycastTarget,
                                "Feihualing displays the approved five-petal sprite without tint or tap interception");
                            Require(flower.rect.size == new Vector2(96, 96), "Feihualing imports the full 96-pixel flower asset");
                        }
                        Near(icon.rect.width, 20, Names[i] + " icon width"); Near(icon.rect.height, 20, Names[i] + " icon height");
                        var iconCenter = card.InverseTransformPoint(icon.TransformPoint(icon.rect.center));
                        var nameCenter = card.InverseTransformPoint(title.rectTransform.TransformPoint(title.rectTransform.rect.center));
                        Near(iconCenter.y, nameCenter.y - 1, Names[i] + " icon has the approved one-unit optical offset");
                        Near(icon.anchoredPosition.x, 10, Names[i] + " icon respects ten-unit card padding");
                        Near(title.rectTransform.rect.height * title.transform.localScale.y, 20, Names[i] + " uses a twenty-unit name row");
                        Near(title.rectTransform.anchoredPosition.x - icon.anchoredPosition.x - icon.rect.width, 8, Names[i] + " icon-name gap");
                        if (mode == 1) Require(!card.GetComponentsInChildren<Text>().Any(t => t.name == "Game record"), "Directory omits record rows");
                        else
                        {
                            var record = Named(card, "Game record").GetComponent<Text>();
                            Require(record.text.IndexOfAny(new[] { '\r', '\n' }) < 0, "Double mode uses one compact record line");
                            Near(record.rectTransform.anchoredPosition.x, 38, "Compact record aligns with the name");
                        }
                    }
                    else
                    {
                        Require(!card.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Game icon"), "Single mode removes small icons");
                        string caption = Named(card, "Game caption").GetComponent<Text>().text;
                        Require(caption.StartsWith(Ordinals[i].ToString("00")) && caption.Contains(Category(i)) && caption.Split('/').Length == 3,
                            Names[i] + " retains original ordinal, category and gameplay tag");
                        Require(card.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Game logo") == (Names[i] != "Idiom"),
                            Names[i] + " uses its real large logo, with the approved text-only Idiom exception");
                        if (Names[i] == "Feihualing")
                        {
                            var seal = Named(card, "Feihualing seal");
                            Require(seal.GetComponentsInChildren<Text>().Single().text == "诗",
                                "Feihualing retains its 诗 seal on the large lobby card");
                        }
                    }
                    foreach (var decoration in card.GetComponentsInChildren<Graphic>())
                        if (decoration.transform != card) Require(!decoration.raycastTarget, "Decorative children cannot steal taps: " + decoration.name);
                }
                CheckAircraftFireArtwork(f, mode);
                CheckZhaoyunAdouArtwork(f, mode);
                CheckCutTheRopeArtwork(f, mode);
                CheckLevelDevilArtwork(f, mode);
                CheckRoundedLogoArtwork(f, mode);
                CheckClassicBoardArtwork(f, mode);
                var groupTitles = f.View.GetComponentsInChildren<Text>().Where(t => t.name == "Group title").ToArray();
                Require(groupTitles.Length == (mode == 2 ? 0 : 4), "Single has no redundant category headers; compact modes retain four groups");
                var subtitle = Named(f.View.transform, "Lobby subtitle");
                var toolbar = Named(f.View.transform, "Lobby toolbar");
                var subtitleBottom = f.Scroll.content.InverseTransformPoint(subtitle.TransformPoint(new Vector3(subtitle.rect.xMin, subtitle.rect.yMin)));
                Near(-toolbar.anchoredPosition.y + subtitleBottom.y, 9, "Toolbar keeps the approved nine-unit upper gap");
                var first = (RectTransform)cards[0].transform;
                var logicalFrame = Named(f.View.transform, "Lobby logical frame");
                var firstBounds = HorizontalBounds(first, logicalFrame);
                Near(firstBounds.x, 18, "All modes share the same left card margin in mode " + mode);
                foreach (var name in new[] { "Lobby header", "Lobby toolbar", "Toolbar rule", "Lobby cards", "Lobby footer", "Lobby status" })
                {
                    var bounds = HorizontalBounds(Named(f.View.transform, name), logicalFrame);
                    Near(bounds.x, firstBounds.x, name + " aligns with the left card edge in mode " + mode);
                    Near(bounds.y, logicalFrame.rect.width - 18, name + " retains the shared right margin in mode " + mode);
                }
                foreach (var name in new[] { "Lobby settings", "Display options button" })
                    Near(HorizontalBounds(Named(f.View.transform, name), logicalFrame).y,
                        logicalFrame.rect.width - 18, name + " keeps its right edge when switching modes");
                if (mode < 2)
                {
                    var second = (RectTransform)cards[1].transform;
                    Near(second.anchoredPosition.x - first.anchoredPosition.x - first.rect.width, 10, "Two-column gap stays ten units");
                    Near(second.anchoredPosition.y, first.anchoredPosition.y, "First pair shares the same row");
                    Near(HorizontalBounds(second, logicalFrame).y, logicalFrame.rect.width - 18,
                        "Second-column cards retain the shared right margin");
                }
                else Near(firstBounds.y, logicalFrame.rect.width - 18, "Single cards retain the shared right margin");
                f.Scroll.content.anchoredPosition = Vector2.zero; f.Flush();
                f.Capture("mode-" + mode + "-top");
                f.ShowCard(FindCard(f.View.transform, "AircraftFire")); f.Capture("mode-" + mode + "-aircraft-fire");
                f.ShowCard(FindCard(f.View.transform, "Mojiang")); f.Capture("mode-" + mode + "-mojiang");
                f.ShowCard(FindCard(f.View.transform, "CutTheRope")); f.Capture("mode-" + mode + "-cut-the-rope");
                f.ShowCard(FindCard(f.View.transform, "ArmyChess")); f.Capture("mode-" + mode + "-classic-boards");
                if (mode == 2)
                {
                    f.ShowCard(FindCard(f.View.transform, "Chess")); f.Capture("mode-2-classic-boards-continued");
                }
                if (mode == 2)
                {
                    f.ShowCard(FindCard(f.View.transform, "Zuma")); f.Capture("mode-2-zuma");
                    f.ShowCard(FindCard(f.View.transform, "ZhaoyunAdou")); f.Capture("mode-2-zhaoyun-adou");
                    f.ShowCard(FindCard(f.View.transform, "LevelDevil")); f.Capture("mode-2-level-devil");
                }
                // Every route receives actual module-driven taps/jitter/drags after each rebuild.
                foreach (var card in cards)
                {
                    f.ShowCard((RectTransform)card.transform);
                    LobbyInputTestDriver.CheckGestures(f.Events, f.Camera, f.Scroll, card, f.Flush, Require);
                }
                f.ShowCard((RectTransform)cards.Last().transform); f.Capture("mode-" + mode + "-bottom");
            }
        }

        private static void CheckLevelDevilArtwork(Fixture f, int mode)
        {
            Require(f.Host.GetComponent<LevelDevilLauncher>() == null,
                "Building and switching hall layouts does not create a Level Devil session");
            var card = FindCard(f.View.transform, "LevelDevil");
            Require(Named(card, "Game name").GetComponent<Text>().text == "只有一道门", "Level Devil title survives all layouts");
            if (mode != 2)
            {
                var icon = Named(card, "Game icon").GetComponent<Image>();
                var approvedIcon = Resources.Load<Sprite>("Lobby/Icons/level-devil");
                Require(approvedIcon != null && icon.sprite == approvedIcon,
                    "Compact Level Devil views use the approved matching icon");
                return;
            }
            var slot = Named(card, "Game logo");
            Near(slot.rect.width, 63, "Level Devil shares the 63-unit logo width");
            Near(slot.rect.height, 63, "Level Devil shares the 63-unit logo height");
            var artwork = slot.GetComponentsInChildren<RawImage>().Single();
            var approvedLogo = Resources.Load<Texture2D>("LevelDevil/Logo");
            Require(approvedLogo != null && artwork.texture == approvedLogo,
                "Single Level Devil view uses the supplied logo directly");
            Near(artwork.rectTransform.rect.width / artwork.rectTransform.rect.height,
                (float)approvedLogo.width / approvedLogo.height, "Level Devil preserves the supplied logo proportions");
            Require(artwork.uvRect == new Rect(0, 0, 1, 1) && artwork.color == Color.white,
                "Level Devil keeps the complete supplied logo and colours");
        }

        private static void CheckCutTheRopeArtwork(Fixture f, int mode)
        {
            Require(f.Host.GetComponent<CutTheRopeLauncher>() == null,
                "Building and switching hall layouts does not create a Cut the Rope session");
            var card = FindCard(f.View.transform, "CutTheRope");
            Require(Named(card, "Game name").GetComponent<Text>().text == "割绳子", "Cut the Rope title survives all layouts");
            if (mode != 2)
            {
                var icon = Named(card, "Game icon").GetComponent<Image>();
                var approvedIcon = Resources.Load<Sprite>("Lobby/Icons/cut-the-rope");
                Require(approvedIcon != null && icon.sprite == approvedIcon,
                    "Compact Cut the Rope views use the matching scissors line icon");
                return;
            }
            var slot = Named(card, "Game logo");
            Near(slot.rect.width, 63, "Cut the Rope shares the 63-unit logo width");
            Near(slot.rect.height, 63, "Cut the Rope shares the 63-unit logo height");
            var artwork = Named(slot, "Cut the Rope supplied logo").GetComponent<Image>();
            var approvedLogo = Resources.Load<Sprite>("Lobby/CutTheRopeLogo");
            Require(approvedLogo != null && artwork.sprite == approvedLogo,
                "Single Cut the Rope view uses the user-supplied logo directly");
            Require(artwork.preserveAspect && artwork.color == Color.white,
                "Cut the Rope preserves the supplied logo proportions and colours");
            var corners = new Vector3[4]; artwork.rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var point = slot.InverseTransformPoint(corner);
                Require(point.x >= slot.rect.xMin - .1f && point.x <= slot.rect.xMax + .1f &&
                    point.y >= slot.rect.yMin - .1f && point.y <= slot.rect.yMax + .1f,
                    "Cut the Rope supplied logo fits its shared slot");
            }
        }

        private static void CheckCutTheRopeLifecycle(Fixture f)
        {
            var pageField = typeof(AppController).GetField("activePage", Members);
            var previousPage = pageField.GetValue(f.Host);
            pageField.SetValue(f.Host, Enum.Parse(pageField.FieldType, "Game2048"));
            Invoke(f.Host, "EnterCutTheRope");
            Require(f.Host.GetComponent<CutTheRopeLauncher>() == null, "A stale Cut the Rope action cannot enter from another page");
            pageField.SetValue(f.Host, previousPage);
            var modalField = typeof(AppController).GetField("modal", Members);
            var blocker = new GameObject("Active lobby modal");
            try
            {
                modalField.SetValue(f.Host, blocker);
                foreach (string route in new[] { "EnterCutTheRope", "EnterBombIt", "EnterLevelDevil", "EnterZhaoyunAdou" })
                {
                    Invoke(f.Host, route);
                    Require(ReferenceEquals(modalField.GetValue(f.Host), blocker),
                        "A stale " + route + " callback leaves the active lobby modal intact");
                }
            }
            finally { modalField.SetValue(f.Host, null); Object.DestroyImmediate(blocker); }
            Invoke(f.Host, "EnsureCutTheRopeLauncher");
            Invoke(f.Host, "EnsureCutTheRopeLauncher");
            var launcher = f.Host.GetComponent<CutTheRopeLauncher>();
            Require(launcher != null && f.Host.GetComponents<CutTheRopeLauncher>().Length == 1, "Cut the Rope owns one lazy launcher");
            var returned = typeof(CutTheRopeLauncher).GetField("Returned", Members);
            Require(((Delegate)returned.GetValue(launcher)).GetInvocationList().Length == 1, "Cut the Rope subscribes once");
            Invoke(f.Host, "SetCutTheRopeLobbyInput", false);
            foreach (int mode in new[] { 0, 1, 2 })
            {
                SetModeForCheck(f.Host, mode); f.Flush();
                Require(!FindCard(f.View.transform, "CutTheRope").GetComponent<Button>().IsInteractable(),
                    "A hall rebuild cannot restore input behind the native game");
            }
            Invoke(f.Host, "OnCutTheRopeReturned", new object[] { null });
            Require(FindCard(f.View.transform, "CutTheRope").GetComponent<Button>().IsInteractable(), "Native return restores the rebuilt hall");
            // Editor has no Android bridge: exercise the real synchronous rejection route.
            Require(!launcher.TryOpen(true), "Unsupported editor host reports launch failure");
            Invoke(f.Host, "SetCutTheRopeLobbyInput", false);
            Invoke(f.Host, "OnCutTheRopeReturned", CutTheRopeLauncher.OpenFailureMessage);
            Require(!FindCard(f.View.transform, "CutTheRope").GetComponent<Button>().IsInteractable() && Property(f.Host, "modal") != null,
                "The native launch error takes input while it explains the failed launch");
            DialogScreenshotAudit.TapBackdrop(((GameObject)Property(f.Host, "modal")).transform, "重新允许大厅入口",
                () => FindCard(f.View.transform, "CutTheRope").GetComponent<Button>().IsInteractable());
            Require(FindCard(f.View.transform, "CutTheRope").GetComponent<Button>().IsInteractable(),
                "Dismissing the launch error restores hall input");
            Invoke(f.Host, "ReleaseCutTheRopeLauncher");
            Require(returned.GetValue(launcher) == null, "Host teardown removes native return callbacks");
            Invoke(f.Host, "ReleaseCutTheRopeLauncher");
        }

        private static void CheckMojiangLifecycle(Fixture f)
        {
            var running = typeof(AppController).GetField("mojiangRunning", Members);
            var card = FindCard(f.View.transform, "Mojiang").GetComponent<Button>();
            Require(!(bool)running.GetValue(f.Host), "Building the hall does not start the Mahjong host");
            running.SetValue(f.Host, true);
            Invoke(f.Host, "SetExternalGameLobbyInput", false);
            Require(!card.IsInteractable(), "The fullscreen Mahjong host owns input");
            Invoke(f.Host, "MojiangReturned", false, null);
            Require(card.IsInteractable() && !(bool)running.GetValue(f.Host), "The hall accepts input after the host is released");
            Invoke(f.Host, "EnterMojiang");
            var modal = (GameObject)Property(f.Host, "modal");
            Require(modal != null && !card.IsInteractable(), "A rejected launch uses the host failure panel");
            Require(modal.GetComponentsInChildren<Text>().Any(text => text.text.Contains("四川麻将未能载入")),
                "The failure panel identifies the game and allows retry from the hall");
            f.Capture("mojiang-unavailable");
            DialogScreenshotAudit.TapBackdrop(modal.transform, "重新允许大厅入口", () => card.IsInteractable());
            Require(card.IsInteractable(), "Dismissing the failure allows Mahjong to be launched again");
        }

        private static void CheckAircraftFireArtwork(Fixture f, int mode)
        {
            Require(Property(f.Host, "aircraftFirePage") == null,
                "Building and switching lobby views never creates an Aircraft Fire session");
            var card = FindCard(f.View.transform, "AircraftFire");
            Require(Named(card, "Game name").GetComponent<Text>().text == "飞机大战", "Aircraft Fire retains its Chinese title in every view");
            if (mode != 2)
            {
                var icon = Named(card, "Game icon").GetComponent<Image>();
                var approvedIcon = Resources.Load<Sprite>("Lobby/Icons/aircraft-fire");
                Require(approvedIcon != null && icon.sprite == approvedIcon, "Compact Aircraft Fire views use the supplied aircraft line icon");
                return;
            }
            var slot = Named(card, "Game logo");
            Near(slot.rect.width, 63, "Aircraft Fire shares the 63-unit logo width");
            Near(slot.rect.height, 63, "Aircraft Fire shares the 63-unit logo height");
            var artwork = slot.GetComponentsInChildren<RawImage>().Single();
            var approvedLogo = Resources.Load<Texture2D>("AircraftFire/Logo");
            Require(approvedLogo != null && artwork.texture == approvedLogo, "Single Aircraft Fire view uses the original launcher icon");
            Require(artwork.uvRect == new Rect(0, 0, 1, 1), "Aircraft Fire preserves the original logo composition");
            var mask = slot.GetComponentsInChildren<Mask>().Single();
            Require(!mask.showMaskGraphic && mask.GetComponent<Image>().type == Image.Type.Sliced,
                "Aircraft Fire clips its square launcher icon with a rounded mask");
            var corners = new Vector3[4]; artwork.rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var point = slot.InverseTransformPoint(corner);
                Require(point.x >= slot.rect.xMin - .1f && point.x <= slot.rect.xMax + .1f &&
                    point.y >= slot.rect.yMin - .1f && point.y <= slot.rect.yMax + .1f,
                    "Aircraft Fire original logo fits its shared slot");
            }
        }

        private static void CheckClassicBoardArtwork(Fixture f, int mode)
        {
            string[] names = { "ArmyChess", "Xiangqi", "Chess", "ChineseCheckers", "Mojiang" };
            string[] sprites = { "army-chess", "xiangqi", "chess", "chinese-checkers", "mojiang" };
            for (int i = 0; i < names.Length; i++)
            {
                var card = FindCard(f.View.transform, names[i]);
                if (mode != 2)
                {
                    var sprite = Named(card, "Game icon").GetComponent<Image>().sprite;
                    Require(sprite != null && sprite == Resources.Load<Sprite>("Lobby/Icons/" + sprites[i]),
                        names[i] + " uses its dedicated compact line icon.");
                    continue;
                }
                var slot = Named(card, "Game logo");
                var mask = slot.GetComponentsInChildren<Mask>().Single();
                var reference = Named(FindCard(f.View.transform, "CutTheRope"), "Game logo").GetComponentsInChildren<Mask>().Single();
                var artwork = mask.GetComponentsInChildren<Image>().Single(image => image.gameObject != mask.gameObject);
                Require(!mask.showMaskGraphic && mask.GetComponent<Image>().sprite == reference.GetComponent<Image>().sprite,
                    names[i] + " shares the established rounded logo mask.");
                Require(artwork.sprite != null && artwork.sprite == Resources.Load<Sprite>("Lobby/Icons/" + sprites[i] + "-logo"),
                    names[i] + " uses the approved large composition.");
            }
        }

        private static void CheckRoundedLogoArtwork(Fixture f, int mode)
        {
            if (mode != 2) return;
            var reference = Named(FindCard(f.View.transform, "AircraftFire"), "Game logo")
                .GetComponentsInChildren<Mask>().Single().GetComponent<Image>();
            foreach (var name in new[] { "AircraftFire", "CutTheRope", "ZhaoyunAdou", "LevelDevil" })
            {
                var slot = Named(FindCard(f.View.transform, name), "Game logo");
                Near(slot.rect.width, 63, name + " rounded logo uses the shared slot width");
                Near(slot.rect.height, 63, name + " rounded logo uses the shared slot height");
                var mask = slot.GetComponentsInChildren<Mask>().Single();
                var maskImage = mask.GetComponent<Image>();
                Require(!mask.showMaskGraphic && maskImage.type == Image.Type.Sliced &&
                    maskImage.sprite == reference.sprite && slot.GetComponentsInChildren<RectMask2D>().Length == 0,
                    name + " uses the Aircraft Fire rounded mask without a visible background");
                Near(maskImage.pixelsPerUnitMultiplier, 16f / 18f, name + " retains the Aircraft Fire corner radius");
                var graphics = slot.GetComponentsInChildren<Graphic>();
                Require(graphics.Length == 2, name + " contains only the rounded mask and supplied artwork");
                var artwork = graphics.Single(graphic => graphic != maskImage);
                Require(artwork.transform.parent == mask.transform && artwork.color == Color.white,
                    name + " masks the original artwork without recolouring it");
                if (artwork is RawImage raw)
                    Require(raw.texture != null && raw.texture.width == raw.texture.height && raw.uvRect == new Rect(0, 0, 1, 1),
                        name + " retains the complete square image composition inside the rounded mask");
                else
                {
                    var image = (Image)artwork;
                    Require(image.sprite != null && image.preserveAspect && image.sprite.rect.width == image.sprite.rect.height,
                        name + " preserves the supplied square sprite proportions");
                }
                foreach (var graphic in graphics)
                {
                    Near(graphic.rectTransform.rect.width, 96, name + " uses the Aircraft Fire artwork width");
                    Near(graphic.rectTransform.rect.height, 96, name + " uses the Aircraft Fire artwork height");
                    var corners = new Vector3[4]; graphic.rectTransform.GetWorldCorners(corners);
                    for (int i = 0; i < corners.Length; i++)
                    {
                        var point = slot.InverseTransformPoint(corners[i]);
                        Near(point.x, i < 2 ? slot.rect.xMin : slot.rect.xMax, name + " artwork fills the shared slot horizontally");
                        Near(point.y, i == 0 || i == 3 ? slot.rect.yMin : slot.rect.yMax, name + " artwork fills the shared slot vertically");
                    }
                }
            }

        }




        private static void CheckZhaoyunAdouArtwork(Fixture f, int mode)
        {
            Require(f.Host.GetComponent<ZhaoyunAdouLauncher>() == null,
                "Lobby rendering never initializes the WebView game launcher");
            var card = FindCard(f.View.transform, "ZhaoyunAdou");
            Require(Named(card, "Game name").GetComponent<Text>().text == "赵云与阿斗", "Zhaoyun Adou title in each lobby mode");
            if (mode != 2)
            {
                var expected = Resources.Load<Sprite>("Lobby/Icons/zhaoyun-adou");
                Require(expected != null && Named(card, "Game icon").GetComponent<Image>().sprite == expected,
                    "Zhaoyun Adou uses the matching line icon");
                return;
            }
            var slot = Named(card, "Game logo");
            var image = slot.GetComponentsInChildren<RawImage>().Single();
            Require(image.texture != null && image.texture == Resources.Load<Texture2D>("ZhaoyunAdou/Logo"),
                "Zhaoyun Adou uses the user-supplied square artwork without a fallback");
            Near(image.rectTransform.rect.width, 96, "Zhaoyun Adou renders the approved 96-unit logo width");
            Near(image.rectTransform.rect.height, 96, "Zhaoyun Adou renders the approved 96-unit logo height");
            Near(image.rectTransform.rect.width / image.rectTransform.rect.height, 1,
                "Zhaoyun Adou logo preserves the supplied square aspect ratio");
            Require(image.uvRect == new Rect(0, 0, 1, 1), "Zhaoyun Adou logo is not cropped");
            var corners = new Vector3[4];
            image.rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var point = slot.InverseTransformPoint(corner);
                Require(point.x >= slot.rect.xMin - .1f && point.x <= slot.rect.xMax + .1f &&
                    point.y >= slot.rect.yMin - .1f && point.y <= slot.rect.yMax + .1f,
                    "Zhaoyun Adou logo fits the shared lobby slot");
            }
        }

        private static void CheckZhaoyunAdouLifecycle(Fixture f)
        {
            var pageField = typeof(AppController).GetField("activePage", Members);
            var lobby = pageField.GetValue(f.Host);
            pageField.SetValue(f.Host, Enum.Parse(pageField.FieldType, "Game2048"));
            Invoke(f.Host, "EnterZhaoyunAdou");
            Require(f.Host.GetComponent<ZhaoyunAdouLauncher>() == null,
                "A stale Zhaoyun Adou card cannot open a WebView over another game");
            pageField.SetValue(f.Host, lobby);
            Invoke(f.Host, "EnsureZhaoyunAdouLauncher");
            Invoke(f.Host, "EnsureZhaoyunAdouLauncher");
            var launcher = f.Host.GetComponent<ZhaoyunAdouLauncher>();
            var callback = typeof(ZhaoyunAdouLauncher).GetField("Returned", Members);
            Require(f.Host.GetComponents<ZhaoyunAdouLauncher>().Length == 1 &&
                ((Delegate)callback.GetValue(launcher)).GetInvocationList().Length == 1,
                "One WebView launcher owns one return callback");
            typeof(ZhaoyunAdouLauncher).GetProperty("IsBusy").SetValue(launcher, true);
            Invoke(f.Host, "SetExternalGameLobbyInput", false);
            SetModeForCheck(f.Host, 2); f.Flush();
            Require(!FindCard(f.View.transform, "ZhaoyunAdou").GetComponent<Button>().IsInteractable(),
                "Rebuilt lobby remains locked during the WebView session");
            int nativeLaunchers = f.Host.GetComponents<CutTheRopeLauncher>().Length;
            var modal = Property(f.Host, "modal");
            Invoke(f.Host, "EnterCutTheRope"); Invoke(f.Host, "EnterZhaoyunAdou");
            Invoke(f.Host, "EnterAircraftFire"); Invoke(f.Host, "HandleBack");
            Require(nativeLaunchers == f.Host.GetComponents<CutTheRopeLauncher>().Length &&
                ReferenceEquals(modal, Property(f.Host, "modal")) && pageField.GetValue(f.Host).Equals(lobby),
                "A WebView session blocks both external and Unity entries and lobby Back");
            Invoke(f.Host, "OnCutTheRopeReturned", new object[] { null });
            Require(!FindCard(f.View.transform, "ZhaoyunAdou").GetComponent<Button>().IsInteractable(),
                "A stale return from another host cannot release the WebView input lock");
            typeof(ZhaoyunAdouLauncher).GetProperty("IsBusy").SetValue(launcher, false);
            ((Action<string>)callback.GetValue(launcher))(null);
            Require(FindCard(f.View.transform, "ZhaoyunAdou").GetComponent<Button>().IsInteractable(),
                "The WebView return callback restores the lobby input");
            pageField.SetValue(f.Host, Enum.Parse(pageField.FieldType, "Game2048"));
            ((Action<string>)callback.GetValue(launcher))(ZhaoyunAdouLauncher.OpenFailureMessage);
            Require(ReferenceEquals(modal, Property(f.Host, "modal")), "A late WebView error leaves another page alone");
            pageField.SetValue(f.Host, lobby);
            Invoke(f.Host, "ReleaseZhaoyunAdouLauncher");
            Require(callback.GetValue(launcher) == null, "Host teardown releases the WebView return subscription");
        }

        private static void CheckRecords(Fixture f)
        {
            SetModeForCheck(f.Host, 0);
            var entries = ((IEnumerable)Property(f.View, "Entries")).Cast<object>().ToArray();
            Require(entries.Length == Names.Length, "View owns a complete production-entry snapshot");
            var sudoku = entries.Single(e => (string)Property(e, "ObjectName") == "Sudoku");
            string id = (string)Property(sudoku, "Id");
            Invoke(f.View, "SetRecord", id, "已完成 2000/2000 · 入门 500 · 简单 500 · 中等 500 · 困难 500", "已完成 2000/2000");
            Require(RecordForCheck(f.Host, "Sudoku").text == "已完成 2000/2000", "Double renders the compact live record");
            SetModeForCheck(f.Host, 2); f.Flush();
            var maximum = RecordForCheck(f.Host, "Sudoku");
            Require(maximum.text == "已完成 2000/2000 · 入门 500 · 简单 500 · 中等 500 · 困难 500", "Single retains every maximum Sudoku count without ellipsis");
            Require(maximum.preferredWidth <= maximum.rectTransform.rect.width + 1, "The complete maximum Sudoku record fits its rendered width");
            SetModeForCheck(f.Host, 1);
            Invoke(f.View, "SetRecord", id, "存档暂不可用 · 测试旧版本", "存档暂不可用");
            SetModeForCheck(f.Host, 2);
            Require(RecordForCheck(f.Host, "Sudoku").text == "存档暂不可用 · 测试旧版本", "An update while Directory is shown survives rebuilding Single");
            SetModeForCheck(f.Host, 0);
            Require(RecordForCheck(f.Host, "Sudoku").text == "存档暂不可用", "Warning meaning survives rebuilding Double");
            typeof(AppController).GetField("flappyBest", Members).SetValue(f.Host, 987654321L);
            Invoke(f.Host, "RefreshFlappyRecord");
            Require(RecordForCheck(f.Host, "FlappyBird").text.Contains("987654321"), "Actual host refresh reaches the visible compact record");
            SetModeForCheck(f.Host, 2);
            Require(RecordForCheck(f.Host, "FlappyBird").text.Contains("987654321"), "Actual host record survives mode switches without stale Text references");
            typeof(AppController).GetField("flappyBest", Members).SetValue(f.Host, long.MaxValue);
            typeof(AppController).GetField("flappyLoadWarning", Members).SetValue(f.Host, "测试存档未写入");
            Invoke(f.Host, "RefreshFlappyRecord");
            var flappy = entries.Single(e => (string)Property(e, "ObjectName") == "FlappyBird");
            foreach (int mode in new[] { 0, 1, 2, 0 })
            {
                SetModeForCheck(f.Host, mode); f.Flush();
                Require(((string)Property(flappy, "Record")).Contains(long.MaxValue.ToString()) &&
                    ((string)Property(flappy, "Record")).Contains("未保存"), "Full Flappy record model retains exact maximum score and warning in mode " + mode);
                Require(((string)Property(flappy, "CompactRecord")).StartsWith("未保存"), "Compact record prioritizes the unsaved warning over a long score");
                if (mode == 0) Require(RecordForCheck(f.Host, "FlappyBird").text.Contains("未保存"),
                    "The visible compact record keeps its warning even when the long score is ellipsized");
            }
            typeof(AppController).GetField("aircraftFireBest", Members).SetValue(f.Host, 123456L);
            typeof(AppController).GetField("aircraftFireLoadWarning", Members).SetValue(f.Host, "测试纪录待保存");
            Invoke(f.Host, "RefreshAircraftFireRecord");
            foreach (int mode in new[] { 0, 1, 2, 0 })
            {
                SetModeForCheck(f.Host, mode); f.Flush();
                if (mode == 1) continue;
                var record = RecordForCheck(f.Host, "AircraftFire");
                Require(record.text.Contains("未保存") && record.text.Contains("123456"),
                    "Aircraft Fire saved record and write warning survive mode switches");
            }
        }

        private static void CheckOptions(Fixture f)
        {
            SetModeForCheck(f.Host, 0); f.Scroll.content.anchoredPosition = Vector2.zero; f.Flush();
            var trigger = Named(f.View.transform, "Display options button").GetComponent<Button>();
            var first = FindCard(f.View.transform, "Sudoku").GetComponent<Button>();
            var original = first.onClick; int clicks = 0;
            first.onClick = new Button.ButtonClickedEvent(); first.onClick.AddListener(() => clicks++);
            try
            {
                f.Tap(trigger);
                Require((bool)Property(f.View, "HasDisplayOptions"), "Real display-entry tap opens the options panel");
                Require(!first.IsInteractable(), "Options block background keyboard navigation and submission");
                first.OnSubmit(new BaseEventData(f.Events));
                Require(clicks == 0, "Submitting a covered card cannot enter its game");
                var overlay = Named(f.View.transform, "Display options overlay");
                foreach (var note in overlay.GetComponentsInChildren<Text>().Where(t => t.name == "Display mode description"))
                {
                    var option = note.GetComponentInParent<Button>();
                    var fill = option.transform.Find("Selected option fill");
                    if (fill != null)
                        DialogTypographyChecks.CheckContrast(note.color, fill.GetComponent<Image>().color, 4.5f, option.name);
                    else DialogTypographyChecks.CheckControlContrast(option, note, 4.5f);
                }
                var pointer = new PointerEventData(f.Events) { position = f.ScreenPoint(FindCard(f.View.transform, "Sudoku")) };
                var hits = new List<RaycastResult>(); f.Events.RaycastAll(pointer, hits);
                Require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(overlay), "Overlay owns pointer rays above covered cards");
                Require(!overlay.GetComponentsInChildren<Text>().Any(t => t.text.Contains("排序")), "Display options contain no sorting capability");
                f.Capture("display-options");
                f.Tap(Named(overlay, "Close display options").GetComponent<Button>());
                Require(!first.IsInteractable(), "Display options keep the lobby blocked while the sheet slides away");
                DialogSheetGeometryChecks.CompleteDismissal(overlay);
                Require(!(bool)Property(f.View, "HasDisplayOptions") && first.IsInteractable(), "Close restores the underlying lobby input");
                f.Tap(first); Require(clicks == 1, "First fresh card tap works immediately after closing options");
            }
            finally { if (first != null) first.onClick = original; }
            foreach (var name in new[] { "Directory", "Single", "Double" })
            {
                f.Scroll.content.anchoredPosition = Vector2.zero; f.Flush(); f.Tap(trigger);
                f.Tap(Named(f.View.transform, "Display mode " + name).GetComponent<Button>());
                DialogSheetGeometryChecks.CompleteDismissal(Named(f.View.transform, "Display options overlay"));
                int expected = name == "Double" ? 0 : name == "Directory" ? 1 : 2;
                Require(Convert.ToInt32(Property(f.View, "Mode")) == expected && !(bool)Property(f.View, "HasDisplayOptions"), "Actual option tap switches to " + name + " and closes the sheet");
                Require(PlayerPrefs.GetInt(PreferenceKey, -1) == expected, "User choice persists independently for " + name);
                var card = FindCard(f.View.transform, "Sudoku").GetComponent<Button>(); f.ShowCard((RectTransform)card.transform);
                LobbyInputTestDriver.CheckGestures(f.Events, f.Camera, f.Scroll, card, f.Flush, Require);
            }
            f.Scroll.content.anchoredPosition = Vector2.zero; f.Flush(); f.Tap(trigger);
            var previousMode = Property(f.View, "Mode");
            DialogScreenshotAudit.TapBackdrop(Named(f.View.transform, "Display options overlay"), "保留原大厅展示模式",
                () => !(bool)Property(f.View, "HasDisplayOptions") && Equals(Property(f.View, "Mode"), previousMode));
            f.Tap(trigger);
            Invoke(f.Host, "HandleBack");
            DialogSheetGeometryChecks.CompleteDismissal(Named(f.View.transform, "Display options overlay"));
            Require(!(bool)Property(f.View, "HasDisplayOptions"), "Host Back closes display options before opening exit confirmation");
            f.Tap(trigger); f.View.gameObject.SetActive(false); f.View.gameObject.SetActive(true); f.Flush();
            Require(!(bool)Property(f.View, "HasDisplayOptions"), "Disabling the lobby clears options and restores modal input ownership");
            f.Tap(trigger); Invoke(f.View, "CloseDisplayOptions"); Invoke(f.View, "CloseDisplayOptions");
            DialogSheetGeometryChecks.CompleteDismissal(Named(f.View.transform, "Display options overlay"));
            Require(!(bool)Property(f.View, "HasDisplayOptions"), "Repeated display close is safe");
        }

        private static Vector2 HorizontalBounds(RectTransform item, RectTransform frame)
        {
            return new Vector2(
                frame.InverseTransformPoint(item.TransformPoint(new Vector3(item.rect.xMin, 0))).x,
                frame.InverseTransformPoint(item.TransformPoint(new Vector3(item.rect.xMax, 0))).x);
        }

        private static void Near(float actual, float expected, string context)
        { Require(Mathf.Abs(actual - expected) <= .1f, context + ": " + actual + " vs " + expected); }

        private sealed class Fixture : IDisposable
        {
            internal readonly int Height;
            internal readonly AppController Host;
            internal readonly Component View;
            internal readonly Camera Camera;
            internal readonly EventSystem Events;
            private readonly GameObject owner, inert;
            private readonly RenderTexture target;
            internal ScrollRect Scroll => (ScrollRect)Property(View, "Scroll");
            internal Fixture(int height)
            {
                Height = height;
                owner = new GameObject("Lobby design fixture");
                var root = new GameObject("Fixture canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<RectTransform>();
                root.SetParent(owner.transform, false); root.sizeDelta = new Vector2(720, height);
                Camera = new GameObject("Fixture camera", typeof(Camera)).GetComponent<Camera>();
                Camera.transform.SetParent(owner.transform, false); Camera.enabled = false;
                Camera.transform.position = new Vector3(0, 0, -10); Camera.orthographic = true;
                Camera.orthographicSize = height * .5f; Camera.aspect = 720f / height;
                Camera.nearClipPlane = .1f; Camera.farClipPlane = 100;
                Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = UiFactory.Paper;
                target = new RenderTexture(720, height, 24); target.Create(); Camera.targetTexture = target;
                var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = Camera;
                Events = new GameObject("Fixture events", typeof(EventSystem)).GetComponent<EventSystem>(); Events.transform.SetParent(owner.transform, false);
                inert = new GameObject("Inert lobby host"); inert.SetActive(false);
                Host = inert.AddComponent<AppController>();
                typeof(AppController).GetField("frame", Members).SetValue(Host, root);
                typeof(AppController).GetField("canvasRoot", Members).SetValue(Host, root);
                try
                {
                    Invoke(Host, "BuildLobby"); View = LobbyDesignChecks.View(Host);
                    // In-memory fresh profiles exercise the real host record refresh without initializing stores.
                    var game = new Game2048((IRandomSource)typeof(AppController).GetField("random", Members).GetValue(Host));
                    typeof(AppController).GetField("game", Members).SetValue(Host, game);
                    typeof(AppController).GetField("data", Members).SetValue(Host, new SaveData { Game = game.GetSnapshot() });
                    typeof(AppController).GetField("scoreText", Members).SetValue(Host, UiFactory.Label(inert.transform, "", 0, 0, 1, 1, 10, Color.white));
                    typeof(AppController).GetField("bestText", Members).SetValue(Host, UiFactory.Label(inert.transform, "", 0, 0, 1, 1, 10, Color.white));
                    typeof(AppController).GetField("jumpPage", Members).SetValue(Host, inert.AddComponent<JumpPage>());
                    typeof(AppController).GetField("sheepPage", Members).SetValue(Host, inert.AddComponent<SheepPage>());
                    var sudoku = inert.AddComponent<SudokuPage>();
                    typeof(SudokuPage).GetField("profile", Members).SetValue(sudoku, new SudokuProfile());
                    typeof(AppController).GetField("sudokuPage", Members).SetValue(Host, sudoku);
                    try { Invoke(Host, "RefreshScores"); }
                    finally
                    {
                        // These uninitialized components only supply the first record snapshot.
                        // Real modal/lifecycle checks must not suspend them as running games.
                        typeof(AppController).GetField("jumpPage", Members).SetValue(Host, null);
                        typeof(AppController).GetField("sheepPage", Members).SetValue(Host, null);
                        typeof(AppController).GetField("sudokuPage", Members).SetValue(Host, null);
                    }
                    Flush();
                }
                catch { Dispose(); throw; }
            }
            internal void Flush() {
                DialogSheetGeometryChecks.CompletePresentation(owner.transform);
                Canvas.ForceUpdateCanvases(); Camera.Render(); Canvas.ForceUpdateCanvases();
            }
            internal Vector2 ScreenPoint(RectTransform rect) { return RectTransformUtility.WorldToScreenPoint(Camera, rect.TransformPoint(rect.rect.center)); }
            internal void Tap(Button button)
            {
                Flush(); using (var driver = new LobbyInputTestDriver(Events)) driver.Tap(ScreenPoint((RectTransform)button.transform)); Flush();
            }
            internal void ShowCard(RectTransform card)
            {
                Scroll.StopMovement(); Flush();
                float top = CardTop(Scroll.content, card);
                Scroll.content.anchoredPosition = new Vector2(0, Mathf.Clamp(top - (Scroll.viewport.rect.height - card.rect.height) * .5f,
                    0, Mathf.Max(0, Scroll.content.rect.height - Scroll.viewport.rect.height))); Flush();
            }
            internal void Capture(string name)
            {
                Flush(); var previous = RenderTexture.active; RenderTexture.active = target;
                var image = new Texture2D(720, Height, TextureFormat.RGB24, false);
                try { image.ReadPixels(new Rect(0, 0, 720, Height), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(output, name + "-720x" + Height + ".png"), image.EncodeToPNG()); }
                finally { Object.DestroyImmediate(image); RenderTexture.active = previous; }
            }
            public void Dispose()
            {
                Object.DestroyImmediate(owner); Object.DestroyImmediate(inert); target.Release(); Object.DestroyImmediate(target);
            }
        }

        private static void Require(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }

        private sealed class Runner : MonoBehaviour { }
    }
}

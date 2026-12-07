using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Runtime.BakeryBasket;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private BakeryPage bakeryPage;
        private BakeryPreferences bakeryPreferences;

        private static void AddBakeryBasketPreview(Transform parent)
        {
            var sample = UiFactory.Rect(parent, "Bakery preview", 449, 30, 240, 124);
            UiFactory.Panel(sample, "Market basket", 20, 41, 200, 77, UiFactory.Hex("424749"));
            UiFactory.CirclePanel(sample, "Tomato", 45, 35, 53, UiFactory.Hex("CD493E"));
            UiFactory.Panel(sample, "Tomato leaf", 63, 30, 19, 11, UiFactory.Hex("587B43"));
            UiFactory.Panel(sample, "Eggplant", 105, 33, 30, 63, UiFactory.Hex("815883"));
            UiFactory.Panel(sample, "Corn", 155, 39, 29, 60, UiFactory.Hex("E0B64F"));
        }

        private void EnterBakeryBasket()
        {
            if (!CanEnterFromLobby()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(false);
            var page = bakeryPage;
            var root = page == null ? UiFactory.Rect(frame, "Bakery Basket page", 0, 0, 720, 1320) : (RectTransform)page.transform;
            if (!TryInitializeGameRoot(root.gameObject, () =>
            {
                if (page == null)
                {
                    bakeryPreferences = BakeryPreferences.Load();
                    UiFactory.Stretch(root);
                    page = root.gameObject.AddComponent<BakeryPage>();
                    page.Initialize(root, ShowLobby,
                        () => activePage == Page.BakeryBasket && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback,
                        bakeryPreferences, ShowBakeryHelp, OpenBakerySettings, ShowBakeryResult);
                }
                page.Enter();
            }))
            {
                bakeryPage = null;
                return;
            }
            bakeryPage = page;
            SetActivePage(Page.BakeryBasket);
        }

        private void ShowBakeryHelp()
        {
            bakeryPage.Suspend();
            var panel = CreateReadingModal(BakeryPage.DisplayName + " · 玩法说明", 610, CloseModal);
            var body = DialogUi.ScrollText(panel,
                "按住物件看轮廓，松手取进七格消除栏。三件同类会消除。清空篮子、消除栏和暂存区即可获胜。\n\n「移出」把消除栏最前面的最多三件移到暂存区，点暂存物件可以放回。\n\n「凑齐」会帮栏中已有的物件补成三件，「打乱」重新排列篮里剩余的物件。这两种道具每局各可用一次。菜市场限时 10 分钟。",
                32, 112, 532, 378, 24);
            var actions = new DialogActionGroup(panel, 32, 0, 532, 68);
            actions.Add("知道了", CloseModal, true);
            body.GetComponentInParent<DialogReadingArea>().FitCard(actions, 24, 28);
            DialogReadingHeader.Attach(panel, body);
            dismissModal = CloseModal;
        }

        private void ShowBakeryResult()
        {
            var page = bakeryPage;
            if (page == null || !page.IsFinal) return;
            var ended = page.Round;
            var result = ResultPresentation.For(page, (RectTransform)page.transform);
            if (!result.Gate(ended, () => activePage == Page.BakeryBasket && modal == null &&
                !paused && focused && page.Round == ended && page.IsFinal, ShowBakeryResult)) return;
            string message = ended.Phase == Core.BakeryBasket.BakeryPhase.Cleared ? "篮子清空了！" :
                ended.Phase == Core.BakeryBasket.BakeryPhase.TimedOut ? $"时间到了，还有 {ended.Remaining + ended.Tray.Count + ended.Reserve.Count} 件未消除。" :
                "消除栏和暂存区都满了。";
            ShowInformation("抓大鹅 · 结算", message, "再来一局", () => page.StartRound(true),
                "查看最终局面", () => result.Inspect(CloseModal));
        }

        private void OpenBakerySettings()
        {
            bakeryPage.Suspend();
            var panel = CreateSheet(BakeryPage.DisplayName + " · 设置", 600);
            DrawBakerySettings(panel);
        }

        private void DrawBakerySettings(RectTransform panel, BakeryTheme? pending = null, string returnTo = null)
        {
            var layout = panel.GetComponentInParent<DialogSheetLayout>();
            float position = layout.NormalizedPosition;
            // Keep the original heading, sheet, scroll viewport and outside-dismiss callback.
            for (int i = panel.childCount - 1; i > 0; i--)
            {
                var row = panel.GetChild(i).gameObject;
                row.SetActive(false);
                row.transform.SetParent(null, false);
                Destroy(row);
            }
            var sections = new DialogSheetSections(panel);
            var active = bakeryPage.ActiveTheme;
            var round = bakeryPage.Round;
            bool hasProgress = round.Remaining != round.PieceCount || round.ShuffleUsed || round.CollectUsed || round.IsFinal;
            var restart = DialogSheetLayout.AfterClose(panel, () =>
            {
                CloseModal();
                bakeryPage.StartRound(true);
            });
            Button focus = null;

            void AddConfirmationRow(string message, string label, string source, Action apply)
            {
                sections.Body(message);
                var actions = new DialogActionGroup(panel, sections.Inset, sections.Reserve(88), sections.Width, 88, 12, columns: 2);
                focus = actions.Add("取消", () => DrawBakerySettings(panel, returnTo: source));
                actions.Add(label, apply, primary: true, destructive: true);
            }

            void SelectTheme(BakeryTheme theme)
            {
                bakeryPreferences.Theme = theme;
                bakeryPreferences.Save();
                if (bakeryPage.ActiveTheme != theme) bakeryPage.ChangeTheme(theme);
                else if (!pending.HasValue) return;
                DrawBakerySettings(panel, returnTo: BakeryThemeCatalog.Get(theme).Title);
            }

            sections.Heading("当前对局");
            if (pending == active)
                AddConfirmationRow("本局进度和暂存物件将清空。", "确认重新开始", "重新开始", restart);
            else
            {
                var button = sections.Action("重新开始", () =>
                {
                    if (hasProgress) DrawBakerySettings(panel, active);
                    else restart();
                });
                if (returnTo == "重新开始") focus = button;
            }
            sections.Heading("数量显示");
            sections.Switch("篮底小件数量", bakeryPreferences.ShowBottom, value =>
            {
                bakeryPreferences.ShowBottom = value;
                SaveBakeryDisplay();
            });
            sections.Switch("篮中剩余数量", bakeryPreferences.ShowRemaining, value =>
            {
                bakeryPreferences.ShowRemaining = value;
                SaveBakeryDisplay();
            });
            sections.Heading("3D 主题");
            sections.Switch("进入时随机主题", bakeryPreferences.RandomOnEntry, value =>
            {
                bakeryPreferences.RandomOnEntry = value;
                SaveBakeryDisplay();
            });
            sections.Body("切换主题会重开当前篮。");
            float column = (sections.Width - 12) / 2;
            float top = 0;
            var themes = BakeryThemeCatalog.All;
            for (int i = 0; i < themes.Count; i++)
            {
                var option = themes[i];
                if (i % 2 == 0) top = sections.Reserve(88);
                var button = DialogUi.ActionButton(panel, option.Title, sections.Inset + i % 2 * (column + 12), top, column, 88, () =>
                {
                    if (option.Theme != active && hasProgress) DrawBakerySettings(panel, option.Theme);
                    else SelectTheme(option.Theme);
                }, primary: option.Theme == active);
                if (returnTo == option.Title) focus = button;
            }
            if (pending.HasValue && pending.Value != active)
            {
                var option = BakeryThemeCatalog.Get(pending.Value);
                AddConfirmationRow("切换到「" + option.Title + "」将清空本局进度和暂存物件。", "确认切换", option.Title,
                    () => SelectTheme(option.Theme));
            }
            AddFeedbackControls(panel, sections);
            sections.Action("完成", dismissModal, true);
            sections.Finish();
            layout.NormalizedPosition = position;
            if (focus == null) return;
            layout.Reveal((RectTransform)focus.transform);
            var events = EventSystem.current;
            if (DialogMenuButton.UsingDirectionalInput && events != null && !events.alreadySelecting)
                events.SetSelectedGameObject(focus.gameObject);
        }

        private void SaveBakeryDisplay()
        {
            bakeryPreferences.Save();
            bakeryPage.ApplyDisplay();
        }
    }
}

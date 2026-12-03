using System;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.GoldMiner;

namespace XanaduYonder.Runtime.GoldMiner
{
    internal sealed partial class GoldMinerPage
    {
        private Action modalBack;

        private RectTransform ModalPanel(float width, float height, Action sheetBack = null, Action outside = null)
        {
            FlushBeforePause();
            session.Suspend(GoldMinerSuspendReason.BlockingModal);
            input?.ResetGeneration();
            sound?.StopAll();
            CloseModal();
            var shade = DialogUi.ModalOverlay(view, "Gold Miner modal");
            modal = shade.rectTransform;
            if (sheetBack != null)
            {
                var body = DialogSheetLayout.Create(shade, "Gold Miner sheet", width, height, outside ?? sheetBack);
                StyleDialogSurface(body.GetComponentInParent<DialogSheetLayout>().GetComponent<Image>(), height);
                modalBack = DialogSheetLayout.AfterClose(body, sheetBack);
                return body;
            }
            DialogOutsideTap.Bind(shade, () => modalBack?.Invoke());
            width = Mathf.Min(width, layout.Safe.width - 48);
            height = Mathf.Min(height, layout.Safe.height - 72);
            float left = layout.Safe.center.x - width * .5f, top = layout.Safe.center.y - height * .5f;
            var panel = DialogCorners.Panel(modal, "Dialog panel", left, top, width, height, DialogUi.Surface, DialogCorners.Surface).rectTransform;
            StyleDialogSurface(panel.GetComponent<Image>(), height);
            DialogOutsideTap.Protect(panel);
            return panel;
        }

        private RectTransform Dialog(string title, string description, float actionsHeight, out float actionsTop)
        {
            var panel = ModalPanel(layout.Cooperative ? 650 : 636, 510);
            float width = panel.rect.width;
            var heading = TextLabel(panel, title, 32, 20, width - 64, 60, 36, Forest, TextAnchor.MiddleCenter, true);
            const float bodyTop = 92, gap = 20, bottom = 24;
            float limit = Mathf.Max(1, panel.rect.height - bodyTop - gap - actionsHeight - bottom);
            var body = DialogUi.ScrollText(panel, description, 32, bodyTop, width - 64, limit, 24, fitHeight: true, heading: heading);
            actionsTop = bodyTop + ((RectTransform)body.transform.parent).rect.height + gap;
            float height = actionsTop + actionsHeight + bottom;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, height * .5f - layout.Safe.center.y);
            return panel;
        }

        private Rect FitHeaderArtwork(RectTransform panel, float width, float height, float bottom)
        {
            const float top = 8;
            float scale = Mathf.Min(1, Mathf.Max(1, bottom - top) / height);
            width *= scale;
            height *= scale;
            return new Rect((panel.rect.width - width) * .5f, top, width, height);
        }

        private void ReadyAmounts(RectTransform panel, GoldMinerState state, bool coop, float x, float y, float width, float height)
        {
            const float gap = 14, right = 18;
            float inset = height + 2;
            float available = 2 * height + gap;
            var metrics = UiFactory.Rect(panel, "Ready amounts", x, y, width, available);
            var table = new DialogMetricTable(metrics, inset, width - inset - right, 25, rowGap: gap, minRowHeight: height);

            void Add(string name, string caption, long value, bool target)
            {
                var cells = table.Add(caption, value.ToString());
                var row = (RectTransform)cells.label.transform.parent;
                row.name = name;
                var background = BorderedPanel(row, "Amount background", -inset, 0, width, height,
                    UiFactory.Hex("FAEED2"), UiFactory.Hex("DFC599"), 25, 2);
                var outer = background.rectTransform;
                UiFactory.Stretch(outer);
                outer.offsetMin = new Vector2(-inset, 0);
                outer.offsetMax = new Vector2(right, 0);
                var inner = (RectTransform)outer.Find("Inset");
                UiFactory.Stretch(inner);
                inner.offsetMin = Vector2.one * 2;
                inner.offsetMax = -Vector2.one * 2;
                ArtIcon(outer, name + " icon", target ? "ui/hud-icon-atlas" : "objects/ui_gold_coin",
                    17, 12, height - 24, height - 24, target ? "target_flag" : null);
                outer.SetAsFirstSibling();
            }

            Add("Ready target", coop ? "目标" : "目标金额", state.Target, true);
            Add("Ready funds", coop ? "资金" : "当前资金", state.Cash, false);
            panel.GetComponentInParent<DialogTypography>().FitContent(() =>
            {
                float measured = table.Layout(0);
                float scale = Mathf.Min(1, available / measured);
                metrics.localScale = Vector3.one * scale;
                metrics.anchoredPosition = new Vector2(x + width * (1 - scale) * .5f, -y);
            });
        }

        private void CloseModal()
        {
            modalBack = null;
            SetGameplayElementsVisible(true, "Mine HUD", "Mine world", "Mine touch hint", "Dynamite P1", "Dynamite P2",
                "Player badge P1", "Player badge P2", "左半屏点击出钩", "右半屏点击出钩");
            if (modal == null) return;
            modal.gameObject.SetActive(false);
            Destroy(modal.gameObject);
            modal = null;
        }

        private void ContinueRun(bool start)
        {
            if (!focused || backgrounded || orientation == null || orientation.IsPending) return;
            // Down contacts from the dialog must lift before the mine accepts them.
            input?.QuarantineActiveTouches();
            CloseModal();
            session.Resume(GoldMinerSuspendReason.BlockingModal | GoldMinerSuspendReason.NeedsExplicitContinue);
            accumulator = 0;
            lastRealTime = Time.realtimeSinceStartupAsDouble;
            lastFrameRealTime = lastRealTime;
            if (start && !session.StartLevel()) { ShowReady(); return; }
            renderedPhase = session.GetStateSnapshot().Phase;
            Save();
        }

        private void ShowReady()
        {
            var run = session.GetRunSnapshot();
            if (run == null) return;
            bool coop = run.Mode == GoldMinerMode.Coop;
            var state = run.Current;
            var panel = ModalPanel(coop ? 830 : 610, coop ? 520 : 920, ShowSelection);
            SetGameplayElementsVisible(false, "Mine HUD", "Mine world", "Mine touch hint", "Dynamite P1", "Dynamite P2",
                "Player badge P1", "Player badge P2", "左半屏点击出钩", "右半屏点击出钩");
            float w = panel.rect.width, h = panel.rect.height;
            float inset = Mathf.Max(38, w * DialogTypography.ReadingInset / 360f);
            string tip = state.LevelIndex >= 5 ? "留意移动的钻石" : state.LevelIndex >= 3 ? "小鼹鼠会来回跑动" : state.LevelIndex >= 2 ? "钻石价值高，看准再出钩" : "大金块更值钱，回收也更慢";
            if (state.Source != null) tip = coop ? "两人共享炸药，留意本关目标" : "矿场按组变化，留意炸药桶与移动目标";
            if (coop)
            {
                GoldMinerSceneView.Picture(panel, "Ready miners", art.Get("backgrounds/mode-coop-illustration"), 32, 80, w * .39f, 204);
                TextLabel(panel, "第 " + state.LevelIndex + " 关", inset, 18, w - 2 * inset, 64, 48, Forest, TextAnchor.MiddleLeft, true);
                ReadyAmounts(panel, state, true, w * .44f, 120, w * .51f, 70);
                TextLabel(panel, tip, inset, 295, w - 2 * inset, 44, 23, UiFactory.Hex("6B421F"), TextAnchor.MiddleLeft, true);
                TextLabel(panel, "P1 点击左半屏 · P2 点击右半屏 · " + (state.Source != null ? "40" : "60") + " 秒合力达标", inset, h - 169, w - 2 * inset, 40, 22, Forest, TextAnchor.MiddleLeft);
                var actions = new DialogActionGroup(panel, 30, h - 99, w - 60, 64, 20, columns: 2);
                AddMineAction(actions, "返回模式", modalBack);
                AddMineAction(actions, "开始采矿", DialogSheetLayout.AfterClose(panel, () => ContinueRun(true)), true);
            }
            else
            {
                var readyArt = FitHeaderArtwork(panel, 450, 300, 152);
                GoldMinerSceneView.Picture(panel, "Ready miner", art.Get("characters/ready-thumbsup-miner-v2"), readyArt.x, readyArt.y, readyArt.width, readyArt.height).raycastTarget = true;
                TextLabel(panel, "第 " + state.LevelIndex + " 关", inset, 160, w - 2 * inset, 105, 66, Forest, TextAnchor.MiddleLeft, true);
                ReadyAmounts(panel, state, false, 48, 285, w - 96, 86);
                string tipKey = state.Source != null ? "objects/ore_gold_large" : state.LevelIndex >= 3 ? "characters/mole-idle" : state.LevelIndex >= 2 ? "objects/ore_diamond" : "objects/ore_gold_large";
                ArtIcon(panel, "Level feature", tipKey, w * .5f - 100, 492, 200, h - 730);
                if (state.Source == null && state.LevelIndex >= 5) ArtIcon(panel, "Moving diamond", "objects/ore_diamond", w * .5f + 15, 532, 80, 70);
                TextLabel(panel, tip, inset, h - 231, w - 2 * inset, 44, 26, UiFactory.Hex("6B421F"), TextAnchor.MiddleLeft, true);
                var actions = new DialogActionGroup(panel, 48, h - 171, w - 96, 68, 16);
                AddMineAction(actions, "开始采矿", DialogSheetLayout.AfterClose(panel, () => ContinueRun(true)), true);
                AddMineAction(actions, "返回模式", modalBack);
            }
            if (!state.ActiveBuffs.IsEmpty)
                TextLabel(panel, "补给已生效 · 重试本关仍保留", inset, h - (coop ? 128 : 274), w - 2 * inset, 30, 17, Teal, TextAnchor.MiddleLeft);
        }

        private void ShowPause()
        {
            FlushBeforePause();
            var state = session.GetStateSnapshot();
            if (state == null) { ShowSelection(); return; }
            if (state.Phase == GoldMinerPhase.Ready) { ShowReady(); return; }
            if (state.Phase == GoldMinerPhase.Shop)
            {
                var run = session.GetRunSnapshot();
                if (AtSourceSaveLimit(run)) ShowResult(run);
                else ConfirmExit(ShowSelection);
                return;
            }
            if (state.Phase == GoldMinerPhase.Won || state.Phase == GoldMinerPhase.Failed || state.Phase == GoldMinerPhase.Completed)
            { ShowResult(session.GetRunSnapshot()); return; }
            var panel = ModalPanel(540, 420, () => ContinueRun(false));
            var rows = new DialogSheetSections(panel, 22, 30, 66, 8);
            TextLabel(panel, "休息一下", rows.Inset, rows.Reserve(62), rows.Width, 62, 36, Forest, TextAnchor.MiddleLeft, true);
            rows.Body("游戏已暂停");
            var actions = rows.ActionGroup(3);
            AddMineAction(actions, "继续游戏", modalBack, true);
            AddMineAction(actions, "重新开始", DialogSheetLayout.AfterClose(panel, () =>
                Confirm("重试本关？", "将恢复本关开始时的资金、矿场和道具。\n本次获得的金额会撤销。", "重试本关", RetryLevel, ShowPause)));
            AddMineAction(actions, "更多选项", DialogSheetLayout.AfterClose(panel, ShowPauseOptions));
            rows.Finish();
            Save();
        }

        private void ShowPauseOptions()
        {
            var panel = ModalPanel(540, 474, sheetBack: ShowPause);
            var sections = new DialogSheetSections(panel, 90, 36, 68, 12);
            TextLabel(panel, "更多选项", sections.Inset, 22, sections.Width, 62, 30, Forest, TextAnchor.MiddleLeft, true);
            sections.Heading("声音与触感");
            DialogUi.FeedbackSwitches(panel, sections.Inset, sections.Reserve(68), sections.Width, 68, 14, soundEnabled(), hapticsEnabled(),
                value => { setSound(value); SettingsChanged(); }, value => setHaptics(value));
            bool coop = session.ActiveMode == GoldMinerMode.Coop;
            bool source = session.GetRunSnapshot().BalanceProfile == GoldMinerBalanceProfile.Source;
            sections.Heading(coop ? "双人合作 · 玩法说明" : "单人闯关 · 玩法说明");
            if (coop)
            {
                HelpControl(panel, sections.Inset, sections.Reserve(110), sections.Width, "左半屏点击", "P1 出钩", Amber);
                HelpControl(panel, sections.Inset, sections.Reserve(110), sections.Width, "右半屏点击", "P2 出钩", Teal);
            }
            else HelpControl(panel, sections.Inset, sections.Reserve(110), sections.Width, "看准摆动方向", "点击矿区出钩", Amber);
            sections.Body("矿物回到地面才入账，重物回收更慢。炸药可丢弃钩上物品，加快回收。"
                + (source ? "时间到立即结算，未送回的矿物不计入资金。" : "时间到后，已出发的钩子会完成最后一趟。")
                + (coop ? source ? "两人共同达成目标，炸药共享。" : "两人共同达成目标，炸药各自使用。" : "达成目标后，还能继续赚取资金。"), 22);
            sections.Heading("对局操作");
            var actions = sections.ActionGroup(2);
            AddMineAction(actions, "返回大厅", DialogSheetLayout.AfterClose(panel, () => ConfirmExit(ReturnToLobby)));
            AddMineAction(actions, "返回暂停菜单", modalBack, true);
            sections.Finish();
        }

        private void SetGameplayElementsVisible(bool visible, params string[] names)
        {
            if (view == null) return;
            foreach (string name in names)
            {
                var item = view.Find(name);
                if (item != null) item.gameObject.SetActive(visible);
            }
        }

        private void HelpControl(Transform parent, float x, float y, float width, string title, string action, Color playerColor)
        {
            var panel = BorderedPanel(parent, "Help control " + action, x, y, width, 110,
                playerColor == Amber ? UiFactory.Hex("FFF0C9") : UiFactory.Hex("E1F4EC"), playerColor, 28, 2);
            DialogOutsideTap.Protect((RectTransform)panel.transform);
            var tap = UiFactory.CirclePanel(panel.transform, "Tap target", 22, 24, 60, playerColor);
            UiFactory.CirclePanel(tap.transform, "Tap ring", 7, 7, 46, Cream);
            UiFactory.CirclePanel(tap.transform, "Tap centre", 15, 15, 30, playerColor);
            TextLabel(panel.transform, title, 99, 14, width - 112, 38, 24, Forest, TextAnchor.MiddleLeft, true);
            TextLabel(panel.transform, action, 99, 54, width - 112, 40, 27, playerColor, TextAnchor.MiddleLeft, true);
        }

        private void ShowResult(GoldMinerRunSnapshot run)
        {
            var state = run.Current;
            bool failed = state.Phase == GoldMinerPhase.Failed;
            bool complete = state.Phase == GoldMinerPhase.Completed;
            bool saveLimit = !failed && AtSourceSaveLimit(run);
            bool coop = run.Mode == GoldMinerMode.Coop;
            var panel = ModalPanel(coop ? 740 : 636, coop ? 520 : 920, ShowSelection, outside: CloseModal);
            float w = panel.rect.width, h = panel.rect.height;
            float inset = Mathf.Max(38, w * DialogTypography.ReadingInset / 360f);
            float titleY = failed ? (coop ? 148 : 262) : (coop ? 86 : 204);
            string title = failed ? "再试一次吧" : saveLimit ? "已达本轮关卡上限" : complete ? "满载而归！" : coop ? "合作过关！" : "顺利过关！";
            var heading = TextLabel(panel, title, inset, titleY, w - inset * 2, coop ? 70 : 92,
                coop ? 44 : 52, Forest, TextAnchor.MiddleLeft, true);
            heading.name = "Result heading";
            if (failed)
            {
                float artWidth = coop ? 370 : w - 36;
                float artHeight = artWidth * 1064 / 1478;
                var artBounds = FitHeaderArtwork(panel, artWidth, artHeight, titleY - 4);
                var miner = GoldMinerSceneView.Picture(panel, "Retry miner", art.Get("characters/result-failed-miner-sign-v2"),
                    artBounds.x, artBounds.y, artBounds.width, artBounds.height);
                miner.raycastTarget = true;
                var sign = TextLabel(miner.transform, "这次还差一点", artBounds.width * .11f, artBounds.height * .74f,
                    artBounds.width * .78f, artBounds.height * .2f, Mathf.RoundToInt(artBounds.height * .115f),
                    UiFactory.Hex("FFF0BC"), TextAnchor.MiddleCenter, true);
                var outline = sign.gameObject.AddComponent<Outline>();
                outline.effectColor = UiFactory.Hex("5E3416");
                outline.effectDistance = new Vector2(2, -2);
            }
            else
            {
                SetGameplayElementsVisible(false, "Mine HUD", "Mine touch hint", "Dynamite P1", "Dynamite P2", "左半屏点击出钩", "右半屏点击出钩");
                var victoryArt = FitHeaderArtwork(panel, coop ? 300 : 360, coop ? 200 : 260, titleY - 8);
                GoldMinerSceneView.Picture(panel, "Victory badge", art.Get("ui/badge-victory"), victoryArt.x, victoryArt.y,
                    victoryArt.width, victoryArt.height).raycastTarget = true;
                string subtitle = saveLimit ? "本轮进度已保留，可返回模式开始新挑战" : "第 " + state.LevelIndex + " 关完成";
                TextLabel(panel, subtitle, inset, titleY + (coop ? 65 : 90), w - inset * 2, 40, 25,
                    UiFactory.Hex("7E643D"), TextAnchor.MiddleLeft, true);
            }
            float statsY = coop ? (failed ? 225 : 198) : 360;
            var stats = BorderedPanel(panel, "Result amounts", 38, statsY, w - 76, coop ? 86 : 138,
                UiFactory.Hex("F7EACF"), UiFactory.Hex("DEC99E"), 23, 2);
            LayoutResultAmounts(stats.rectTransform, state, coop);
            if (failed)
                TextLabel(panel, "还差  " + Math.Max(0, state.Target - state.Cash), inset, coop ? 323 : 522, w - inset * 2, coop ? 62 : 88, 40,
                    UiFactory.Hex("B97508"), TextAnchor.MiddleLeft, true);
            else if (coop)
            {
                TextLabel(panel, "本关贡献", inset, 291, w - inset * 2, 34, 21, Forest, TextAnchor.MiddleLeft, true);
                Contribution(panel, 0, 38, 334, (w - 88) * .5f, state.Players[0].LevelCollected);
                Contribution(panel, 1, w * .5f + 6, 334, (w - 88) * .5f, state.Players[1].LevelCollected);
            }
            else TextLabel(panel, "本关收获  +" + state.Players[0].LevelCollected, inset, 525, w - inset * 2, 72, 31, Forest, TextAnchor.MiddleLeft, true);
            Action next = () =>
            {
                if (failed) RetryLevel();
                else if (saveLimit) ShowSelection();
                else if (complete) ChooseMode(run.Mode, true);
                else if (Apply(() => session.PrepareEnterShop())) RebuildRun();
                else ShowOperationError(() => ShowResult(session.GetRunSnapshot()));
            };
            string label = failed ? "重新挑战" : saveLimit ? "返回模式" : complete ? "再开一轮" : "进入商店";
            if (coop)
            {
                var actions = new DialogActionGroup(panel, 38, h - 90, w - 76, 64, 14, columns: 2);
                AddMineAction(actions, "返回大厅", DialogSheetLayout.AfterClose(panel, ReturnToLobby));
                AddMineAction(actions, label, DialogSheetLayout.AfterClose(panel, next), true);
            }
            else
            {
                var actions = new DialogActionGroup(panel, 68, h - 230, w - 136, 84, 20);
                AddMineAction(actions, label, DialogSheetLayout.AfterClose(panel, next), true);
                AddMineAction(actions, "返回大厅", DialogSheetLayout.AfterClose(panel, ReturnToLobby));
            }
        }

        private void LayoutResultAmounts(RectTransform container, GoldMinerState state, bool coop)
        {
            float w = container.rect.width, h = container.rect.height;
            var cash = TextLabel(container, state.Cash.ToString(), 0, 0, w, h, 35, Forest, TextAnchor.MiddleLeft, true);
            var target = TextLabel(container, state.Target.ToString(), 0, 0, w, h, 35, Forest, TextAnchor.MiddleLeft, true);
            var cashTitle = TextLabel(container, coop ? "团队资金" : "本局资金", 0, 0, w, h, 20, Forest, TextAnchor.MiddleLeft, true);
            var targetTitle = TextLabel(container, "过关目标", 0, 0, w, h, 20, Forest, TextAnchor.MiddleLeft, true);
            var coin = UiFactory.Rect(container, "Coin slot", 0, 0, 1, 1);
            var flag = UiFactory.Rect(container, "Target slot", 0, 0, 1, 1);
            ArtIcon(coin, "Result coin", "objects/ui_gold_coin", 0, 0, h * .52f, h * .52f);
            ArtIcon(flag, "Result target", "ui/hud-icon-atlas", 0, 0, h * .49f, h * .52f, "target_flag");
            var rule = UiFactory.Panel(container, "Separator", 0, 0, 1, 1, UiFactory.Hex("C7B990"), false).rectTransform;
            float cashWidth = w * .5f - h * .8f, targetWidth = w * .49f - h * .72f;
            container.GetComponentInParent<DialogTypography>().FitContent(() =>
            {
                bool rows = cash.preferredWidth > cashWidth || target.preferredWidth > targetWidth;
                float iconHeight = rows ? Mathf.Min(42, h * .3f) : h * .52f;
                coin.localScale = flag.localScale = Vector3.one * (iconHeight / (h * .52f));
                cash.alignment = target.alignment = rows ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                if (rows)
                {
                    float half = h * .5f;
                    float titleX = 16 + iconHeight + 10;
                    float titleWidth = Mathf.Ceil(Mathf.Max(cashTitle.preferredWidth, targetTitle.preferredWidth));
                    float valueX = titleX + titleWidth + 12;
                    for (int i = 0; i < 2; i++)
                    {
                        float y = i * half;
                        var icon = i == 0 ? coin : flag;
                        icon.anchoredPosition = new Vector2(16, -y - (half - iconHeight) * .5f);
                        Place(i == 0 ? cashTitle.rectTransform : targetTitle.rectTransform, titleX, y, titleWidth, half);
                        Place(i == 0 ? cash.rectTransform : target.rectTransform, valueX, y, w - valueX - 16, half);
                    }
                    Place(rule, 16, half, w - 32, 1);
                }
                else
                {
                    coin.anchoredPosition = new Vector2(16, -h * .24f);
                    flag.anchoredPosition = new Vector2(w * .51f + 10, -h * .24f);
                    Place(cashTitle.rectTransform, h * .75f, h * .1f, cashWidth, h * .32f);
                    Place(cash.rectTransform, h * .75f, h * .42f, cashWidth, h * .5f);
                    Place(targetTitle.rectTransform, w * .51f + h * .66f, h * .1f, targetWidth, h * .32f);
                    Place(target.rectTransform, w * .51f + h * .66f, h * .42f, targetWidth, h * .5f);
                    Place(rule, w * .5f, 18, 1, h - 36);
                }
            });

            void Place(RectTransform rect, float x, float y, float width, float height)
            {
                rect.anchoredPosition = new Vector2(x, -y);
                rect.sizeDelta = new Vector2(width, height);
            }
        }

        private void Contribution(Transform parent, int player, float x, float y, float width, long value)
        {
            var panel = BorderedPanel(parent, "Contribution P" + (player + 1), x, y, width, 62,
                player == 0 ? UiFactory.Hex("FFE5AC") : UiFactory.Hex("CFEEEA"), player == 0 ? Amber : Teal, 17, 2);
            TextLabel(panel.transform, "P" + (player + 1), 12, 0, 56, 62, 26, player == 0 ? UiFactory.Hex("91500C") : Teal, TextAnchor.MiddleCenter, true);
            ArtIcon(panel.transform, "Contribution coin", "objects/ui_gold_coin", 75, 8, 44, 44);
            TextLabel(panel.transform, "+" + value, 130, 0, width - 145, 62, 30, Forest, TextAnchor.MiddleLeft, true);
        }

        private void RetryLevel()
        {
            if (Apply(() => session.PrepareRetryLevel())) RebuildRun();
            else ShowOperationError(RetryLevel);
        }

        private void Confirm(string title, string detail, string actionLabel, Action action, Action cancel)
        {
            var panel = Dialog(title, detail, 143, out float top);
            float w = panel.rect.width;
            var actions = new DialogActionGroup(panel, 38, top, w - 76, 64, 15);
            AddMineAction(actions, "取消", () => { CloseModal(); cancel(); }, true);
            AddMineAction(actions, actionLabel, () => { CloseModal(); action(); });
            modalBack = cancel;
        }

        private void ConfirmExit(Action destination, Action cancel = null)
        {
            bool toLobby = destination == (Action)ReturnToLobby;
            var panel = ModalPanel(layout.Cooperative ? 650 : 636, 440);
            float w = panel.rect.width, h = panel.rect.height;
            TextLabel(panel, toLobby ? "返回大厅？" : "返回模式选择？", 28, 28, w - 56, 82, 48, Forest, TextAnchor.MiddleCenter, true);
            TextLabel(panel, "本局进度会自动保存", 32, 130, w - 64, 52, 29, Forest, TextAnchor.MiddleCenter);
            var actions = new DialogActionGroup(panel, 38, h - 208, w - 76, 80, 18);
            bool returnToShop = !toLobby || renderedPhase == GoldMinerPhase.Shop;
            AddMineAction(actions, returnToShop ? "返回商店" : "继续游戏", () =>
            {
                if (cancel != null) cancel();
                else if (toLobby) ContinueRun(false);
                else RebuildRun();
            }, true);
            AddMineAction(actions, toLobby ? "返回大厅" : "返回模式", destination, false);
            modalBack = cancel ?? (toLobby ? (Action)ShowPauseOptions : RebuildRun);
        }

        private void ShowWaiting(string text)
        {
            NewView("bg-mode-select", selecting ? GoldMinerMode.Solo : session.ActiveMode);
            TextLabel(view, text, layout.Safe.x + 30, layout.Safe.center.y - 40, layout.Safe.width - 60, 80,
                32, Forest, TextAnchor.MiddleCenter, true);
        }

        private void ShowOperationError(Action retry, bool returnToLobby = false, string detail = null)
        {
            ShowErrorDialog(detail ?? message ?? "屏幕切换尚未完成，请重试。", retry,
                returnToLobby ? "返回大厅" : "返回模式", returnToLobby ? (Action)ReturnToLobby : ShowSelection);
        }

        private void ShowErrorDialog(string detail, Action retry, string cancelLabel, Action cancel)
        {
            var panel = Dialog("暂时无法继续", detail, 58, out float top);
            float w = panel.rect.width;
            var actions = new DialogActionGroup(panel, 28, top, w - 56, 58, 16, columns: 2);
            AddMineAction(actions, cancelLabel, cancel);
            AddMineAction(actions, "重试", retry, true);
            modalBack = cancel;
        }

        private void ShowSaveFailure()
        {
            ShowOperationError(() =>
            {
                if (Apply(() => session.PrepareSettlement())) RebuildRun();
                else ShowSaveFailure();
            });
        }

        private void ShowRecovery(Action resume)
        {
            Confirm("进度文件无法读取", "当前存档及备份均不可用。\n可以先归档原文件，再建立新进度。\n其他游戏的存档不会改变。", "归档并重建", () =>
            {
                string error;
                if (!store.TryArchiveInvalid(out error))
                {
                    Debug.LogWarning("Gold Miner archive: " + error);
                    SetMessage("原进度无法归档，请检查设备剩余空间后重试。");
                    ShowOperationError(() => ShowRecovery(resume));
                    return;
                }
                session = new GoldMinerSession();
                message = null;
                SaveError = null;
                resume();
            }, BuildSelection);
        }
    }
}

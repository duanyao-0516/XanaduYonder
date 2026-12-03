using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.AircraftFire;

namespace XanaduYonder.Runtime.AircraftFire
{
    internal sealed partial class AircraftFirePage
    {
        private const float DialogWidth = 568, ContentInset = 36, ContentWidth = DialogWidth - 2 * ContentInset;
        private const float ActionHeight = 80, ActionGap = 12;
        private enum DialogKind { None, Pause, Restart, Help, Records, Result }
        private GameObject dialog;
        private DialogKind dialogKind;
        private bool reviewingResult;

        private RectTransform Dialog(DialogKind kind, string title, float height)
        {
            CloseDialog(); pointer.Cancel();
            var overlay = DialogUi.ModalOverlay(hud, "Aircraft " + kind + " overlay");
            DialogOutsideTap.Bind(overlay, DismissOutside);
            dialog = overlay.gameObject; dialogKind = kind;
            var panel = DialogCorners.Panel(overlay.transform, "Aircraft dialog", 0, 0, DialogWidth, height, DialogUi.Surface, DialogCorners.Surface);
            UiFactory.Center(panel.rectTransform); panel.raycastTarget = true;
            if (kind != DialogKind.Restart) DialogSheetLayout.Present(panel.rectTransform);
            UiFactory.Label(panel.transform, title, ContentInset, 20, ContentWidth, 60, 32, UiFactory.Ink,
                TextAnchor.MiddleLeft, FontStyle.Bold).name = "Dialog title";
            return panel.rectTransform;
        }

        private static DialogActionGroup Actions(RectTransform panel, float top = 0)
        {
            return new DialogActionGroup(panel, ContentInset, top, ContentWidth, ActionHeight, ActionGap);
        }

        private void DismissOutside()
        {
            if (dialogKind == DialogKind.Restart) { ShowPause(); return; }
            if (dialogKind == DialogKind.Pause) { Continue(); return; }
            if (dialogKind == DialogKind.Result) reviewingResult = true;
            CloseDialog();
        }

        private void CloseDialog()
        {
            if (dialog != null) { DialogSheetLayout.Release(dialog); dialog = null; }
            dialogKind = DialogKind.None;
        }
        private void ShowPause()
        {
            if (game == null || settingsBlocked) return;
            var panel = Dialog(DialogKind.Pause, "游戏暂停", 400);
            var actions = Actions(panel, 94);
            actions.Add("继续飞行", Continue, true);
            if (game.Mode == AircraftMode.Classic) actions.Add("重开选项", ShowRestartOptions);
            else actions.Add("重新开始", () => StartRun(selectedMode, selectedCrazy));
            actions.Add("主菜单", ShowMenu);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actions.Bottom + 28);
        }
        private void ShowRestartOptions()
        {
            var panel = Dialog(DialogKind.Restart, "重新开始经典模式", 450);
            var message = UiFactory.Label(panel, "选择后开始新局，历史成绩保留。", ContentInset, 90, ContentWidth, 48,
                24, UiFactory.Ink, TextAnchor.MiddleLeft);
            var actions = Actions(panel);
            actions.Add("重新开始", () => StartRun(selectedMode, selectedCrazy), true);
            actions.Add(selectedCrazy ? "普通进攻" : "疯狂进攻", () => StartRun(AircraftMode.Classic, !selectedCrazy));
            actions.Add("返回暂停菜单", ShowPause);
            panel.GetComponentInParent<DialogTypography>().FitContent(() =>
            {
                float bodyHeight = Mathf.Ceil(message.preferredHeight);
                message.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight);
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actions.Layout(90 + bodyHeight + 20) + 28);
            });
        }
        private void ShowHelp()
        {
            var panel = Dialog(DialogKind.Help, "飞机大战 · 玩法说明", 668);
            var body = "拖动战机移动，子弹自动发射。手指可以落在战场任意位置，战机跟随拖动方向。\n\n"
                + "躲避敌机和子弹。每局有 3 条生命，受击后短暂无敌。击毁小型、中型和大型敌机分别获得 1,000、6,000、30,000 分。\n\n"
                + "红色降落伞补充炸弹，点击左下角清除敌机与敌弹；蓝色降落伞提供 90 次双发射击。炸弹对关卡 Boss 造成 30 点伤害。\n\n"
                + "在入口选择经典或关卡模式。经典可在暂停菜单切换普通／疯狂并开始新局；关卡共 7 关，击败 Boss 进入下一关。";
            var instructions = DialogUi.ScrollText(panel, body, ContentInset, 94, ContentWidth, 468, 22, fitHeight: true);
            DialogReadingHeader.Attach(panel, instructions);
            var reading = (RectTransform)instructions.transform.parent;
            var actions = Actions(panel, 94 + reading.rect.height + 20);
            actions.Add("知道了", CloseDialog, true);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actions.Bottom + 28);
        }
        private void ShowRecords()
        {
            if (!visible || game != null || settingsBlocked || !HostAllows) return;
            var panel = Dialog(DialogKind.Records, "历史成绩", 390);
            var table = new DialogMetricTable(panel, ContentInset, ContentWidth);
            table.Add("经典模式", profile.ClassicBestScore.ToString("N0"));
            table.Add("疯狂进攻", profile.CrazyBestScore.ToString("N0"));
            table.Add("关卡模式", profile.LevelBestScore.ToString("N0"));
            table.Add("最高到达", profile.HighestStage == 0 ? "尚无纪录" : "第 " + profile.HighestStage + " 关");
            Text notice = null;
            string caption = saveError == null ? "从备份修复主存档" : "重试保存纪录";
            if (AwaitingNewRecord)
            {
                caption = "重新读取纪录";
                notice = UiFactory.Label(panel, AircraftFireSaveStore.UnreadableRecords, ContentInset, 0, ContentWidth, 48,
                    22, DialogUi.NoteInk, TextAnchor.MiddleLeft);
                notice.name = "Record recovery note";
            }
            var actions = Actions(panel);
            actions.Add("返回", CloseDialog, true);
            if (SaveError != null) actions.Add(caption, () => { RetrySave(); ShowRecords(); });
            table.FitCard(90, actions, notice);
        }
        private void ShowResult()
        {
            reviewingResult = false;
            var won = game.Phase == AircraftPhase.Completed;
            var panel = Dialog(DialogKind.Result, won ? "全部通关" : "游戏结束", 480);
            var table = new DialogMetricTable(panel, ContentInset, ContentWidth);
            table.Add("本局得分", game.Score.ToString("N0"));
            table.Add("最高纪录", BestScore.ToString("N0"));
            var canRevive = !won && game.CanRevive;
            var actions = Actions(panel);
            if (canRevive) actions.Add("继续挑战 · 本局复活一次", () =>
            {
                if (game.Revive()) { terminalPresentation = 0; CloseDialog(); pointer.Cancel(); Refresh(); }
            }, true);
            actions.Add("再来一局", () => StartRun(selectedMode, selectedCrazy), !canRevive);
            actions.Add("主菜单", ShowMenu);
            table.FitCard(90, actions);
        }
    }
}

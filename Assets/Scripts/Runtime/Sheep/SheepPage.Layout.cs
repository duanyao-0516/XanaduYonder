using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Sheep;

namespace XanaduYonder.Runtime.Sheep
{
    internal sealed partial class SheepPage
    {
        private void BuildLayout(RectTransform root)
        {
            var nav = UiFactory.Band(root, "Sheep navigation", 0, 92, 0);
            UiFactory.NavigationButton(nav, UiIconKind.Home, returnLobby);
            UiFactory.NavigationButton(nav, UiIconKind.Restart, ConfirmRestart);
            UiFactory.Label(nav, "XANADU / YONDER", 210, 34, 300, 58, 19, UiFactory.Muted, TextAnchor.MiddleCenter);
            UiFactory.NavigationButton(nav, UiIconKind.Book, ShowHelp);
            UiFactory.NavigationButton(nav, UiIconKind.Settings, OpenSettings);
            var heading = UiFactory.Band(root, "Sheep heading", 100, 84, 0);
            UiFactory.Label(heading, "旸了个旸", 56, 0, 430, 80, 56, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            DialogUi.ActionButton(heading, "切换模式", 520, 20, 144, 48, () => { if (AcceptsInput) ShowModes(); });
            var body = UiFactory.Rect(root, "Sheep play area", 0, 0, 720, 1320);
            UiFactory.Stretch(body); playArea = body.gameObject;
            var stats = UiFactory.Band(body, "Sheep progress", 184, 34, 0);
            levelText = UiFactory.Label(stats, "", 56, 0, 320, 34, 25, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            progress = UiFactory.Label(stats, "", 376, 0, 288, 34, 22, UiFactory.Muted, TextAnchor.MiddleRight);
            var tip = UiFactory.Band(body, "Sheep tip", 218, 28, 0);
            hint = UiFactory.Label(tip, "", 56, 0, 608, 28, 18, UiFactory.Muted);
            var stage = UiFactory.Panel(body, "Layered tile board", 32, 250, 656, 738, UiFactory.Hex("E9EEDB")).rectTransform;
            stage.anchorMin = new Vector2(0, 0); stage.anchorMax = new Vector2(1, 1);
            stage.offsetMin = new Vector2(32, 332); stage.offsetMax = new Vector2(-32, -250);
            var reserveBand = UiFactory.Band(body, "Sheep reserve", 996, 96, 1);
            var reserve = UiFactory.Rect(reserveBand, "Move-out reserve", 56, 0, 608, 96);
            var trayBand = UiFactory.Band(body, "Sheep tray", 1100, 100, 1);
            var tray = UiFactory.Panel(trayBand, "Seven-slot tray", 48, 0, 624, 100, UiFactory.Hex("E1E8CE")).rectTransform;
            board = new SheepBoardView(body, stage, tray, reserve, Pick);
            var tools = UiFactory.Band(body, "Sheep tools", 1208, 64, 1);
            removeButton = UiFactory.Button(tools, "移出", 56, 0, 192, 64, () => UseTool(SheepTool.RemoveThree));
            undoButton = UiFactory.Button(tools, "撤回", 264, 0, 192, 64, () => UseTool(SheepTool.Undo));
            shuffleButton = UiFactory.Button(tools, "洗牌", 472, 0, 192, 64, () => UseTool(SheepTool.Shuffle));
            removeLabel = removeButton.GetComponentInChildren<Text>();
            undoLabel = undoButton.GetComponentInChildren<Text>();
            shuffleLabel = shuffleButton.GetComponentInChildren<Text>();
            // Only the board is covered: reserve and tools remain available after a full tray.
            reviewResult = DialogUi.ActionButton(stage, "查看结算", 16, 14, 172, 64, () =>
            {
                reviewingResult = false;
                RenderResult();
            });
            reviewResult.gameObject.SetActive(false);
            var shade = UiFactory.Panel(stage, "Round result backdrop", 0, 0, 0, 0, DialogUi.Scrim, false);
            UiFactory.Stretch(shade.rectTransform);
            DialogOutsideTap.Bind(shade, () => { reviewingResult = true; RenderResult(); });
            resultPanel = shade.gameObject;
            var panel = DialogCorners.Panel(shade.transform, "Round result", 0, 0, 544, 390, UiFactory.Paper, DialogCorners.Surface);
            UiFactory.Center(panel.rectTransform); panel.raycastTarget = true;
            float textWidth = panel.rectTransform.rect.width - 2 * ReadingInset;
            resultTitle = UiFactory.Label(panel.transform, "", ReadingInset, 20, textWidth, 64, 34, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            resultMessage = UiFactory.Label(panel.transform, "", ReadingInset, 92, textWidth, 106, 22, UiFactory.Muted, TextAnchor.MiddleLeft);
            var actions = new DialogActionGroup(panel.transform, 32, 0, 480, 76, 12, columns: 3);
            resultPrimary = actions.Add("", ResultAction, true);
            resultPrimaryLabel = resultPrimary.GetComponentInChildren<Text>();
            actions.Add("重新开始", ConfirmRestart);
            actions.Add("返回大厅", returnLobby);
            resultPanel.GetComponent<DialogTypography>().FitContent(() =>
            {
                float title = Mathf.Ceil(resultTitle.preferredHeight);
                float body = Mathf.Ceil(resultMessage.preferredHeight);
                resultTitle.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, title);
                resultMessage.rectTransform.anchoredPosition = new Vector2(ReadingInset, -(20 + title + 12));
                resultMessage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, body);
                float end = actions.Layout(20 + title + 12 + body + 20);
                panel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, end + 24);
            });
        }
    }
}

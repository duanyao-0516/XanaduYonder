using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.Sheep;

namespace XanaduYonder.EditorTools
{
    public static partial class MiniGameUiChecks
    {
        private static DialogSheetLayout SheepSheet(RectTransform body)
        {
            var sheet = body.GetComponentInParent<DialogSheetLayout>();
            Require(sheet != null && sheet.Content == body, "Sheep menu uses the shared scrollable bottom sheet");
            return sheet;
        }

        private static void CaptureSheepModeState(RectTransform body, string name, string action)
        {
            var control = FindCaption(body, action);
            Require(control != null && control.isActiveAndEnabled, name + " exposes its real menu action " + action);
            SheepSheet(body).Reveal((RectTransform)control.transform);
            DialogScreenshotAudit.CaptureSection(body, name);
        }

        private static void CheckSheepMenuDismissal(Fixture f, SheepPage page, AppController shell)
        {
            var lobby = (Action)Delegate.CreateDelegate(typeof(Action), shell, typeof(AppController).GetMethod("ShowLobby", Private));
            Set(page, "returnLobby", lobby);
            page.Enter();
            var owner = Get<GameObject>(shell, "modal");
            var sheet = owner.GetComponentInChildren<DialogSheetLayout>();
            var gameTitle = page.GetComponentsInChildren<Text>().Single(label => label.text == "旸了个旸");
            Require(gameTitle.isActiveAndEnabled && !gameTitle.transform.IsChildOf(owner.transform) &&
                !Get<GameObject>(page, "playArea").activeSelf, "A first entry shows the real game heading behind its mode sheet before a deal exists");
            f.Capture("sheep-mode-sheet");
            var originalHeight = f.Root.rect.height;
            try
            {
                f.Root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 400);
                Canvas.ForceUpdateCanvases();
                var scroll = sheet.GetComponentInChildren<ScrollRect>();
                Require(scroll != null && scroll.enabled, "Sheep mode rows scroll together on a short viewport");
                scroll.verticalNormalizedPosition = 0;
                var lastAction = (RectTransform)FindCaption(sheet.Content, "返回大厅").transform;
                float actionBottom = scroll.viewport.InverseTransformPoint(lastAction.TransformPoint(lastAction.rect.min)).y;
                Require(actionBottom >= scroll.viewport.rect.yMin - 1, "The last action remains visible at the end of the scroll area");
            }
            finally
            {
                f.Root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, originalHeight);
                Canvas.ForceUpdateCanvases();
            }
            f.Click(SheepText(sheet.Content, "旸了个旸 · 选择模式").rectTransform);
            Require(!sheet.IsDismissing, "Tapping the nonselectable sheet heading leaves its menu open");
            DialogScreenshotAudit.TapBackdrop(owner.transform, "入场选择保持打开，未发牌", () =>
                Get<GameObject>(shell, "modal") == owner && !sheet.IsDismissing && !Get<GameObject>(page, "playArea").activeSelf);
            f.Click((RectTransform)FindCaption(sheet.Content, "玩法设置").transform);
            DialogScreenshotAudit.TapBackdrop(owner.transform, "入场展开设置保持打开，未发牌", () =>
                Get<GameObject>(shell, "modal") == owner && !sheet.IsDismissing &&
                sheet.Content.GetComponentsInChildren<Text>().Any(label => label.text == "第二关难度") &&
                !Get<GameObject>(page, "playArea").activeSelf);
            Invoke(shell, "HandleBack");
            Require(!sheet.IsDismissing, "A single system back cannot exit the game");
            Invoke(shell, "HandleBack");
            Require(sheet.IsDismissing && owner.activeSelf, "Confirmed system back animates before leaving the game");
            // This isolated shell has no lobby view. Check the actual callback count on a second presentation.
            Invoke(shell, "CloseModal");
            Invoke(shell, "ResetBackExitConfirmation");
            int returns = 0;
            Set(page, "returnLobby", (Action)(() => { returns++; Invoke(shell, "CloseModal"); }));
            Invoke(page, "ShowModes");
            owner = Get<GameObject>(shell, "modal");
            sheet = owner.GetComponentInChildren<DialogSheetLayout>();
            DialogScreenshotAudit.TapBackdrop(owner.transform, "返回大厅且未开启任何牌局", () =>
                returns == 1 && Get<GameObject>(shell, "modal") == null && !Get<GameObject>(page, "playArea").activeSelf);
            returns = 0;
            Invoke(page, "ShowModes");
            owner = Get<GameObject>(shell, "modal");
            sheet = owner.GetComponentInChildren<DialogSheetLayout>();
            var outside = UiFactory.Rect(owner.transform, "Shade touch position", 24, 24, 2, 2);
            f.Click(outside);
            Require(sheet.IsDismissing && returns == 0, "One shade touch starts the exit while the game is still covered");
            f.Click(outside);
            f.Click((RectTransform)FindCaption(sheet.Content, "无尽模式").transform);
            sheet.AdvanceMotion(1f);
            Require(returns == 1 && Get<GameObject>(shell, "modal") == null,
                "A second touch during dismissal cannot start a game or invoke lobby twice");

            Invoke(page, "ShowModes");
            owner = Get<GameObject>(shell, "modal");
            sheet = owner.GetComponentInChildren<DialogSheetLayout>();
            var description = SheepText(sheet.Content, "四档难度");
            f.Click(description.rectTransform);
            Require(!sheet.IsDismissing && Get<GameObject>(shell, "modal") == owner &&
                owner.GetComponentsInChildren<DialogSheetLayout>().Length == 1 &&
                owner.GetComponentsInChildren<Text>().Any(label => label.text == "选择第二关难度"),
                "The whole challenge row expands its difficulty choices inside the same sheet");
            var footer = (RectTransform)FindCaption(sheet.Content, "返回大厅").transform;
            sheet.Reveal(footer);
            f.Click(footer);
            Require(sheet.IsDismissing && returns == 1, "The lobby action waits for the menu to leave");
            Invoke(shell, "HandleBack");
            sheet.AdvanceMotion(1f);
            Require(returns == 2 && Get<GameObject>(shell, "modal") == null, "A second back cannot fire the pending lobby action again");
            Invoke(shell, "CloseModal");
        }

        private static void CheckSheepMenuColumn(RectTransform panel, string warmup)
        {
            SheepSheet(panel);
            var title = SheepText(panel, "旸了个旸 · 选择模式");
            foreach (string name in new[] { "第二关挑战", "无尽模式", warmup, "玩法设置" })
            {
                var row = FindCaption(panel, name);
                var labels = row.GetComponentsInChildren<Text>();
                int count = name == "第二关挑战" || name == "无尽模式" ? 2 : 1;
                Require(labels.Length == count, name + " puts both the title and any description in the same touch row");
                foreach (var label in labels) CheckSheepLeft(panel, title, label);
                if (labels.Length == 2)
                {
                    var main = labels[0].rectTransform;
                    var note = labels[1].rectTransform;
                    Require(main.TransformPoint(main.rect.min).y >= note.TransformPoint(note.rect.max).y - 1,
                        name + " gives its description its own line below its label");
                }
            }
            Require(FindCaption(panel, "返回大厅").GetComponentInChildren<Text>().alignment == TextAnchor.MiddleCenter,
                "The single footer action remains centered in its button");
        }

        private static void CheckSheepSettingsColumn(RectTransform panel, string heading = "旸了个旸 · 设置")
        {
            var title = SheepText(panel, heading);
            foreach (string caption in new[] { "第二关难度", "留意叠层", "新局道具次数", "每种道具", "移出", "撤回", "洗牌", "声音与触感", "玩法设置" })
                CheckSheepLeft(panel, title, SheepText(panel, caption));
        }

        private static void CheckSheepChallengeColumn(RectTransform panel)
        {
            var title = SheepText(panel, "选择第二关难度");
            CheckSheepLeft(panel, title, SheepText(panel, "留意叠层"));
            var normal = FindCaption(panel, "正常").GetComponentInChildren<Text>();
            Require(normal.alignment == TextAnchor.MiddleCenter, "Each peer choice stays centered in its equal-width cell");
        }

        private static void CheckSheepReadingColumn(RectTransform panel, string title, string body)
        {
            CheckSheepLeft(panel, SheepText(panel, title), SheepText(panel, body));
        }

        private static void CheckSheepRulesLayout(RectTransform panel)
        {
            var body = SheepText(panel, "只取未被盖住的牌");
            Canvas.ForceUpdateCanvases();
            var reader = body.GetComponentInParent<DialogReadingArea>();
            var shortcut = panel.GetComponentInChildren<DialogReadingHeader>().transform.Find("关闭玩法说明");
            Require(!reader.CanScroll && !panel.GetComponentInParent<DialogSheetLayout>().CanScroll && !shortcut.gameObject.activeSelf,
                "All eight sheep rules fit the available portrait space before offering a scrolling shortcut.");
            CheckSheepLeft(panel, SheepText(panel, "旸了个旸 · 玩法"), body);
            var viewport = (RectTransform)body.transform.parent;
            var button = (RectTransform)FindCaption(panel, "知道了").transform;
            float gap = panel.InverseTransformPoint(viewport.TransformPoint(viewport.rect.min)).y -
                        panel.InverseTransformPoint(button.TransformPoint(button.rect.max)).y;
            Require(gap >= 16 && gap <= 28, "Sheep rules place the close action immediately below the reading area");
            float textHeight = Mathf.Ceil(body.preferredHeight);
            Require(viewport.rect.height <= textHeight + 1, "Sheep rules shrink the card to fit its text");
            Require(viewport.rect.height >= textHeight - 1 || viewport.GetComponent<ScrollRect>()?.enabled == true,
                "Sheep rules scroll when the full text cannot fit above the close action");
        }

        private static void CheckSheepResultColumn(SheepPage page)
        {
            var title = Get<Text>(page, "resultTitle");
            CheckSheepLeft((RectTransform)title.transform.parent, title, Get<Text>(page, "resultMessage"));
        }

        private static Text SheepText(RectTransform panel, string start) =>
            panel.GetComponentsInChildren<Text>().First(label => label.text.StartsWith(start, StringComparison.Ordinal));

        private static void CheckSheepLeft(RectTransform panel, Text heading, Text label)
        {
            Canvas.ForceUpdateCanvases();
            bool Left(Text item) => item.alignment == TextAnchor.MiddleLeft || item.alignment == TextAnchor.UpperLeft ||
                                    item.alignment == TextAnchor.LowerLeft;
            float LeadingEdge(Text item)
            {
                var rect = item.rectTransform;
                return panel.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).x;
            }
            Require(Left(heading) && Left(label) && Mathf.Abs(LeadingEdge(heading) - LeadingEdge(label)) <= 1.5f,
                "Sheep dialog labels must share a left edge: " + heading.text + " / " + label.text);
        }
    }
}

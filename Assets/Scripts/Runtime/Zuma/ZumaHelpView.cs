using System;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime.Zuma
{
    // All three chapters share one sheet and its scrolling viewport.
    internal sealed class ZumaHelpView
    {
        private readonly RectTransform panel;
        private readonly string[] titles = { "基本玩法", "英文对照", "难度说明" };
        private readonly int fixedChildren;
        private readonly float chapterTop;

        public ZumaHelpView(Image overlay, Action close)
        {
            panel = DialogSheetLayout.Create(overlay, "Zuma help sheet", 990, 500, close, wide: true);
            var rows = new DialogSheetSections(panel, 26, 52, 72, 10);
            UiFactory.Label(panel, "Zuma · 玩法说明", rows.Inset, rows.Reserve(62), rows.Width, 62, 34,
                UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            DialogReadingHeader.Attach(panel);
            DialogChoices.Create(panel, "说明章节", rows.Inset, rows.Reserve(72), rows.Width, 72, titles, 0, ShowTab);
            fixedChildren = panel.childCount;
            chapterTop = rows.Top;
            ShowTab(0);
        }

        private void ShowTab(int index)
        {
            for (int i = panel.childCount - 1; i >= fixedChildren; i--)
            {
                var previous = panel.GetChild(i);
                previous.gameObject.SetActive(false);
                previous.SetParent(null, false);
                UnityEngine.Object.Destroy(previous.gameObject);
            }
            var rows = new DialogSheetSections(panel, chapterTop, 52, 72, 10);
            if (index == 0)
            {
                foreach (var section in ZumaHelpContent.Sections)
                {
                    rows.Heading(section.Title);
                    rows.Body(section.Body);
                }
            }
            else if (index == 1)
            {
                foreach (var term in ZumaHelpContent.Terms)
                {
                    rows.Heading(term.English + " · " + term.Chinese);
                    rows.Body(term.Function);
                }
            }
            else
            {
                rows.Body("18 张地图、4 档难度都可以直接选择，共 72 种组合。颜色数量、生成速度和终点附近的缓速共同影响难度，不能只比较速度。");
                foreach (var difficulty in ZumaHelpContent.Difficulties)
                {
                    rows.Heading(difficulty.English + " · " + difficulty.Chinese);
                    rows.Body(difficulty.Parameters);
                    rows.Body(difficulty.Description);
                }
            }
            rows.ActionGroup(1).Add("关闭", () => panel.GetComponentInParent<DialogOutsideTap>().Dismiss(), true);
            rows.Finish();
            panel.GetComponentInParent<DialogSheetLayout>().NormalizedPosition = 1;
        }
    }
}

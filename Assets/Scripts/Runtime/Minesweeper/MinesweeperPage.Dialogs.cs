using System;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime.Minesweeper
{
    internal sealed partial class MinesweeperPage
    {
        private RectTransform ShowDialog(string title,string message,string primary,Action primaryAction,string secondary=null,Action secondaryAction=null,string tertiary=null,Action tertiaryAction=null,float height=660,bool reading=false, bool illustrated=false, bool decision=false)
        {
            CancelInput(); ExitOverview(); CloseDialog(); feedback.Stop();
            if(!choosing) session?.SetBlocked(true);
            Save(); Refresh();
            var overlay = DialogUi.ModalOverlay(root, "Minesweeper dialog overlay");
            DialogOutsideTap.Bind(overlay, () => dismissDialog?.Invoke());
            dialog = overlay.gameObject;
            var panel=DialogCorners.Panel(overlay.transform,"Minesweeper dialog",0,0,596,height, DialogUi.Surface, DialogCorners.Surface); UiFactory.Center(panel.rectTransform); panel.raycastTarget=true;
            if (!decision) DialogSheetLayout.Present(panel.rectTransform);
            UiFactory.Label(panel.transform,title,32,28,532,70,33,UiFactory.Ink,TextAnchor.MiddleLeft,FontStyle.Bold);
            float actions=tertiary!=null?260:secondary!=null?172:90;
            var body = reading ? DialogUi.ScrollText(panel.transform, message, 32, 116, 532, height - actions - 140, 24) :
                UiFactory.Label(panel.transform, message, 32, 116, 532, height - actions - 140, 24, UiFactory.Muted, TextAnchor.MiddleLeft);
            body.name="Dialog message";
            if (reading) DialogReadingHeader.Attach(panel.rectTransform, body);
            body.supportRichText=false;
            float top=height-actions-12;
            var buttons = new DialogActionGroup(panel.transform, 32, top, 532, 74, 12);
            buttons.Add(primary,()=>{CloseDialog();primaryAction();Refresh();},true);
            if(secondary!=null) buttons.Add(secondary,()=>{CloseDialog();secondaryAction?.Invoke();Refresh();});
            if(tertiary!=null) buttons.Add(tertiary,()=>{CloseDialog();tertiaryAction?.Invoke();Refresh();});
            if (reading) body.GetComponentInParent<DialogReadingArea>().FitCard(buttons, 24, 28);
            else if (!illustrated) DialogCompactTextLayout.Fit(panel.rectTransform, new[] { body }, buttons);
            dismissDialog=()=>{ CloseDialog(); secondaryAction?.Invoke(); Refresh(); };
            return panel.rectTransform;
        }
        private void CloseDialog()
        {
            if(dialog!=null) { DialogSheetLayout.Release(dialog); dialog=null; }
            dismissDialog=null; session?.SetBlocked(false);
        }
        private void ShowTutorial()
        {
            void Finish() { profile.TutorialSeen = true; Save(); }
            const string tips = "数字表示周围八格的雷数，首次点击安全。\n轻点翻开，长按 0.4 秒插旗。\n连续标记时，可切换到「插旗」模式。\n单指拖动，双指缩放和平移。\n中高级可全屏，总览只供观察和定位，计时照常。";
            var panel = ShowDialog("从数字开始", tips, "知道了", Finish, height: 550, illustrated: true);
            DialogReadingHeader.Attach(panel, panel.Find("Dialog message").GetComponent<Text>());
            dismissDialog = () => { CloseDialog(); Finish(); Refresh(); };
            var diagram = UiFactory.Rect(panel, "Tutorial diagram", 226, 108, 144, 144);
            var message = panel.Find("Dialog message").GetComponent<Text>();
            message.alignment = TextAnchor.UpperLeft;
            message.rectTransform.anchoredPosition = new Vector2(32, -276);
            float textHeight = Mathf.Ceil(message.preferredHeight);
            message.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
            var action = panel.GetComponentInChildren<Button>().GetComponent<RectTransform>();
            float actionTop = 276 + textHeight + 24;
            action.anchoredPosition = new Vector2(32, -actionTop);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, actionTop + action.rect.height + 28);
            for(int i=0;i<9;i++)
            {
                var tile=UiFactory.Panel(diagram,"Tutorial cell "+i,i%3*48,i/3*48,44,44,UiFactory.Hex("E7EDE4"));
                if(i!=4) UiFactory.Label(tile.transform,"1",0,0,44,44,28,UiFactory.Accent,TextAnchor.MiddleCenter);
                else
                {
                    var flag=UiFactory.Rect(tile.transform,"Example flag",7,7,30,30).gameObject.AddComponent<MinesweeperIconGraphic>();
                    flag.Kind=MinesweeperIconKind.Flag; flag.color=UiFactory.Hex("B34842"); flag.ContrastFlagPole=true; flag.raycastTarget=false;
                }
            }
        }
        private void ShowRules()
        {
            ShowDialog("扫雷玩法", "翻开所有安全格即获胜，触雷立即结束。\n数字 1～8 表示周围八格的地雷总数。\n空白区域会自动展开，旗帜阻挡展开。\n\n翻开模式：点击翻格，长按 0.4 秒即插旗。\n插旗模式：点击插旗或拔旗。\n已开数字周围旗数匹配时，点击快速展开。\n旗插错也可能触雷；剩余标记允许为负。\n\n单指拖动，双指同时缩放和平移。\n缩放 50%～200%，点击倍率恢复 100%。\n总览只观察与定位，进行中仍继续计时。\n中高级可全屏 / 总览，初级禁用这两项。\n\n暂停会遮盘停时，返回进行局需明确继续。\n三档独立存档；放弃不计败，不提供悔棋。\n首格及周围一圈安全，不保证全盘无猜。\n\n触感开启时，插旗、拔旗、胜负结算会短震。\n声音与触感说明见大厅设置。", "知道了",()=>{},null,null,null,null,1100,reading:true);
        }
    }
}

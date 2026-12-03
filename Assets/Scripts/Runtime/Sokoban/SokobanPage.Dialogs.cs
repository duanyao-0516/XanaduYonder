using System;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime.Sokoban
{
    internal sealed partial class SokobanPage
    {
        private RectTransform pickerBody;

        private Action resizeReadingCard;

        private void CloseDialog()
        {
            resizeReadingCard=null;
            if(dialog!=null) { DialogSheetLayout.Release(dialog); dialog=null; }
            choosing=false; pickerBody=null; dismissDialog=null; if(!settingsBlocked) session?.SetBlocked(false);
        }
        private float ReadingCardScale()
        {
            return root.rect.width > root.rect.height ? Mathf.Min(Scale, root.rect.height / 220f) : Scale;
        }
        private void ShowDialog(string title,string message,string primary,Action primaryAction,string secondary=null,Action secondaryAction=null,float height=325,string tertiary=null,Action tertiaryAction=null, bool decision=false, bool rules=false)
        {
            CancelInput(); CloseDialog(); feedback.Stop(); session.SetBlocked(true); Save();
            var overlay = DialogUi.ModalOverlay(root, "Sokoban dialog overlay");
            DialogOutsideTap.Bind(overlay, () => dismissDialog?.Invoke());
            dialog = overlay.gameObject;
            float s = ReadingCardScale();
            int count = 1 + (secondary == null ? 0 : 1) + (tertiary == null ? 0 : 1);
            var surface = Shape(overlay.transform,"Sokoban dialog",0,0,360*s,height*s,DialogCorners.Surface * .5f * s,DialogUi.Surface);
            surface.BorderWidth=s; surface.BorderColor=UiFactory.Hex("D4D8C9"); surface.raycastTarget=true;
            var panel = surface.rectTransform;
            UiFactory.Center(panel);
            var heading = UiFactory.Label(panel, title, 29*s, 0, 302*s, 31*s, Mathf.RoundToInt(22*s),
                UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            heading.name="Sokoban dialog title";
            Button close = null;
            if (!rules)
            {
                close = ActionButton(panel,"Close dialog",0,9*s,44*s,44*s,()=>dismissDialog?.Invoke(),0,true);
                UiFactory.Label(close.transform,"×",0,0,44*s,44*s,Mathf.RoundToInt(25*s),UiFactory.Ink,TextAnchor.MiddleCenter);
            }
            int fontSize = Mathf.RoundToInt(13*s);
            var body = DialogUi.ScrollText(panel, message, 29*s, 0, 302*s, height*s, fontSize);
            body.fontSize = fontSize;
            var reader = body.GetComponentInParent<DialogReadingArea>();
            var viewportRect = (RectTransform)reader.transform;
            var actions = new DialogActionGroup(panel, 29*s, 0, 302*s, 44*s, 8*s, fontSize: fontSize, unitScale: .5f*s);
            void AddAction(string name, string caption, Action action, bool main = false)
            {
                var button = actions.Add(caption, () => { CloseDialog(); action?.Invoke(); Refresh(); }, main);
                button.name = name;
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = label.resizeTextMaxSize = fontSize;
                label.resizeTextMinSize = Mathf.Max(1, Mathf.RoundToInt(fontSize*.8f));
            }
            AddAction("Dialog primary", primary, primaryAction, true);
            if (secondary != null) AddAction("Dialog secondary", secondary, secondaryAction);
            if (tertiary != null) AddAction("Dialog inspection", tertiary, tertiaryAction);

            void Resize()
            {
                float bookmark = reader.ReadingPosition;
                bool landscape = root.rect.width > root.rect.height;
                float factor = ReadingCardScale()/s;
                float width = Mathf.Min((landscape ? 480 : 360)*s, root.rect.width/factor-32*s);
                float limit = Mathf.Min(height*s, root.rect.height/factor-(landscape ? 24 : 64)*s);
                float inner = width-58*s;
                if (decision) panel.localScale = Vector3.one*factor;
                else
                {
                    var available = DialogSheetLayout.ContentBounds(root.rect, root.rect, width, height*s, wide: true);
                    limit = Mathf.Min(height*s, available.height * width / available.width);
                }
                panel.sizeDelta = new Vector2(width, limit);
                heading.rectTransform.anchoredPosition = new Vector2(29*s,-(landscape ? 14 : 37)*s);
                heading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, inner);
                if (close != null) ((RectTransform)close.transform).anchoredPosition = new Vector2(width-54*s,-9*s);
                viewportRect.anchoredPosition = new Vector2(29*s,-(landscape ? 58 : 88)*s);
                viewportRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, inner);
                body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, inner);
                actions.Reflow(29*s, 0, inner, 44*s, 8*s, columnCount: landscape ? count : 1);
                reader.FitCard(actions, 12*s, 14*s, limit, bookmark);
            }
            resizeReadingCard = Resize;
            Resize();
            if (!decision) DialogSheetLayout.Present(panel, wide: true);
            dismissDialog=()=>{ CloseDialog(); secondaryAction?.Invoke(); Refresh(); };
            if (rules) DialogReadingHeader.Attach(panel, body, heading);
        }
        internal void ShowRules()
        {
            ShowDialog("推箱子玩法","用方向盘、方向键或 WASD 移动。把全部木箱推到绿色标记上即可过关。一次只能推一个箱子，不能拉。\n\n棋盘始终完整显示，自动适配可用空间。卡住时，可以连续撤回，或重新开始这一关。\n\n关卡入口可以按章节挑选，也可以直接继续上次的搬运。游戏中点击关卡名可快速切换。\n\n走动计一步；推动同时计一步和一次推动。只保留一场进行中的尝试，切关前会确认。", "知道了",()=>{},null,null,440,rules:true);
        }
        internal void ConfirmRestart()
        {
            if(!hasStarted||session==null||dialog!=null) return;
            ShowDialog("重新开始这一关？","本次尝试的步数与撤回记录将清空。\n已完成关卡与个人最佳纪录会保留。","重新开始",Restart,"继续游戏",()=>{},275,decision:true);
        }
        internal void ShowLevels()
        {
            pickerChapter=session.Game.Level.Chapter; BuildLevelPicker();
        }
        private void BuildLevelPicker()
        {
            if (pickerBody == null)
            {
                CancelInput(); CloseDialog(); feedback.Stop(); session.SetBlocked(true); Save();
                var overlay = DialogUi.ModalOverlay(root, "Sokoban dialog overlay");
                dialog = overlay.gameObject;
                void Cancel() { CloseDialog(); Refresh(); }
                pickerBody = DialogSheetLayout.Create(overlay, "Sokoban level sheet", root.rect.width, 600, Cancel);
                dismissDialog = DialogSheetLayout.AfterClose(pickerBody, Cancel);
                choosing = true;
            }
            var panel = pickerBody;
            var sheet = panel.GetComponentInParent<DialogSheetLayout>();
            float s = panel.rect.width / 388;
            var rows = new DialogSheetSections(panel, 48*s, 20*s, gap: 6*s);
            float inner = rows.Width;
            var levels = ChapterLevels(pickerChapter);
            bool tutorial = pickerChapter == "tutorial";
            var tabs = panel.Find("Sokoban picker chapters") as RectTransform;
            float tabsTop = rows.Reserve(44*s);
            if (tabs == null)
            {
                UiFactory.Label(panel, "选择关卡", rows.Inset, 9*s, inner, 34*s, Mathf.RoundToInt(16*s),
                    UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                tabs = ScrollViewport(panel, "Sokoban picker chapters", rows.Inset, tabsTop, inner, 44*s);
            }
            BuildChapterTabs(tabs, pickerChapter, true);
            var oldList = panel.Find("Sokoban level list");
            if (oldList != null)
            {
                oldList.gameObject.SetActive(false);
                oldList.SetParent(null, false);
                Destroy(oldList.gameObject);
            }
            var content = UiFactory.Rect(panel, "Sokoban level list", rows.Inset, rows.Top, inner, 1);
            float y = 0;
            if(tutorial)
            {
                foreach(var level in levels)
                {
                    string id=level.LevelId; var record=profile.GetRecord(id); bool active=IsActive(id);
                    bool detail=record!=null||active; float rowHeight=(detail?51.5f:44)*s;
                    var row=ActionButton(content,"Level "+id,0,y,inner,rowHeight,()=>RequestLevel(id),9*s);
                    DescribeLevel(row, id);
                    if(active) { var shape=row.GetComponent<SokobanGraphic>(); shape.BorderWidth=s; shape.BorderColor=UiFactory.Hex("9AB08F"); }
                    float textWidth=inner-(record==null?20:76)*s;
                    var caption=Label(row.transform,DisplayLevelLabel(id),10*s,detail?8*s:0,textWidth,detail?17*s:rowHeight,12,UiFactory.Ink); Ellipsize(caption);
                    if(detail)
                    {
                        string subtitle=record!=null?"纪录 "+record.BestMoves.Moves+" 步 · "+record.BestMoves.Pushes+" 次推动":"当前关 · "+session.Game.Moves+" 步 · "+session.Game.GoalsFilled+"/"+session.Game.Level.BoxCount+" 归位";
                        var line=Label(row.transform,subtitle,10*s,30*s,textWidth,14*s,10,UiFactory.Hex("75816F")); Ellipsize(line);
                    }
                    if(record!=null) Label(row.transform,"✓ 已完成",inner-66*s,0,56*s,rowHeight,10,UiFactory.Hex("52764B"),TextAnchor.MiddleRight);
                    y+=rowHeight+6*s;
                }
            }
            else
            {
                float gap=8*s,w=(inner-4*gap)/5;
                for(int i=0;i<levels.Count;i++) LevelButton(content,"Level "+levels[i].LevelId,levels[i],i%5*(w+gap),i/5*(44*s+gap),w,44*s,false);
                int count = (levels.Count + 4) / 5;
                y = count*44*s + Mathf.Max(0,count-1)*gap;
            }
            float footerTop = y + 8*s;
            Shape(content, "Picker footer divider", 0, footerTop, inner, s, 0, UiFactory.Hex("DDE3D5"));
            var entry = DialogUi.ActionButton(content, "查看关卡入口", 0, footerTop + 7*s, inner, 44*s,
                DialogSheetLayout.AfterClose(panel, ShowEntry), false, Mathf.RoundToInt(13*s));
            entry.name = "Return to entry";
            Label(content, CompletedCount+" / "+catalog.Count+" 已完成", 0,footerTop+55*s,inner,20*s,11,UiFactory.Muted);
            content.sizeDelta = new Vector2(inner, footerTop+75*s);
            rows.Reserve(content.rect.height);
            rows.Finish(16*s);
            sheet.NormalizedPosition = 1;
        }
        private void RequestLevel(string id)
        {
            if (pickerBody != null)
            {
                DialogSheetLayout.AfterClose(pickerBody, () => { CloseDialog(); RequestLevel(id); })();
                return;
            }
            if(hasStarted&&id==session.Game.Level.LevelId&&!session.Game.Won) { StartLevel(id); return; }
            if(hasStarted&&session.Game.Moves>0&&!session.Game.Won&&id!=session.Game.Level.LevelId)
            {
                bool fromEntry=isEntry; string chapter=pickerChapter;
                ShowDialog("切换关卡？","只保留一场进行中的尝试。\n切换后，当前关的步数和撤回记录将丢弃；已完成关卡和个人最佳仍会保留。","切换关卡",()=>StartLevel(id,true),"取消",()=>{ if(!fromEntry) { pickerChapter=chapter??session.Game.Level.Chapter; BuildLevelPicker(); } },315,decision:true);
            }
            else StartLevel(id,true);
        }
        internal void CheckEndState()
        {
            if(!visible||isEntry||!hasStarted||!foreground||settingsBlocked||session==null||!session.Game.Won||resultDismissed||dialog!=null||board.Animating||!acceptsInput()) return;
            var ended=session;var results=ResultPresentation.For(this,root);
            if(!results.Gate(ended,()=>visible&&!isEntry&&hasStarted&&foreground&&!settingsBlocked&&session==ended&&session.Game.Won&&dialog==null&&!board.Animating&&acceptsInput(),
                ()=>{resultDismissed=false;CheckEndState();}))return;
            resultDismissed=true; queued=null; Save();
            string id=session.Game.Level.LevelId; int index=CatalogIndex(id);
            string message=DisplayLevelLabel(id)+"\n"+session.Game.Moves+" 步 · "+session.Game.Pushes+" 次推动\n已完成 "+CompletedCount+" / "+catalog.Count+" 关"+(session.IsNewBest?"\n刷新了个人最佳纪录":"");
            if(index+1<catalog.Count)
                ShowDialog("全部归位",message,"下一关",()=>StartLevel(catalog.At(index+1).LevelId,true),"重玩本关",()=>StartLevel(id,true),377,"查看最终局面",()=>results.Inspect(()=>{CloseDialog();Refresh();}));
            else ShowDialog("全部归位",message,"返回关卡入口",ShowEntry,"重玩本关",()=>StartLevel(id,true),377,"查看最终局面",()=>results.Inspect(()=>{CloseDialog();Refresh();}));
            dismissDialog=()=>results.Inspect(()=>{CloseDialog();Refresh();});
        }
    }
}

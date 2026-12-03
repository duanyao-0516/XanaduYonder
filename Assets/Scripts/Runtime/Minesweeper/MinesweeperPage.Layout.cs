using System;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Minesweeper;

namespace XanaduYonder.Runtime.Minesweeper
{
    internal sealed partial class MinesweeperPage
    {
        private static readonly GameContentColumn ContentColumn = new GameContentColumn(UiFactory.DesignWidth, 36);
        private GameObject normalChrome, focusChrome, pauseCover;
        private RectTransform toolbar, zoomGroup, hintBand, statusBand, reviewSlot, focusReviewSlot;
        private Text reviewBrand;
        private readonly RectTransform[] zoomDividers=new RectTransform[2];
        private Text remaining,focusRemaining,difficulty,timer,focusTimer,hint,compactStatus,pauseText,overviewNote,zoomLabel,overviewLabel;
        private Button revealButton,flagButton,zoomOut,zoomValue,zoomIn,overviewButton,enterFullscreen,exitFullscreen,pauseButton,focusPause,resumeButton;
        private readonly Text[] selectionRecords=new Text[3], selectionStates=new Text[3];
        private readonly Button[] starts=new Button[3], newGames=new Button[3], views=new Button[3], difficulties=new Button[3];
        private void BuildGame()
        {
            var page=UiFactory.Rect(root,"Minesweeper game",0,0,720,1320); UiFactory.Stretch(page); gameRoot=page.gameObject;
            var normal=UiFactory.Rect(page,"Normal chrome",0,0,720,350); normalChrome=normal.gameObject;
            normal.anchorMin=normal.anchorMax=new Vector2(.5f,1); normal.pivot=new Vector2(.5f,1); normal.anchoredPosition=Vector2.zero;
            var nav=UiFactory.Band(normal,"Navigation",0,92,0);
            var slots = ContentColumn.Navigation();
            UiFactory.NavigationButton(nav, UiIconKind.Back, ReturnToSelection, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Restart, ConfirmRestart, slots);
            reviewBrand = UiFactory.Label(nav,"XANADU / YONDER",210,34,300,58,19,UiFactory.Muted,TextAnchor.MiddleCenter);
            reviewSlot = UiFactory.Rect(nav, "Result review slot", 244, 34, 232, 58);
            UiFactory.NavigationButton(nav, UiIconKind.Book, ShowRules, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Settings, Settings, slots);
            // These exact heading tokens and geometry are shared with the existing Sudoku page.
            var heading=UiFactory.Band(normal,"Heading",108,70,0);
            var title=UiFactory.Label(heading,"扫雷",ContentColumn.Inset,0,200,70,49,UiFactory.Ink,TextAnchor.MiddleLeft,FontStyle.Bold); title.name="Minesweeper title";
            UiFactory.Label(heading,"数字之间，步步为营。",240,10,444,58,25,UiFactory.Muted,TextAnchor.MiddleRight);
            var stats=UiFactory.Band(normal,"Progress",194,74,0);
            UiFactory.Label(stats,"剩余标记",36,0,210,30,20,UiFactory.Muted);
            remaining=UiFactory.Label(stats,"",36,30,210,44,30,UiFactory.Ink); remaining.name="Minesweeper remaining";
            difficulty=UiFactory.Label(stats,"",235,0,230,74,22,UiFactory.Accent,TextAnchor.MiddleCenter);
            timer=UiFactory.Label(stats,"00:00",470,10,125,58,26,UiFactory.Ink,TextAnchor.MiddleRight); timer.name="Minesweeper timer";
            Fit(timer,18,26);
            pauseButton=CompactPauseButton(stats,"Pause",600,0,Pause);
            var focus=UiFactory.Rect(page,"Focus chrome",0,0,720,118); focusChrome=focus.gameObject;
            focus.anchorMin=focus.anchorMax=new Vector2(.5f,1); focus.pivot=new Vector2(.5f,1); focus.anchoredPosition=Vector2.zero;
            focusRemaining=UiFactory.Label(focus,"",36,22,280,66,29,UiFactory.Ink);
            focusReviewSlot = UiFactory.Rect(focus, "Result review slot", 36, 22, 280, 66);
            focusTimer=UiFactory.Label(focus,"00:00",384,22,194,66,29,UiFactory.Ink,TextAnchor.MiddleRight); Fit(focusTimer,20,29);
            focusPause=CompactPauseButton(focus,"Focus pause",600,18,Pause);
            var background=UiFactory.Panel(page,"Minesweeper viewport",ContentColumn.Inset,350,ContentColumn.Width,762,UiFactory.Hex("F0F3EC"));
            background.raycastTarget=true; surface=background.rectTransform; surface.gameObject.AddComponent<RectMask2D>();
            board=new MinesweeperBoardView(surface); pointer=surface.gameObject.AddComponent<MinesweeperPointer>();
            overviewNote=UiFactory.Label(surface,"总览 · 点选区域返回局部",10,12,628,38,21,UiFactory.Accent,TextAnchor.MiddleCenter);
            overviewNote.gameObject.SetActive(false);
            var cover=UiFactory.Panel(surface,"Pause cover",0,0,648,762,UiFactory.Paper,false); UiFactory.Stretch(cover.rectTransform);
            pauseCover=cover.gameObject;
            DialogOutsideTap.Bind(cover, () =>
            {
                if (visible && !choosing && dialog == null && acceptsInput() && session != null &&
                    session.Paused && !session.Blocked && session.Foreground) ReturnToSelection();
            });
            var pauseContent=UiFactory.Rect(cover.transform,"Pause content",0,0,480,220); UiFactory.Center(pauseContent);
            DialogOutsideTap.Protect(pauseContent);
            pauseText=UiFactory.Label(pauseContent,"已暂停",0,0,480,70,38,UiFactory.Ink,TextAnchor.MiddleCenter,FontStyle.Bold);
            UiFactory.Label(pauseContent,"盘面已遮挡，放心休息一下。",0,76,480,46,23,UiFactory.Muted,TextAnchor.MiddleCenter);
            resumeButton=DialogUi.ActionButton(pauseContent,"继续游戏",90,142,300,76,Resume,true); resumeButton.name="Resume";
            toolbar=UiFactory.Rect(page,"Minesweeper toolbar",36,1134,648,82);
            enterFullscreen=LocalButton(toolbar,"Enter fullscreen",MinesweeperIconKind.Expand,"全屏",0,0,88,88,ToggleFullscreen);
            exitFullscreen=LocalButton(toolbar,"Exit fullscreen",MinesweeperIconKind.Collapse,"退出",0,0,88,88,ToggleFullscreen);
            revealButton=LocalButton(toolbar,"Reveal mode",MinesweeperIconKind.Reveal,"翻开",0,0,128,82,()=>SetMode(MinesweeperInputMode.Reveal));
            flagButton=LocalButton(toolbar,"Flag mode",MinesweeperIconKind.Flag,"插旗",128,0,128,82,()=>SetMode(MinesweeperInputMode.Flag));
            zoomGroup=UiFactory.Panel(toolbar,"Zoom group",288,0,264,88,UiFactory.Hex("E7EDE4")).rectTransform;
            zoomGroup.gameObject.AddComponent<Mask>();
            zoomOut=LocalButton(zoomGroup,"Zoom out",MinesweeperIconKind.Minus,null,0,0,88,88,()=>Zoom(-1));
            zoomValue=UiFactory.Button(zoomGroup,"100%",88,0,88,88,ResetZoom); zoomValue.name="Zoom value";
            zoomLabel=zoomValue.GetComponentInChildren<Text>(); zoomLabel.fontSize=21;
            zoomIn=LocalButton(zoomGroup,"Zoom in",MinesweeperIconKind.Plus,null,176,0,88,88,()=>Zoom(1));
            foreach(var segment in new[]{zoomOut,zoomValue,zoomIn}) StyleZoomSegment(segment);
            var dividerColor=UiFactory.Accent; dividerColor.a=.2f;
            for(int i=0;i<zoomDividers.Length;i++)
                zoomDividers[i]=UiFactory.Panel(zoomGroup,"Zoom divider "+i,88*(i+1),28,1,32,dividerColor,false).rectTransform;
            overviewButton=LocalButton(toolbar,"Overview",MinesweeperIconKind.Overview,"总览",528,0,120,82,ToggleOverview);
            overviewLabel=overviewButton.GetComponentInChildren<Text>();
            hintBand=UiFactory.Rect(page,"Minesweeper hint",36,1236,648,36);
            hint=UiFactory.Label(hintBand,"",0,0,648,36,20,UiFactory.Muted,TextAnchor.MiddleCenter); Fit(hint,16,20);
            statusBand=UiFactory.Rect(page,"Minesweeper compact status",36,1278,648,34);
            compactStatus=UiFactory.Label(statusBand,"",0,0,648,34,18,UiFactory.Hex("B34842"),TextAnchor.MiddleCenter); Fit(compactStatus,14,18);
            focusChrome.SetActive(false); pauseCover.SetActive(false);
        }
        private void BuildSelection()
        {
            var page=UiFactory.Rect(root,"Minesweeper selection",0,0,720,1320); UiFactory.Stretch(page); selectionRoot=page.gameObject;
            var nav=UiFactory.Band(page,"Selection navigation",0,92,0);
            var slots = ContentColumn.Navigation();
            UiFactory.NavigationButton(nav, UiIconKind.Home, returnLobby, slots);
            UiFactory.Label(nav,"XANADU / YONDER",210,34,300,58,19,UiFactory.Muted,TextAnchor.MiddleCenter);
            UiFactory.NavigationButton(nav, UiIconKind.Book, ShowRules, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Settings, Settings, slots);
            var heading=UiFactory.Band(page,"Selection heading",112,130,.05f);
            UiFactory.Label(heading,"扫雷",ContentColumn.Inset,0,300,80,52,UiFactory.Ink,TextAnchor.MiddleLeft,FontStyle.Bold);
            UiFactory.Label(heading,"从数字出发，找到安全的每一步。",36,82,648,46,24,UiFactory.Muted);
            for(int d=0;d<3;d++)
            {
                int index=d; var spec=MinesweeperRules.Get(d);
                var band=UiFactory.Band(page,"Difficulty card band "+d,274+d*286,266,.2f+d*.23f);
                var card=UiFactory.Panel(band,"Difficulty card "+d,ContentColumn.Inset,0,ContentColumn.Width,266,UiFactory.Hex("E7EDE4"));
                difficulties[d]=DialogUi.ActionButton(card.transform,spec.Name,24,14,160,58,()=>{profile.SelectedDifficulty=index;Save();RefreshSelection();});
                difficulties[d].name="Difficulty "+d;
                UiFactory.Label(card.transform,spec.Width+" × "+spec.Height+"  ·  "+spec.MineCount+" 雷",222,16,400,54,24,UiFactory.Ink,TextAnchor.MiddleRight);
                selectionRecords[d]=UiFactory.Label(card.transform,"",24,80,600,42,22,UiFactory.Accent); Fit(selectionRecords[d],17,22);
                selectionStates[d]=UiFactory.Label(card.transform,"",24,123,600,34,21,UiFactory.Muted);
                starts[d]=DialogUi.ActionButton(card.transform,"开始新局",24,178,360,70,()=>{
                    var slot=profile.GetSlot(index); bool ended=slot!=null&&(slot.Board.State==MinesweeperState.Won||slot.Board.State==MinesweeperState.Lost);
                    StartGame(index,slot==null||ended);
                },true); starts[d].name="Start "+d;
                newGames[d]=DialogUi.ActionButton(card.transform,"新开一局",400,178,224,70,()=>RequestNew(index)); newGames[d].name="New "+d;
                views[d]=DialogUi.ActionButton(card.transform,"查看上局",400,178,224,70,()=>StartGame(index,false)); views[d].name="View "+d;
            }
            var footer=UiFactory.Band(page,"Selection footer",1194,58,1);
            UiFactory.Label(footer,"首击安全，不保证全盘无猜 · 三档各自保存",36,0,648,58,21,UiFactory.Muted,TextAnchor.MiddleCenter);
        }
        private void RefreshSelection()
        {
            if(profile==null) return;
            for(int d=0;d<3;d++)
            {
                var record=profile.GetRecord(d); var slot=profile.GetSlot(d);
                bool ended=slot!=null&&(slot.Board.State==MinesweeperState.Won||slot.Board.State==MinesweeperState.Lost);
                selectionRecords[d].text="胜 "+record.Wins+" · 负 "+record.Losses+" · 最佳 "+(record.BestMilliseconds.HasValue?FormatTime(record.BestMilliseconds.Value,true):"—");
                selectionStates[d].text=slot==null?"等待新的挑战":ended?"上局已结束，可查看棋盘":slot.Board.State==MinesweeperState.Ready?"准备局 · 尚未翻开首格":"进行中 · "+FormatTime(slot.ElapsedMilliseconds,false);
                starts[d].GetComponentInChildren<Text>().text=slot==null||ended?"开始新局":"继续";
                float actionWidth=slot==null?600:360;
                starts[d].GetComponent<RectTransform>().sizeDelta=new Vector2(actionWidth,70);
                starts[d].GetComponentInChildren<Text>().rectTransform.sizeDelta=new Vector2(actionWidth-24,70);
                newGames[d].gameObject.SetActive(slot!=null&&!ended); views[d].gameObject.SetActive(ended);
                ModeColor(difficulties[d],profile.SelectedDifficulty==d);
            }
        }
        private void Layout(bool force)
        {
            if(surface==null) return;
            var size=root.rect.size;
            if(!force&&size==lastLayoutSize) return;
            if(!force) CancelInput(); lastLayoutSize=size;
            float height=Mathf.Max(1320,size.y), left=(size.x-ContentColumn.Width)/2;
            float minimum=(float)MinesweeperControlLayout.TargetSize(DensityDpi(),PixelsPerDesignUnit());
            float controlsHeight=ApplyControlLayout(minimum);
            normalChrome.SetActive(!fullscreen); focusChrome.SetActive(fullscreen);
            ResultPresentation.For(this, root).SetReopenSlot(
                fullscreen ? focusReviewSlot : reviewSlot, fullscreen ? focusRemaining : reviewBrand);
            enterFullscreen.gameObject.SetActive(!fullscreen); exitFullscreen.gameObject.SetActive(fullscreen);
            float top=fullscreen?Mathf.Max(112,minimum+30):Mathf.Max(286,194+minimum+12);
            float toolbarTop=height-controlsHeight-96;
            surface.anchoredPosition=new Vector2(left,-top); surface.sizeDelta=new Vector2(ContentColumn.Width,Mathf.Max(100,toolbarTop-22-top));
            toolbar.anchoredPosition=new Vector2((size.x - toolbar.rect.width) / 2,-toolbarTop);
            hintBand.anchoredPosition=new Vector2(left,-(height-84));
            statusBand.anchoredPosition=new Vector2(left,-(height-42)); statusBand.gameObject.SetActive(fullscreen);
            if(viewport!=null) { viewport.SetLayout(surface.rect.width,surface.rect.height,BaseCellSize()); board.RenderView(viewport); }
        }
        private float ApplyControlLayout(float minimumTarget)
        {
            // Use the board column unless the accessible two-row toolbar needs extra width.
            double safeWidth = root.rect.width - 2 * ContentColumn.Inset;
            double toolbarWidth = Math.Max(ContentColumn.Width, Math.Min(safeWidth, 4 * minimumTarget));
            var controls=MinesweeperControlLayout.Create(toolbarWidth,minimumTarget);
            toolbar.sizeDelta=new Vector2((float)controls.Width,(float)controls.Height);
            SetControlBounds(enterFullscreen,controls.Fullscreen); SetControlBounds(exitFullscreen,controls.Fullscreen);
            SetControlBounds(revealButton,controls.Reveal); SetControlBounds(flagButton,controls.Flag);
            zoomGroup.anchoredPosition=new Vector2((float)controls.ZoomGroup.X,-(float)controls.ZoomGroup.Y);
            zoomGroup.sizeDelta=new Vector2((float)controls.ZoomGroup.Width,(float)controls.ZoomGroup.Height);
            SetZoomBounds(zoomOut,controls.ZoomOut,controls.ZoomGroup); SetZoomBounds(zoomValue,controls.ZoomValue,controls.ZoomGroup);
            SetZoomBounds(zoomIn,controls.ZoomIn,controls.ZoomGroup); SetControlBounds(overviewButton,controls.Overview);
            for(int i=0;i<zoomDividers.Length;i++) zoomDividers[i].anchoredPosition=new Vector2(minimumTarget*(i+1),-((float)controls.ZoomGroup.Height-32)/2);
            SetControlBounds(pauseButton,new MinesweeperInputRect(684-minimumTarget,0,minimumTarget,minimumTarget),28);
            SetControlBounds(focusPause,new MinesweeperInputRect(684-minimumTarget,18,minimumTarget,minimumTarget),28);
            resumeButton.GetComponent<RectTransform>().sizeDelta=new Vector2(300,minimumTarget);
            resumeButton.GetComponentInChildren<Text>().rectTransform.sizeDelta=new Vector2(276,minimumTarget);
            timer.rectTransform.sizeDelta=new Vector2(Mathf.Max(60,684-minimumTarget-16-470),58);
            focusTimer.rectTransform.sizeDelta=new Vector2(Mathf.Max(100,684-minimumTarget-16-384),66);
            return (float)controls.Height;
        }
        private static void SetZoomBounds(Button button,MinesweeperInputRect bounds,MinesweeperInputRect group)
        { SetControlBounds(button,new MinesweeperInputRect(bounds.X-group.X,bounds.Y-group.Y,bounds.Width,bounds.Height)); }
        private static void SetControlBounds(Button button,MinesweeperInputRect bounds,float iconSize=34)
        {
            var rect=button.GetComponent<RectTransform>();
            float w=(float)bounds.Width,h=(float)bounds.Height;
            rect.anchoredPosition=new Vector2((float)bounds.X,-(float)bounds.Y); rect.sizeDelta=new Vector2(w,h);
            var icon=button.GetComponentInChildren<MinesweeperIconGraphic>(true);
            var label=button.GetComponentInChildren<Text>(true);
            const float labelHeight=32, contentGap=6;
            float contentTop=(h-iconSize-contentGap-labelHeight)/2;
            if(icon!=null)
            {
                icon.rectTransform.sizeDelta=new Vector2(iconSize,iconSize);
                icon.rectTransform.anchoredPosition=new Vector2((w-iconSize)/2,-(!label.gameObject.activeSelf?(h-iconSize)/2:contentTop));
            }
            if(label.gameObject.activeSelf)
            {
                label.rectTransform.anchoredPosition=icon==null?new Vector2(12,0):new Vector2(0,-(contentTop+iconSize+contentGap));
                label.rectTransform.sizeDelta=icon==null?new Vector2(w-24,h):new Vector2(w,labelHeight);
            }
        }
        private float PixelsPerDesignUnit()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var canvas=root.GetComponentInParent<Canvas>();
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var a=RectTransformUtility.WorldToScreenPoint(camera,root.TransformPoint(Vector3.zero));
            var b=RectTransformUtility.WorldToScreenPoint(camera,root.TransformPoint(Vector3.right));
            return Mathf.Max(.01f,(b-a).magnitude);
#else
            return 1;
#endif
        }
        private float cachedDensityDpi;
        private float DensityDpi()
        {
            if(cachedDensityDpi>0) return cachedDensityDpi;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var resources=activity.Call<AndroidJavaObject>("getResources"))
                using(var metrics=resources.Call<AndroidJavaObject>("getDisplayMetrics"))
                    cachedDensityDpi=metrics.Get<float>("density")*160;
            }
            catch(Exception) { cachedDensityDpi=Screen.dpi>0?Screen.dpi:160; }
#else
            cachedDensityDpi=160;
#endif
            return cachedDensityDpi>0?cachedDensityDpi:160;
        }
        private float BaseCellSize() { return Mathf.Max(72,32*(DensityDpi()/160)/PixelsPerDesignUnit()); }
        private static Button CompactPauseButton(Transform parent,string name,float x,float y,Action action)
        {
            var button=LocalButton(parent,name,MinesweeperIconKind.Pause,null,x,y,88,88,action);
            // Preserve the full hit region while reducing only the visible button.
            button.GetComponent<Image>().color=Color.clear;
            var face=UiFactory.Panel(button.transform,name+" surface",0,0,88,88,UiFactory.Hex("E7EDE4"));
            UiFactory.Stretch(face.rectTransform); face.rectTransform.offsetMin=new Vector2(8,8); face.rectTransform.offsetMax=new Vector2(-8,-8);
            face.transform.SetAsFirstSibling(); button.targetGraphic=face;
            return button;
        }
        private static void StyleZoomSegment(Button button)
        {
            // One rounded parent draws the frame; only the pressed segment gets a tint.
            var image=button.GetComponent<Image>(); image.sprite=null; image.type=Image.Type.Simple;
            image.color=Color.white;
            var colors=button.colors;
            colors.normalColor=colors.selectedColor=colors.disabledColor=Color.clear;
            colors.highlightedColor=new Color(1,1,1,.15f);
            var pressed=UiFactory.Accent; pressed.a=.16f; colors.pressedColor=pressed;
            button.colors=colors;
        }
        private static Button LocalButton(Transform parent,string name,MinesweeperIconKind kind,string text,float x,float y,float w,float h,Action action)
        {
            var button=UiFactory.Button(parent,text??"",x,y,w,h,action); button.name=name;
            var label=button.GetComponentInChildren<Text>();
            if(text==null) label.gameObject.SetActive(false);
            else if(h<80)
            { label.fontSize=21; label.rectTransform.anchoredPosition=new Vector2(54,0); label.rectTransform.sizeDelta=new Vector2(w-62,h); }
            else { label.fontSize=21; label.rectTransform.anchoredPosition=new Vector2(0,-h*.55f); label.rectTransform.sizeDelta=new Vector2(w,h*.40f); }
            var rect=UiFactory.Rect(button.transform,name+" icon",text!=null&&h<80?14:(w-34)/2,text==null||h<80?(h-34)/2:8,34,34);
            var icon=rect.gameObject.AddComponent<MinesweeperIconGraphic>(); icon.Kind=kind; icon.color=UiFactory.Ink; icon.raycastTarget=false;
            return button;
        }
        private static void ModeColor(Button button,bool selected)
        {
            button.GetComponent<Image>().color=selected?UiFactory.Accent:UiFactory.Hex("E7EDE4");
            foreach(var label in button.GetComponentsInChildren<Text>(true)) label.color=selected?Color.white:UiFactory.Ink;
            foreach(var icon in button.GetComponentsInChildren<MinesweeperIconGraphic>(true)) icon.color=selected?Color.white:UiFactory.Ink;
        }
        private static void ViewButtonState(Button button,bool available,Color activeColor)
        {
            button.interactable=available;
            var color=available?activeColor:UiFactory.Muted;
            foreach(var label in button.GetComponentsInChildren<Text>(true)) label.color=color;
            foreach(var icon in button.GetComponentsInChildren<MinesweeperIconGraphic>(true)) icon.color=color;
        }
        private static void Fit(Text text,int minimum,int maximum)
        { text.resizeTextForBestFit=true;text.resizeTextMinSize=minimum;text.resizeTextMaxSize=maximum; }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Zuma;

namespace XanaduYonder.Runtime.Zuma
{
    internal sealed class ZumaView
    {
        private readonly RectTransform root;
        private readonly ZumaAssets assets;
        private RectTransform content,dialog;
        private Texture2D objects,frog;
        private ZumaLevelDefinition level;
        private string loadedMap;
        private RectTransform lower,upper,projectiles,trails;
        private RawImage overlay,finish,finishMouth,foundation,body,tongue,eyes,current,next,gauge;
        private ZumaBitmapText score,stage,phaseLabel;
        private Text hint;
        private readonly List<RawImage> balls=new List<RawImage>(),shadows=new List<RawImage>(),bullets=new List<RawImage>(),particles=new List<RawImage>(),dots=new List<RawImage>(),dotShadows=new List<RawImage>();
        private readonly List<Floating> floats=new List<Floating>();
        private RawImage coin;
        private readonly Text warning;
        private Text sheetWarning;
        internal Action DismissOutside;
        public ZumaTouchInput Touch { get; private set; }
        internal RectTransform CurrentDialog => dialog;
        public bool HasDialog { get { return dialog!=null; } }
        private sealed class Floating { public ZumaBitmapText Text;public float X,Y,Age; }

        public ZumaView(RectTransform parent,ZumaAssets resources)
        {
            root=parent;assets=resources;
            warning=UiFactory.Label(root,"",170,677,940,36,19,new Color(1,.9f,.55f),TextAnchor.MiddleCenter);
        }
        public void Warning(string message)
        {
            warning.text = message ?? "";
            if (sheetWarning != null) sheetWarning.text = warning.text;
            else warning.transform.SetAsLastSibling();
        }
        private void Clear()
        {
            CloseDialog();
            if(content!=null){content.gameObject.SetActive(false);UnityEngine.Object.Destroy(content.gameObject);}
            if(loadedMap!=null){assets.ReleaseLevelResources(loadedMap);loadedMap=null;}
            content=ZumaArt.Rect(root,"Zuma scene",0,0,1280,720);
            // Crop gameplay to the 16:9 picture while the modal and scrim reach the physical canvas edges.
            content.gameObject.AddComponent<RectMask2D>();
            balls.Clear();shadows.Clear();bullets.Clear();particles.Clear();dots.Clear();dotShadows.Clear();floats.Clear();Touch=null;
            warning.transform.SetAsLastSibling();
        }
        public void ShowSelection(string id,string difficulty,ZumaRecord record,Action back,Action previous,Action play,Action nextMap,Action<int> selectDifficulty,Action help)
        {
            Clear();var menu=assets.Texture("Images/menu");var map=assets.Map(id);
            ZumaArt.Image(content,"Sky",menu,new Rect(0,1442,1280,250),0,0,1280,250);
            var thumbnail=assets.Texture(map.thumbnail);
            // Encoded textures may have bottom padding for ETC2 block alignment.
            // Crop the original preview region so its geometry stays unchanged.
            ZumaArt.Image(content,"Map preview",thumbnail,new Rect(0,0,476,305),418,347.5f,476,305);
            ZumaArt.Image(content,"Gauntlet temple",menu,new Rect(1282,1440,1280,720),0,0,1280,720);
            void OriginalButton(string label, Rect source, float x, float y, Action action, bool selected = false)
            {
                var button = ZumaArt.Button(content, menu, source, x, y, source.width, source.height, action);
                button.name = label;
                button.Select(selected);
                MenuAccessibilityDetails.Set(button, label, "", selected);
            }
            OriginalButton("主菜单", new Rect(1280, 2160, 211, 84), 172, 632, back);
            OriginalButton("上一张地图", new Rect(1924, 2260, 139, 48), 426, 667, previous);
            OriginalButton("开始游戏", new Rect(1922, 2210, 157, 49), 576, 667, play);
            OriginalButton("下一张地图", new Rect(1922, 2161, 141, 48), 745, 667, nextMap);
            var sources = new[] { new Rect(1608, 2336, 328, 63), new Rect(1538, 2399, 258, 49),
                new Rect(1485, 2448, 205, 43), new Rect(1439, 2491, 159, 53) };
            var positions = new[] { new Vector2(470, 270), new Vector2(504, 196), new Vector2(530, 124), new Vector2(554, 45) };
            for (int i = 0; i < sources.Length; i++)
            {
                int index = i;
                OriginalButton(ZumaHelpContent.Difficulties[i].Chinese, sources[i], positions[i].x, positions[i].y,
                    () => selectDifficulty(index), difficulty == ZumaSaveData.DifficultyIds[i]);
            }
            ZumaArt.Text(content,assets,"cancun10","BEST SCORE:",924,632,212,40,Color.white);
            ZumaArt.Text(content,assets,"cancun10",record.BestScore.ToString(),1140,632,140,40,ZumaArt.Gold);
            ZumaArt.Text(content,assets,"cancun10","BEST TIME:",924,686,212,40,Color.white);
            ZumaArt.Text(content,assets,"cancun10",FormatTime(record.BestTimeSeconds),1140,686,140,40,ZumaArt.Gold);
            var home = UiFactory.IconButton(content, UiIconKind.Home, 34, 24, 58, 58, back);
            var book = UiFactory.IconButton(content, UiIconKind.Book, 160, 24, 58, 58, help);
            GameNavigationTarget.BindMenuAction(home, "返回大厅", new Rect(0, 0, 126, 160));
            GameNavigationTarget.BindMenuAction(book, "玩法说明", new Rect(126, 0, 160, 160));
        }
        public void ShowGame(ZumaLevelDefinition definition,ZumaSnapshot snapshot,Action pause,Action swap)
        {
            Clear();level=definition;loadedMap=level.Id;
            objects=assets.Texture("Images/gameobjects");frog=assets.Texture("Images/frog");
            var map=assets.Map(level.Id);var background=assets.Texture(map.background);
            ZumaArt.Image(content,"Level background",background,new Rect(0,0,background.width,background.height),0,0,1280,720);
            var field=ZumaArt.Rect(content,"Aim surface",0,52,1280,668);
            var hit=field.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            Touch=field.gameObject.AddComponent<ZumaTouchInput>();
            var end=level.Points[level.PathLength];
            finish=ZumaArt.Image(content,"Skull foundation",objects,new Rect(629,0,132,132),0,0,132,132);
            ZumaArt.Center(finish,end.X,end.Y,132,132);
            finishMouth=ZumaArt.Image(content,"Skull mouth",objects,new Rect(629,132,132,132),0,0,132,132);
            ZumaArt.Center(finishMouth,end.X,end.Y,132,132);
            foundation=FrogImage("Foundation",new Rect(162,162,162,162));
            body=FrogImage("Body",new Rect(0,0,162,162));
            tongue=FrogImage("Tongue",new Rect(162,0,162,162));
            current=ZumaArt.Image(content,"Current ball",objects,new Rect(0,1152,48,48),0,0,48,48);
            next=ZumaArt.Image(content,"Next ball",frog,new Rect(234,633,15,15),0,0,24,24);
            eyes=FrogImage("Eyes",new Rect(0,162,162,162));
            lower=ZumaArt.Rect(content,"Lower chain",0,0,1280,720);
            if(!string.IsNullOrEmpty(map.overlay))
            {
                var texture=assets.Texture(map.overlay);
                overlay=ZumaArt.Image(content,"Tunnel overlay",texture,new Rect(0,0,texture.width,texture.height),0,0,1280,720);
            }
            else overlay=null;
            upper=ZumaArt.Rect(content,"Upper chain",0,0,1280,720);
            projectiles=ZumaArt.Rect(content,"Projectiles",0,0,1280,720);
            trails=ZumaArt.Rect(content,"Effects",0,0,1280,720);
            coin=ZumaArt.Image(trails,"Treasure",objects,new Rect(340,0,54,54),0,0,54,54);
            var hud=assets.Texture("Images/gameinterface");
            // Source requests730rows fromy51, while actualbitmapendsat776: preserve clipped extent.
            ZumaArt.Image(content,"Original HUD",hud,new Rect(0,51,1280,725),0,-6,1280,725);
            score=ZumaArt.Text(content,assets,"cancun12",snapshot.Score.ToString().PadLeft(9),545,6,210,36,ZumaArt.Gold);
            stage=ZumaArt.Text(content,assets,"cancun12","lvl1-"+(Array.IndexOf(ZumaSaveData.MapIds,level.Id)+1),390,6,140,36,ZumaArt.Gold,true);
            gauge=ZumaArt.Image(content,"Progress",hud,new Rect(773,28,1,28),772,2,1,28);
            ZumaArt.Button(content,hud,new Rect(925,15,118,37),1128,4,118,44,pause);
            StandardButton(content,"SWAP",34,2,240,46,swap);
            phaseLabel=ZumaArt.Text(content,assets,"nativealienextended16","",700,520,520,100,Color.white,true);
            hint=UiFactory.Label(content,"按下拖动瞄准 · 松手发射 · SWAP 换球",300,675,680,32,18,new Color(1,1,.8f),TextAnchor.MiddleCenter);
            Render(snapshot,false);
        }
        private RawImage FrogImage(string name,Rect source)
        { return ZumaArt.Image(content,name,frog,source,0,0,162,162); }
        private RawImage Pool(List<RawImage> pool,int index,Transform parent,string name)
        {
            while(pool.Count<=index)pool.Add(ZumaArt.Image(parent,name,objects,new Rect(0,0,48,48),0,0,48,48));
            var image=pool[index];if(image.transform.parent!=parent)image.transform.SetParent(parent,false);
            image.gameObject.SetActive(true);image.color=Color.white;return image;
        }
        private static void HideRemaining(List<RawImage> pool,int used) { for(var i=used;i<pool.Count;i++)pool[i].gameObject.SetActive(false); }
        public void Render(ZumaSnapshot s,bool aiming)
        {
            if(level==null||score==null)return;
            score.SetText(s.Score.ToString().PadLeft(9));
            var difficulty=ZumaDifficulty.Get(s.DifficultyId);
            var width=Mathf.Clamp((float)((double)s.Score/difficulty.GaugeScore)*96,0,96);
            ZumaArt.SetSource(gauge,gauge.texture,new Rect(773,s.Score>=difficulty.GaugeScore?0:28,width,28));
            gauge.rectTransform.sizeDelta=new Vector2(width,28);
            var first=s.Balls.Length>0?s.Balls[0].PathPosition:0;
            var opening=Mathf.Clamp((int)(12*(first-level.PathLength*.8f)/(level.PathLength*.2f)),0,11);
            ZumaArt.SetSource(finishMouth,objects,new Rect(629,132*(1+opening),132,132));
            for(var i=0;i<s.Balls.Length;i++)
            {
                var ball=s.Balls[i];var layer=ball.DrawPriority?upper:lower;
                var image=Pool(balls,i,layer,"Chain ball");
                var shadow=Pool(shadows,i,layer,"Ball shadow");
                if(ball.Hidden){image.gameObject.SetActive(false);shadow.gameObject.SetActive(false);continue;}
                shadow.transform.SetSiblingIndex(0);ZumaArt.SetSource(shadow,objects,new Rect(134,2595,48,50));
                shadow.color=new Color(1,1,1,.5f);ZumaArt.Center(shadow,ball.X,ball.Y+16,48,50);
                if(ball.Exploding)
                {
                    ZumaArt.SetSource(image,objects,new Rect(395,Mathf.Clamp(ball.ExplosionTicks/2,0,15)*120,105,120));
                    image.color=BallTint(ball.Color);ZumaArt.Center(image,ball.X,ball.Y,105,120);
                    shadow.gameObject.SetActive(false);
                }
                else
                {
                    var f=((int)Mathf.Max(0,ball.PathPosition))%(ball.Color==0?47:50);
                    ZumaArt.SetSource(image,objects,new Rect(48*ball.Color,48*f,48,48));
                    image.color=new Color(1,1,1,ball.FadeTicks>0?1-ball.FadeTicks/17f:1);
                    ZumaArt.Center(image,ball.X,ball.Y,48,48,ball.Angle-90);
                }
            }
            HideRemaining(balls,s.Balls.Length);HideRemaining(shadows,s.Balls.Length);
            for(var i=0;i<s.Bullets.Length;i++)
            {
                var b=s.Bullets[i];var image=Pool(bullets,i,projectiles,"Fired ball");
                ZumaArt.SetSource(image,objects,new Rect(48*b.Color,1152,48,48));ZumaArt.Center(image,b.X,b.Y,48,48);
            }
            HideRemaining(bullets,s.Bullets.Length);
            for(var i=0;i<s.TrailParticles.Length;i++)
            {
                var p=s.TrailParticles[i];var image=Pool(particles,i,trails,"Trail");
                var intro=s.Phase=="intro";
                var frame=Mathf.Clamp(p.AgeTicks/2,0,15);
                ZumaArt.SetSource(image,objects,intro?new Rect(501,frame*26,26,26):new Rect(528,frame*130,100,130));
                ZumaArt.Center(image,p.X,p.Y,intro?26:150,intro?26:195);
            }
            HideRemaining(particles,s.TrailParticles.Length);
            var direction=new Vector2(s.Frog.DirectionX,s.Frog.DirectionY);
            var rotation=-Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg;
            var fx=level.FrogX-direction.x*s.Frog.RecoilTicks;var fy=level.FrogY-direction.y*s.Frog.RecoilTicks;
            ZumaArt.Center(foundation,fx,fy,162,162,rotation);ZumaArt.Center(body,fx,fy,162,162,rotation);
            var tongueShift=s.Phase=="intro"?24:s.Frog.RecoilTicks*4;
            ZumaArt.Center(tongue,fx+direction.x*(25-tongueShift),fy+direction.y*(25-tongueShift),162,162,rotation);
            ZumaArt.SetSource(current,objects,new Rect(s.Frog.CurrentColor*48,1152,48,48));
            ZumaArt.Center(current,fx+direction.x*(35-tongueShift),fy+direction.y*(35-tongueShift),48,48,rotation);
            ZumaArt.SetSource(next,frog,new Rect(234+15*s.Frog.NextColor,633,15,15));
            ZumaArt.Center(next,fx-direction.x*40,fy-direction.y*40,24,24,rotation);
            current.gameObject.SetActive(s.Phase!="intro");next.gameObject.SetActive(s.Phase!="intro");
            ZumaArt.SetSource(eyes,frog,new Rect(0,162+Mathf.Clamp(s.Frog.RecoilTicks/3,0,2)*162,162,162));
            ZumaArt.Center(eyes,fx,fy,162,162,rotation);
            var coinVisible=(s.Coin.Active&&(!s.Coin.Blinking||(s.Coin.TimerTicks/8)%2==0))||s.Coin.FadeTicks>0;
            coin.gameObject.SetActive(coinVisible);
            if(coinVisible&&s.Coin.PositionIndex>=0&&s.Coin.PositionIndex<level.Coins.Length)
            {
                var p=level.Coins[s.Coin.PositionIndex];var scale=s.Coin.FadeTicks>0?2.5f-s.Coin.FadeTicks*.1f:1;
                ZumaArt.SetSource(coin,objects,new Rect(340,54*((s.TotalTicks/4)%30),54,54));
                ZumaArt.Center(coin,p.X,p.Y,54*scale,54*scale);coin.color=new Color(1,1,1,s.Coin.FadeTicks>0?s.Coin.FadeTicks/15f:1);
            }
            const int aimDotCount=22;
            for(var i=0;i<(aiming?aimDotCount:0);i++)
            {
                var x=level.FrogX+direction.x*(78+i*14);
                var y=level.FrogY+direction.y*(78+i*14);
                var outline=Pool(dotShadows,i,projectiles,"Aim dot contrast edge");
                var dot=Pool(dots,i,projectiles,"Aim dot");
                ZumaArt.SetSource(outline,objects,new Rect(s.Frog.CurrentColor*48,1152,48,48));
                ZumaArt.SetSource(dot,objects,new Rect(s.Frog.CurrentColor*48,1152,48,48));
                ZumaArt.Center(outline,x,y,11,11);
                ZumaArt.Center(dot,x,y,8,8);
                outline.color=new Color(.04f,.04f,.04f,.7f-i*.02f);
                dot.color=new Color(1,1,1,.95f-i*.025f);
            }
            HideRemaining(dots,aiming?aimDotCount:0);
            HideRemaining(dotShadows,aiming?aimDotCount:0);
            phaseLabel.SetText(s.Phase=="intro"?"LEVEL "+(Array.IndexOf(ZumaSaveData.MapIds,level.Id)+1)+"\n"+level.DisplayName:s.Phase=="winOutro"?"ZUMA!":"");
            hint.gameObject.SetActive(s.PlayTicks<600&&s.Phase=="play");
        }
        public void Event(ZumaEvent ev)
        {
            if(ev.Score<=0||trails==null)return;
            if(floats.Count>=32){UnityEngine.Object.Destroy(floats[0].Text.gameObject);floats.RemoveAt(0);}
            var label=ZumaArt.Text(trails,assets,"cancunfloat14","+"+ev.Score+(ev.Combo>0?"\nCOMBO x"+ev.Combo:""),ev.X-100,ev.Y-50,200,80,BallTint(ev.Color),true);
            floats.Add(new Floating{Text=label,X=ev.X-100,Y=ev.Y-50});
        }
        public void Animate(float delta)
        {
            for(var i=floats.Count-1;i>=0;i--)
            {
                var f=floats[i];f.Age+=delta;
                if(f.Age>1.4f){UnityEngine.Object.Destroy(f.Text.gameObject);floats.RemoveAt(i);continue;}
                f.Text.rectTransform.anchoredPosition=new Vector2(f.X,-f.Y+f.Age*24);
                var c=f.Text.color;c.a=Mathf.Clamp01(1.4f-f.Age);f.Text.color=c;
            }
        }
        public RectTransform Dialog(string title, float width = 605, float height = 484, Action sheetBack = null, bool showSettingsWarning = false,
            string decisionText = null, float decisionTop = 122, float decisionHeight = 118)
        {
            CloseDialog();
            dialog = DialogUi.ModalOverlay(root, "Dialog input blocker").rectTransform;
            if (sheetBack != null)
            {
                var body = DialogSheetLayout.Create(dialog.GetComponent<Image>(), "Zuma sheet", width, height, sheetBack);
                if (title != null) SheetHeading(body, title, 1);
                if (showSettingsWarning)
                {
                    sheetWarning = UiFactory.Label(body, warning.text, 32, 76, width - 64, 50, 19,
                        DialogUi.Destructive, TextAnchor.MiddleLeft);
                    warning.enabled = false;
                }
                return body;
            }
            DialogOutsideTap.Bind(dialog.GetComponent<Image>(), DismissOutside);
            var panel = DialogCorners.Panel(dialog, "Zuma dialog", (1280 - width) / 2, (720 - height) / 2, width, height, DialogUi.Surface, DialogCorners.Surface);
            panel.raycastTarget = true;
            var heading = UiFactory.Label(panel.transform, title, 32, 32, width - 64, 62, 34, UiFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (decisionText != null)
            {
                var body = UiFactory.Label(panel.transform, decisionText, 55, decisionTop, width - 110, decisionHeight,
                    22, UiFactory.Ink, TextAnchor.MiddleCenter);
                DialogTypography.AlignDecisionText(heading, body);
            }
            warning.transform.SetAsLastSibling();
            return panel.rectTransform;
        }
        public void HideAim()
        { HideRemaining(dots,0);HideRemaining(dotShadows,0); }
        public void CloseDialog()
        {
            if (dialog == null) return;
            sheetWarning = null;
            warning.enabled = true;
            dialog.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(dialog.gameObject);
            dialog = null;
        }
        public bool DismissSheet()
        {
            return dialog != null && dialog.GetComponentInChildren<DialogSheetLayout>() != null &&
                dialog.GetComponent<DialogOutsideTap>().Dismiss();
        }
        public void ShowHelp(Action close)
        {
            CloseDialog();
            dialog = DialogUi.ModalOverlay(root, "Zuma help").rectTransform;
            new ZumaHelpView(dialog.GetComponent<Image>(), close);
            warning.transform.SetAsLastSibling();
        }
        public void StandardButton(Transform parent,string title,float x,float y,float width,float height,Action action)
        {
            var button=ZumaArt.Button(parent,assets.Texture("Images/menu"),new Rect(0,532,180,72),x,y,width,height,action,true);
            ZumaArt.Text(button.transform,assets,"cancun10",title,5,(height-30)/2,width-10,36,ZumaArt.Gold,true);
        }
        private static void SheetHeading(RectTransform panel, string title, int scale)
        {
            var heading = UiFactory.Label(panel, title, 32 * scale, 20 * scale, panel.rect.width - 64 * scale,
                62 * scale, 34 * scale, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            panel.GetComponentInParent<DialogTypography>().SetHeading(heading);
        }

        public void Stats(ZumaSnapshot state, Action acknowledge, Action details, Action inspect)
        {
            var panel = Dialog(null, sheetBack: inspect);
            DialogSheetLayout.DrawSampledContent(panel, scale =>
            {
                SheetHeading(panel, state.Phase == "won" ? "关卡完成" : "本局结束", scale);
                var scores = new DialogMetricTable(panel, 34 * scale, panel.rect.width - 68 * scale, 24 * scale, 16 * scale, 8 * scale, 54 * scale);
                scores.Add("本局得分", state.Score.ToString());
                var actions = new DialogActionGroup(panel, 34 * scale, 0, panel.rect.width - 68 * scale, 74 * scale, 14 * scale, fontSize: 25 * scale, unitScale: scale);
                actions.Add("成绩明细", DialogSheetLayout.AfterClose(panel, details));
                actions.Add("完成", DialogSheetLayout.AfterClose(panel, acknowledge), true);
                panel.GetComponentInParent<DialogTypography>().FitContent(() =>
                {
                    float bottom = actions.FitCaptions(scores.Layout(100 * scale) + 22 * scale);
                    DialogSheetLayout.SetContentHeight(panel, bottom + 28 * scale);
                });
            });
        }

        public void StatsDetails(ZumaSnapshot state, Action back)
        {
            var panel = Dialog(null, 726, sheetBack: back);
            var names = new[] { "得分", "连击次数", "金币", "最高连续奖励", "最高连击", "挑战用时", "目标用时" };
            var values = new[] { state.Score.ToString(), state.TotalCombos.ToString(), state.TotalCoins.ToString(),
                state.MaxChainBonus.ToString(), state.MaxCombo.ToString(), FormatTime(state.PlayTicks / 60), FormatTime(state.AceTimeSeconds) };
            DialogSheetLayout.DrawSampledContent(panel, scale =>
            {
                SheetHeading(panel, "成绩明细", scale);
                var table = new DialogMetricTable(panel, 41 * scale, 644 * scale, 24 * scale, 16 * scale, 8 * scale, 46 * scale);
                for (int i = 0; i < names.Length; i++) table.Add(names[i], values[i]);
                var actions = new DialogActionGroup(panel, 41 * scale, 0, 644 * scale, 74 * scale, 12 * scale, fontSize: 25 * scale, unitScale: scale);
                actions.Add("返回成绩", DialogSheetLayout.AfterClose(panel, back), true);
                panel.GetComponentInParent<DialogTypography>().FitContent(() =>
                {
                    float bottom = actions.FitCaptions(table.Layout(108 * scale) + 22 * scale);
                    DialogSheetLayout.SetContentHeight(panel, bottom + 28 * scale);
                });
            });
        }
        private static Color BallTint(int color)
        {
            switch(color){case 0:return new Color(0,.996f,.992f);case 1:return new Color(0,.98f,.267f);case 2:return new Color(.992f,.992f,.024f);case 3:return new Color(.976f,.435f,.298f);case 4:return new Color(.992f,.533f,.973f);default:return new Color(.992f,.918f,.733f);}
        }
        public static string FormatTime(long seconds) { return (seconds/60)+":"+(seconds%60).ToString("00"); }
        public void Dispose() { CloseDialog();if(content!=null)UnityEngine.Object.Destroy(content.gameObject); }
    }
}

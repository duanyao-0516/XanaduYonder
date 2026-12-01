using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime.FlappyBird
{
    internal sealed partial class FlappyBirdPage
    {
        private enum DialogKind { None,Pause,Result,Help,Exit }
        private GameObject dialog;
        private RectTransform dialogPanel;
        private DialogKind dialogKind;
        private Button resultRestart;
        private GameObject resultRetry;
        private bool reviewingResult;
        private const float ResultActionsTop = 168;
        private const float ActionHeight = 44;
        private const float ActionGap = 8;
        private const float CardBottomInset = 20;

        private static float ResultCardHeight(bool unsaved)
        {
            int count = unsaved ? 3 : 2;
            return ResultActionsTop + count * ActionHeight + (count - 1) * ActionGap + CardBottomInset;
        }

        private RectTransform BeginDialog(DialogKind kind,float height)
        {
            pointer?.Cancel(); CloseDialog();
            var overlay = DialogUi.ModalOverlay(layout, "Flappy dialog overlay");
            DialogOutsideTap.Bind(overlay, DismissOutside);
            dialog=overlay.gameObject; dialogKind=kind;
            var panel=FlappyScene.Shape(overlay.transform,"Flappy dialog "+kind,0,0,300,height,DialogCorners.Surface * .5f,DialogUi.Surface);
            panel.raycastTarget=true; dialogPanel=panel.rectTransform; UiFactory.Center(dialogPanel); FitDialog();
            return dialogPanel;
        }
        private void DismissOutside()
        {
            if (dialogKind == DialogKind.Pause) { Continue(); return; }
            if (dialogKind == DialogKind.Result) reviewingResult = true;
            CloseDialog();
            Refresh();
        }

        private void FitDialog()
        {
            if(dialogPanel==null) return;
            float s=Mathf.Min(1,(layout.rect.height-40)/dialogPanel.rect.height,(layout.rect.width-40)/300);
            dialogPanel.localScale=Vector3.one*Mathf.Max(.05f,s);
        }
        private void CloseDialog()
        {
            if(dialog!=null) { dialog.SetActive(false); Destroy(dialog); }
            dialog=null; dialogPanel=null; dialogKind=DialogKind.None; resultRestart=null; resultRetry=null;
        }
        private static DialogActionGroup Actions(RectTransform panel, float top)
        {
            return new DialogActionGroup(panel, 24, top, 252, ActionHeight, ActionGap, fontSize: 15, unitScale: .5f);
        }
        private Text DialogHeading(RectTransform panel,string title,float y, TextAnchor alignment = TextAnchor.MiddleCenter)
        { return Label(panel,title,24,y,252,38,24,UiFactory.Ink,alignment,FontStyle.Bold); }
        private void ShowPause()
        {
            const float actionsTop = 62;
            var panel=BeginDialog(DialogKind.Pause,actionsTop + 3 * ActionHeight + 2 * ActionGap + CardBottomInset);
            DialogHeading(panel,"已暂停",14);
            var actions = Actions(panel, actionsTop);
            actions.Add(session.Phase==XanaduYonder.Core.FlappyBird.FlappyPhase.Ready?"返回准备":"继续飞行", Continue, true);
            actions.Add("重新开始", Restart);
            actions.Add("返回大厅", RequestHome);
        }
        private void ShowResult()
        {
            bool unsaved=!string.IsNullOrEmpty(SaveError);
            var panel=BeginDialog(DialogKind.Result,ResultCardHeight(unsaved));
            FlappyScene.SpriteImage(panel,"Result bird",scene.BirdSprite,127,16,46,42);
            DialogHeading(panel,"飞得不错",58);
            Label(panel,"本局分数",24,102,126,20,10,UiFactory.Muted,TextAnchor.MiddleCenter);
            Label(panel,"最高纪录",150,102,126,20,10,UiFactory.Muted,TextAnchor.MiddleCenter);
            ResultNumber(panel,session.Game.Score.ToString(),24,UiFactory.Ink);
            ResultNumber(panel,data.BestScore.ToString(),150,UiFactory.Ink);
            var actions = Actions(panel, ResultActionsTop);
            resultRestart=actions.Add("再飞一次", Restart, true);
            resultRestart.interactable=session.CanRestart;
            actions.Add("返回大厅", RequestHome);
            if(unsaved)
            {
                var retry=actions.Add("最高纪录未保存 · 重试", RetrySave);
                retry.name = "Result retry save";
                resultRetry=retry.gameObject;
            }
        }
        private void ResultNumber(RectTransform parent,string value,float x,Color color)
        {
            var number=Label(parent,value,x,122,126,36,34,color,TextAnchor.MiddleCenter,FontStyle.Bold);
            number.horizontalOverflow=HorizontalWrapMode.Overflow;
            if(number.preferredWidth>126) number.fontSize=Mathf.Max(1,Mathf.FloorToInt(34*126/number.preferredWidth));
        }
        private void ShowHelpDialog()
        {
            var panel=BeginDialog(DialogKind.Help,468);
            DialogHeading(panel,"怎么飞？",26,TextAnchor.MiddleLeft);
            var close=ActionButton(panel,"Close help",256,8,36,36,()=>{ CloseDialog(); Refresh(); },0,true);
            var closeIcon=UiFactory.Rect(close.transform,"Close symbol",9,9,18,18).gameObject.AddComponent<UiIconGraphic>(); closeIcon.Kind=UiIconKind.Close; closeIcon.color=UiFactory.Muted; closeIcon.raycastTarget=false;
            Rule(panel,"1","轻点场地，小鸟就向上拍翼一次。松手后自然下落。",82,48);
            Rule(panel,"2","穿过管道的空隙，每通过一组得 1 分。碰到管道或地面，本局结束。",141,48);
            Rule(panel,"3","随时暂停。回到前台后由你决定何时继续。",201,48);
            Rule(panel,"4","触感开启时，得分或碰撞结束会短震，拍翼不触发。\n声音与触感说明见大厅设置。",260,72);
            UiFactory.Panel(panel,"Credit divider",24,342,252,1,UiFactory.Hex("DDE3D7"),false);
            Label(panel,"素材：By Peleila · Flappy bird\n使用作者列出的 CC0 许可选项。",24,354,252,42,10,UiFactory.Muted,TextAnchor.UpperLeft);
            Actions(panel,402).Add("知道了",()=>{ CloseDialog(); Refresh(); },true);
        }
        private void Rule(RectTransform parent,string number,string copy,float y,float height)
        {
            var row=UiFactory.Rect(parent,"Numbered rule "+number,24,y,252,height);
            var badge=FlappyScene.Shape(row,"Rule "+number,0,0,22,22,7,UiFactory.Hex("E7EDE4"));
            Label(badge.transform,number,0,0,22,22,10,UiFactory.Accent,TextAnchor.MiddleCenter);
            var text=Label(row,copy,32,-1,220,height,12,UiFactory.Hex("64786B"),TextAnchor.UpperLeft); text.lineSpacing=1.2f;
        }
        private void ShowExit()
        {
            bool unsaved=HasUnsavedRecord;
            var panel=BeginDialog(DialogKind.Exit,unsaved?290:256);
            var title = DialogHeading(panel,"结束这一局？",20);
            string copy=unsaved?"新纪录 "+data.BestScore+" 尚未保存。\n退出应用前若未保存成功，这项纪录会丢失。\n仍要结束本局并返回大厅吗？":"本局将结束，已保存的纪录会保留。";
            var body = DialogUi.ScrollText(panel, copy, 24, 64, 252, panel.rect.height - 186, 12, fitHeight: true, heading: title);
            var actions = Actions(panel, 0);
            actions.Add("结束并返回大厅",()=>{ Save(); returnLobby?.Invoke(); },true);
            actions.Add("留在这里",()=>{ CloseDialog(); Refresh(); });
            body.GetComponentInParent<DialogReadingArea>().FitCard(actions, 12, 14);
        }
    }
}

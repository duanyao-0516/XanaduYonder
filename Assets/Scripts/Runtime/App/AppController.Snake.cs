using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Runtime.Snake;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private SnakePage snakePage;

        private static void AddSnakePreview(Transform parent)
        {
            var root=LobbyPreviews.RoundedLogoFrame(parent,"Snake");
            var image=UiFactory.Rect(root,"Snake logo",0,0,96,96).gameObject.AddComponent<Image>();
            image.sprite=Resources.Load<Sprite>("Snake/Logo");
            image.preserveAspect=true;image.raycastTarget=false;
        }

        private bool BuildSnake()
        {
            var root=UiFactory.Rect(frame,"Snake page",0,0,720,1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<SnakePage>();
                page.Initialize(root,ShowLobby,SetFeedbackSetting,
                    ()=>activePage==Page.Snake&&modal==null&&!paused&&focused,
                    ()=>data.SoundEnabled,()=>data.HapticsEnabled,feedback,SetStatus);
                page.Changed+=RefreshSnakeRecord;
                page.gameObject.SetActive(false);
                snakePage = page;
            });
        }

        private void RefreshSnakeRecord()
        {
            if (snakePage != null) SetSnakeRecord(snakePage.BestScore, snakePage.CompletedCount);
        }

        private void EnterSnake()
        {
            if (!CanEnterFromLobby()) return;
            if (snakePage == null && !BuildSnake()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly=false;
            SetActivePage(Page.Snake);
            if(status!=null)status.gameObject.SetActive(false);
            snakePage.SetHostSaveWarning(saveFailed?saveWarning:null);
            snakePage.Enter();
        }
    }
}

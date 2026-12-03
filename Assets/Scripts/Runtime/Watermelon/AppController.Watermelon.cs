using UnityEngine;
using XanaduYonder.Runtime.Watermelon;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private WatermelonPage watermelonPage;

        private void EnterWatermelon()
        {
            if (!CanEnterFromLobby()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (watermelonPage == null)
            {
                var root = UiFactory.Rect(frame, "Watermelon page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                if (!TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<WatermelonPage>();
                    page.Initialize(root, ShowLobby, OpenSettings,
                        () => activePage == Page.Watermelon && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus, ShowDialog, OpenGameModal, CloseModal,
                        ShowInformation, new WatermelonSaveStore(System.IO.Path.GetDirectoryName(store.SavePath)));
                    page.Changed += RefreshWatermelonRecord;
                    watermelonPage = page;
                })) return;
            }
            SetActivePage(Page.Watermelon);
            if (status != null) status.gameObject.SetActive(true);
            watermelonPage.Enter();
        }

        private void RefreshWatermelonRecord()
        {
            if (watermelonPage != null) lobbyView?.SetRecord("watermelon", "你的最高纪录 " + watermelonPage.BestScore + " · 三种主题", "最高 " + watermelonPage.BestScore + " 分");
        }
    }
}

using UnityEngine;
using XanaduYonder.Runtime.HappyBall;
using System;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private HappyBallPage happyBallPage;

        private long happyBallBest;

        private void EnterHappyBall()
        {
            if (!CanEnterFromLobby()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(false);
            if (happyBallPage == null)
            {
                var root = UiFactory.Rect(frame, "HappyBall page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                if (!TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<HappyBallPage>();
                    page.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.HappyBall && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus, ShowDialog, information: ShowRulesSheet);
                    page.Changed += RefreshHappyBallRecord;
                    happyBallPage = page;
                })) return;
            }
            SetActivePage(Page.HappyBall);
            happyBallPage.SetForeground(!paused && focused);
            happyBallPage.SetHostSaveWarning(saveFailed ? saveWarning : null);
            happyBallPage.Enter();
        }

        private void RefreshHappyBallRecord()
        {
            if (lobbyView == null) return;
            if (happyBallPage != null) happyBallBest = Math.Max(happyBallBest, happyBallPage.BestScore);
            lobbyView.SetRecord("happy-ball", "你的最高纪录 " + happyBallBest, "最高 " + happyBallBest + " 分");
        }
    }
}

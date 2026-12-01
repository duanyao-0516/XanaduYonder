using UnityEngine;
using XanaduYonder.Runtime.FlappyBird;
using System;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private FlappyBirdPage flappyBirdPage;

        private Sprite flappyLobbySprite;

        private long flappyBest;

        private string flappyLoadWarning;

        private void EnterFlappyBird()
        {
            if (!CanEnterFromLobby()) return;
            Screen.orientation = ScreenOrientation.Portrait;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            if (status != null) status.gameObject.SetActive(false);
            if (flappyBirdPage == null)
            {
                var root = UiFactory.Rect(frame, "FlappyBird page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                if (!TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<FlappyBirdPage>();
                    page.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.FlappyBird && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus);
                    page.Changed += RefreshFlappyRecord;
                    flappyBirdPage = page;
                })) return;
            }
            SetActivePage(Page.FlappyBird);
            flappyBirdPage.SetForeground(!paused && focused);
            flappyBirdPage.SetHostSaveWarning(saveFailed ? saveWarning : null);
            flappyBirdPage.Enter();
            SetStatus("");
        }

        private void RefreshFlappyRecord()
        {
            if (lobbyView == null) return;
            if (flappyBirdPage != null)
            {
                flappyBest = Math.Max(flappyBest, flappyBirdPage.BestScore);
                flappyLoadWarning = flappyBirdPage.SaveError;
            }
            var warning = flappyLoadWarning == null ? "" : " · 未保存";
            // Keep a save failure visible even when an unusually long score is ellipsized in the compact view.
            lobbyView.SetRecord("flappy-bird", "最高纪录 " + flappyBest + warning,
                (flappyLoadWarning == null ? "" : "未保存 · ") + "最高 " + flappyBest + " 分");
        }
    }
}

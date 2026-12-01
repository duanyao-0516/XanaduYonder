using UnityEngine;
using XanaduYonder.Runtime.Dino;
using System;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private DinoPage dinoPage;

        private DinoSaveData dinoPreview;

        private void EnterDino()
        {
            if (!CanEnterFromLobby()) return;
            if (status != null) status.gameObject.SetActive(false);
            if (dinoPage == null)
            {
                var pageRoot = UiFactory.Rect(canvasRoot, "Dino page", 0, 0, 720, 1320);
                if (!TryInitializeGameRoot(pageRoot.gameObject, () =>
                {
                    var page = pageRoot.gameObject.AddComponent<DinoPage>();
                    page.Initialize(pageRoot, canvasRoot, ShowLobby, RequestDinoOrientation,
                        () => activePage == Page.Dino && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled,
                        () => SetFeedbackSetting(true, !data.SoundEnabled),
                        () => SetFeedbackSetting(false, !data.HapticsEnabled));
                    page.Changed += RefreshDinoRecord;
                    dinoPage = page;
                })) return;
            }
            SetActivePage(Page.Dino);
            dinoPage.transform.SetAsLastSibling();
            dinoPage.Enter();
        }

        private void RequestDinoOrientation(bool landscape)
        {
            Screen.orientation = landscape
                ? (Input.deviceOrientation == DeviceOrientation.LandscapeRight ? ScreenOrientation.LandscapeRight : ScreenOrientation.LandscapeLeft)
                : ScreenOrientation.Portrait;
        }

        private void RefreshDinoRecord()
        {
            if (lobbyView == null) return;
            long portrait = dinoPage != null ? dinoPage.PortraitBest : dinoPreview == null ? 0 : dinoPreview.BestPortraitScore;
            long landscape = dinoPage != null ? dinoPage.LandscapeBest : dinoPreview == null ? 0 : dinoPreview.BestLandscapeScore;
            lobbyView.SetRecord("dino", "竖屏最高 " + portrait + " · 横屏最高 " + landscape, "最高 " + Math.Max(portrait, landscape) + " 分");
        }
    }
}

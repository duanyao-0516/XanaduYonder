using UnityEngine;
using XanaduYonder.Runtime.Sheep;
using System;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private SheepPage sheepPage;

        private bool BuildSheep()
        {
            var root = UiFactory.Rect(frame, "Sheep page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<SheepPage>();
                page.Initialize(root, ShowLobby, AddFeedbackControls,
                    () => activePage == Page.Sheep && modal == null && !paused && focused,
                    () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus, ShowDialog, OpenSheepModal, CloseModal, CreateSheet);
                page.Changed += RefreshSheepRecord;
                page.gameObject.SetActive(false);
                sheepPage = page;
            });
        }

        private void RefreshSheepRecord()
        {
            if (sheepPage != null) SetSheepRecord(sheepPage.CompletedRuns, sheepPage.EndlessBest);
        }

        private void EnterSheep()
        {
            if (!CanEnterFromLobby()) return;
            if (sheepPage == null && !BuildSheep()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(true);
            SetActivePage(Page.Sheep);
            sheepPage.Enter();
        }

        private RectTransform OpenSheepModal(string title, float height, Action back)
        {
            var panel = CreateReadingModal(title, height);
            SetModalBack(back);
            return panel;
        }
    }
}

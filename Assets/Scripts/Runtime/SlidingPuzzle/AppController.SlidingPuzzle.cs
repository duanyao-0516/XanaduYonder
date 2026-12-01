using UnityEngine;
using XanaduYonder.Runtime.SlidingPuzzle;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private SlidingPuzzlePage slidingPuzzlePage;

        private bool BuildSlidingPuzzle(SlidingPuzzleProfile initialProfile = null, SlidingPuzzleSaveStore initialStore = null)
        {
            var safeFrame = frame.GetComponent<SafeDesignFrame>();
            bool previous = safeFrame.WidthOnly;
            try
            {
                safeFrame.WidthOnly = true;
                var root = UiFactory.Rect(frame, "SlidingPuzzle page", 0, 0, 720, 1320);
                UiFactory.Stretch(root);
                return TryInitializeGameRoot(root.gameObject, () =>
                {
                    var page = root.gameObject.AddComponent<SlidingPuzzlePage>();
                    page.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.SlidingPuzzle && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus, initialProfile, initialStore);
                    page.Changed += RefreshSlidingPuzzleRecord;
                    page.gameObject.SetActive(false);
                    slidingPuzzlePage = page;
                });
            }
            finally { safeFrame.WidthOnly = previous; }
        }

        private void RefreshSlidingPuzzleRecord()
        {
            if (slidingPuzzlePage != null) SetSlidingPuzzleRecord(slidingPuzzlePage.CompletedCount);
        }

        private void EnterSlidingPuzzle()
        {
            if (!CanEnterFromLobby()) return;
            if (slidingPuzzlePage == null && !BuildSlidingPuzzle()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = true;
            SetActivePage(Page.SlidingPuzzle);
            if (status != null) status.gameObject.SetActive(false);
            slidingPuzzlePage.Enter(); SetStatus("");
        }
    }
}

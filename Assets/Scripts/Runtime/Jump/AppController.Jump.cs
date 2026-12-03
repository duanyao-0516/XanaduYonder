using UnityEngine;
using XanaduYonder.Runtime.Jump;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private JumpPage jumpPage;

        private bool BuildJump()
        {
            var root = UiFactory.Rect(frame, "Jump page", 0, 0, 720, 1320);
            UiFactory.Stretch(root);
            return TryInitializeGameRoot(root.gameObject, () =>
            {
                var page = root.gameObject.AddComponent<JumpPage>();
                page.Initialize(root, ShowLobby, OpenSettings,
                    () => activePage == Page.Jump && modal == null && !paused && focused,
                    () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus,
                    (title, message, primary, confirm, secondary, cancel, outside) =>
                        ShowMessageDialog(title, message, primary, confirm, secondary, cancel, false, outside),
                    (title, message, primary, confirm, secondary, cancel, outside) =>
                        ShowMessageDialog(title, message, primary, confirm, secondary, cancel, false, outside, sheet: true), ShowRulesSheet);
                page.Changed += RefreshJumpBest;
                page.gameObject.SetActive(false);
                jumpPage = page;
            });
        }

        private void RefreshJumpBest()
        {
            if (jumpPage != null) SetJumpRecord(jumpPage.BestScore);
        }

        private void EnterJump()
        {
            if (!CanEnterFromLobby()) return;
            if (jumpPage == null && !BuildJump()) return;
            frame.GetComponent<SafeDesignFrame>().WidthOnly = false;
            if (status != null) status.gameObject.SetActive(true);
            SetActivePage(Page.Jump);
            jumpPage.Enter();
        }
    }
}

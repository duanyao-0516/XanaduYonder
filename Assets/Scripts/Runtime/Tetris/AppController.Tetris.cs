using UnityEngine;
using XanaduYonder.Runtime.Tetris;
using System;
using XanaduYonder.Core.Tetris;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private TetrisPage tetrisPage;

        private TetrisLoadResult tetrisPreview;

        private void EnterTetris()
        {
            if (!CanEnterFromLobby()) return;
            var safeFrame = frame.GetComponent<SafeDesignFrame>();
            safeFrame.WidthOnly = true;
            SetActivePage(Page.Tetris);
            if (status != null) status.gameObject.SetActive(false);
            if (tetrisPage == null)
            {
                RectTransform root = null;
                try
                {
                    root = UiFactory.Rect(frame, "Tetris page", 0, 0, 720, 1320); UiFactory.Stretch(root);
                    Canvas.ForceUpdateCanvases();
                    tetrisPage = root.gameObject.AddComponent<TetrisPage>();
                    tetrisPage.Initialize(root, ShowLobby, after => OpenSettings(after),
                        () => activePage == Page.Tetris && modal == null && !paused && focused,
                        () => data.SoundEnabled, () => data.HapticsEnabled, feedback, SetStatus, ShowDialog, information: ShowRulesSheet);
                    tetrisPage.Changed += RefreshTetrisRecord;
                }
                catch (Exception error)
                {
                    if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
                    tetrisPage = null; ShowLobby();
                    SetStatus("俄罗斯方块暂时无法打开，请重试。"); Debug.LogException(error); return;
                }
            }
            tetrisPage.SetForeground(!paused && focused); tetrisPage.SetHostSaveWarning(saveFailed ? saveWarning : null);
            tetrisPage.Enter(); RefreshTetrisRecord();
        }

        private void RefreshTetrisRecord()
        {
            if (lobbyView == null) return;
            long best = tetrisPage != null ? tetrisPage.BestScore : tetrisPreview?.Data?.BestScore ?? 0;
            bool readable = tetrisPage != null ? tetrisPage.CanReadRecord : tetrisPreview != null && tetrisPreview.CanWrite;
            lobbyView.SetRecord("tetris", readable ? "你的最高纪录 " + best : "存档暂不可用 · 进入查看详情", readable ? "最高 " + best + " 分" : "存档暂不可用");
        }
    }
}

using UnityEngine;
using XanaduYonder.Runtime.GoldMiner;
using XanaduYonder.Core.GoldMiner;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private GoldMinerPage goldMinerPage;

        private GoldMinerRootSnapshot goldMinerPreview;

        private void EnterGoldMiner()
        {
            if (!CanEnterFromLobby()) return;
            if (goldMinerPage == null)
            {
                // This independent canvas owns full-screen landscape and its own safe area.
                var root = new GameObject("Gold Miner page", typeof(RectTransform));
                root.transform.SetParent(transform, false);
                if (!TryInitializeGameRoot(root, () =>
                {
                    var page = root.AddComponent<GoldMinerPage>();
                    page.Initialize(ShowLobby, () => data.SoundEnabled, () => data.HapticsEnabled,
                        value => SetFeedbackSetting(true, value),
                        value => SetFeedbackSetting(false, value),
                        () => feedback.Land(false, false, data.HapticsEnabled));
                    page.Changed += RefreshGoldMinerRecord;
                    goldMinerPage = page;
                })) return;
            }
            activePage = Page.GoldMiner;
            frame.gameObject.SetActive(false);
            goldMinerPage.SetForeground(focused, paused);
            goldMinerPage.Enter();
        }

        private void RefreshGoldMinerRecord()
        {
            if (lobbyView == null) return;
            var progress = goldMinerPage != null ? goldMinerPage.GetProgressSnapshot() : null;
            if (progress == null)
            {
                if (goldMinerPreview == null)
                {
                    string ignored;
                    goldMinerPreview = new GoldMinerSaveStore(Application.persistentDataPath).Load(out ignored) ?? new GoldMinerRootSnapshot();
                }
                progress = goldMinerPreview;
            }
            var solo = progress.GetRecord(GoldMinerMode.Solo, GoldMinerBalanceProfile.Source);
            var coop = progress.GetRecord(GoldMinerMode.Coop, GoldMinerBalanceProfile.Source);
            if (solo.BestClearedLevel == 0 && coop.BestClearedLevel == 0) return;
            lobbyView.SetRecord("gold-miner", "原版纪录 · 单人 " + solo.BestClearedLevel + " 关 · 双人 " + coop.BestClearedLevel + "/30 关",
                "单人 " + solo.BestClearedLevel + " · 双人 " + coop.BestClearedLevel + "/30");
        }

        private void LeaveGoldMiner()
        {
            goldMinerPage?.Leave();
            frame.gameObject.SetActive(true);
        }
    }
}

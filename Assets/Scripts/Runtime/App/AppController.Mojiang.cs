using System;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    public sealed partial class AppController
    {
        private const string MojiangBridgeClass = "com.xanaduyonder.mojiang.MojiangBridge";
        private bool mojiangRunning;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private float nextMojiangStatusCheck;
#endif

        private static void AddMojiangPreview(Transform parent)
        {
            var frame = LobbyPreviews.RoundedLogoFrame(parent, "Mojiang");
            var icon = UiFactory.Rect(frame, "Mojiang original icon", 0, 0, 96, 96).gameObject.AddComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("Lobby/Icons/mojiang-logo");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        private void EnterMojiang()
        {
            if (!CanEnterFromLobby()) return;
            ResetBackExitConfirmation();
            feedback?.Stop();

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            mojiangRunning = true;
            SetExternalGameLobbyInput(false);
            try
            {
#if UNITY_IOS
                if (IOSWebGameBridge.Open("mojiang", true))
#else
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass(MojiangBridgeClass))
                if (bridge.CallStatic<bool>("open", activity))
#endif
                {
                    nextMojiangStatusCheck = Time.unscaledTime + .25f;
                    return;
                }
#if UNITY_IOS
                if (IOSWebGameBridge.GetLastError() == "mojiang_requires_ios_16_4")
                {
                    MojiangReturned(true, "四川麻将需要 iOS 16.4 或更新版本。");
                    return;
                }
#endif
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
#endif
            MojiangReturned(true);
        }

        private void CheckMojiangReturn()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (!mojiangRunning || !focused || paused || Time.unscaledTime < nextMojiangStatusCheck) return;
            nextMojiangStatusCheck = Time.unscaledTime + .25f;
            try
            {
                string error;
#if UNITY_IOS
                if (IOSWebGameBridge.IsRunning()) return;
                error = IOSWebGameBridge.GetLastError();
#else
                using (var bridge = new AndroidJavaClass(MojiangBridgeClass))
                {
                    if (bridge.CallStatic<bool>("isRunning")) return;
                    error = bridge.CallStatic<string>("getLastError");
                }
#endif
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("Mojiang: " + error);
                MojiangReturned(!string.IsNullOrEmpty(error));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                MojiangReturned(true);
            }
#endif
        }

        private void MojiangReturned(bool failed, string message = "四川麻将未能载入。请返回大厅后重试。")
        {
            mojiangRunning = false;
            SetExternalGameLobbyInput(true);
            if (failed)
                ShowInformation("暂时无法打开", message, "返回大厅", null);
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // The frozen game owns its score and retry actions throughout the sheet's lifetime.
    internal sealed class DialogScoreSheet : MonoBehaviour
    {
        private const int DesignWidth = 640;
        private Text warning;
        private Button retry;
        private Action<bool> fit;
        private string warningMessage = "";
        private bool canRetrySave;

        internal static RectTransform Open(RectTransform parent, string name, string title, Action inspect,
            Action retrySave, Action<DialogMetricTable> addMetrics, params (string label, Action invoke)[] buttons)
        {
            var overlay = DialogUi.ModalOverlay(parent, name);
            DialogOutsideTap.Bind(overlay, inspect);
            var body = DialogSheetLayout.Present(UiFactory.Rect(overlay.transform, "Score sheet content", 0, 0, DesignWidth, 380));
            var sheet = overlay.gameObject.AddComponent<DialogScoreSheet>();
            DialogSheetLayout.DrawSampledContent(body, scale => sheet.Draw(body, scale, title, retrySave, addMetrics, buttons));
            return overlay.rectTransform;
        }

        private void Draw(RectTransform body, int scale, string title, Action retrySave,
            Action<DialogMetricTable> addMetrics, (string label, Action invoke)[] buttons)
        {
            float inset = 36 * scale, column = DesignWidth * scale - 2 * inset;
            var heading = UiFactory.Label(body, title, inset, 18 * scale, column, 56 * scale, 30 * scale, UiFactory.Ink,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            GetComponent<DialogTypography>().SetHeading(heading);
            var metrics = new DialogMetricTable(body, inset, column, 24 * scale, 16 * scale, 8 * scale);
            addMetrics(metrics);
            var actions = new DialogActionGroup(body, inset, 0, column, DialogUi.ActionHeight * scale,
                12 * scale, fontSize: 25 * scale, unitScale: scale);
            for (int i = 0; i < buttons.Length; i++)
                actions.Add(buttons[i].label, DialogSheetLayout.AfterClose(body, buttons[i].invoke), i == 0);

            warning = UiFactory.Label(body, "", inset, 0, column, 0, 22 * scale, DialogUi.NoteInk);
            warning.horizontalOverflow = HorizontalWrapMode.Wrap;
            warning.supportRichText = false;
            retry = actions.Add("重试保存", retrySave);
            fit = hasWarning => metrics.FitCard(80 * scale, actions, hasWarning ? warning : null,
                unitScale: scale, visibleOnlyActions: true);
            RefreshWarning();
        }

        internal void SetWarning(string message, bool canRetry)
        {
            message = message ?? "";
            if (warningMessage == message && canRetrySave == canRetry) return;
            warningMessage = message;
            canRetrySave = canRetry;
            RefreshWarning();
        }

        private void RefreshWarning()
        {
            bool hasWarning = warningMessage.Length > 0;
            warning.text = warningMessage;
            warning.gameObject.SetActive(hasWarning);
            retry.gameObject.SetActive(canRetrySave);
            fit(hasWarning);
        }

        internal static void Close(ref RectTransform overlay)
        {
            if (overlay == null) return;
            DialogSheetLayout.Release(overlay.gameObject);
            overlay = null;
        }
    }
}

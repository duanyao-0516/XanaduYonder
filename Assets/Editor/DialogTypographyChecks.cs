using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Runtime;

namespace XanaduYonder.EditorTools
{
    internal static class DialogTypographyChecks
    {
        internal static void CheckReadingCard(Transform owner)
        {
            var reader = owner.GetComponentInChildren<DialogReadingArea>();
            var viewport = (RectTransform)reader.transform;
            var panel = (RectTransform)viewport.parent;
            var body = reader.GetComponentInChildren<Text>();
            var actions = panel.GetComponentsInChildren<Button>().Where(DialogActionGroup.Owns)
                .Select(button => (RectTransform)button.transform).ToArray();
            var type = reader.GetComponentInParent<DialogTypography>();
            var sheet = reader.GetComponentInParent<DialogSheetLayout>();
            if (sheet != null)
            {
                // A synchronous fixture can open this reader in the same frame as the previous sheet's close.
                DialogSheetGeometryChecks.CompleteRetiredSheets(owner);
                DialogSheetGeometryChecks.CompletePresentation(sheet.transform);
                Require(!sheet.IsPresenting && owner.GetComponentInParent<DialogOutsideTap>()?.WaitingForExit != true,
                    "Geometry is measured after the previous sheet releases its backdrop and this reader has opened.");
            }
            var canvas = (RectTransform)panel.GetComponentInParent<Canvas>().rootCanvas.transform;
            Vector2 originalSize = Vector2.zero;
            Rect[] originalActions = null;
            try
            {
                foreach (float scale in new[] { 1f, 1.6f, 1f })
                {
                    type.SetTextScale(scale);
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    float bodyBottom = -viewport.anchoredPosition.y + viewport.rect.height;
                    float firstTop = actions.Min(rect => -rect.anchoredPosition.y);
                    float lastBottom = actions.Max(rect => -rect.anchoredPosition.y + rect.rect.height);
                    float line = new TextGenerator().GetPreferredHeight("国", body.GetGenerationSettings(body.rectTransform.rect.size)) / body.pixelsPerUnit;
                    Require(viewport.rect.height + 1 >= line, "The reading viewport shows at least one complete line.");
                    var visibleSurface = sheet != null ? (RectTransform)sheet.transform : panel;
                    foreach (var rect in actions.Concat(new[] { visibleSurface }))
                    {
                        if (sheet != null && rect != visibleSurface)
                        {
                            sheet.Reveal(rect);
                            Canvas.ForceUpdateCanvases();
                        }
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (var corner in corners)
                        {
                            Vector2 point = canvas.InverseTransformPoint(corner);
                            Require(point.x >= canvas.rect.xMin - 1 && point.x <= canvas.rect.xMax + 1 &&
                                point.y >= canvas.rect.yMin - 1 && point.y <= canvas.rect.yMax + 1,
                                "The reading surface and each reachable action stay in the visible canvas: " + rect.name + " at " + point);
                        }
                    }
                    if (scale == 1)
                    {
                        var boxes = actions.Select(rect => new Rect(rect.anchoredPosition, rect.rect.size)).ToArray();
                        if (originalActions == null) { originalSize = panel.rect.size; originalActions = boxes; }
                        else Require(Vector2.Distance(originalSize, panel.rect.size) < 1 &&
                            boxes.Select((box, i) => Vector2.Distance(box.position, originalActions[i].position) < 1 &&
                                Vector2.Distance(box.size, originalActions[i].size) < 1).All(equal => equal),
                            "Returning to default text restores the card and every action's position and size.");
                    }
                    Require(viewport.rect.height <= Mathf.Ceil(body.preferredHeight) + 1 &&
                        firstTop > bodyBottom && firstTop - bodyBottom < panel.rect.width * .06f &&
                        lastBottom < panel.rect.height && panel.rect.height - lastBottom < panel.rect.width * .07f,
                        "The reading viewport fits the text and leaves one gap before the visible action group.");
                    var scroll = viewport.GetComponent<ScrollRect>();
                    if (body.preferredHeight <= viewport.rect.height + 1)
                    {
                        Require(scroll == null || !scroll.enabled, "All text is visible without scrolling.");
                        continue;
                    }
                    Require(scroll != null && scroll.enabled && scroll.vertical, "Long rules can scroll to their final line.");
                    scroll.verticalNormalizedPosition = 0;
                    Canvas.ForceUpdateCanvases();
                    var last = viewport.InverseTransformPoint(body.rectTransform.TransformPoint(body.rectTransform.rect.min));
                    Require(Mathf.Abs(last.y - viewport.rect.yMin) < 1,
                        "The last rule line reaches the reading viewport above the action buttons.");
                    scroll.verticalNormalizedPosition = 1;
                }
            }
            finally { type.SetTextScale(1); Canvas.ForceUpdateCanvases(); }
        }

        internal static void CheckCompactText(Transform owner, string messagePrefix, float unitScale = 1)
        {
            var type = owner.GetComponentInParent<DialogTypography>() ?? owner.GetComponentInChildren<DialogTypography>();
            var message = owner.GetComponentsInChildren<Text>().Single(t => t.text.StartsWith(messagePrefix, StringComparison.Ordinal));
            var panel = (RectTransform)message.transform.parent;
            var actions = panel.GetComponentsInChildren<Button>().Where(b => b.GetComponentInChildren<Text>() != null &&
                b.GetComponentInChildren<Text>().text != "×").ToArray();
            Canvas.ForceUpdateCanvases();
            int initialSize = message.fontSize;
            type.SetTextScale(1.6f);
            try
            {
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                float bottom = -message.rectTransform.anchoredPosition.y + message.rectTransform.rect.height;
                Require(message.fontSize >= initialSize * 1.45f &&
                    message.rectTransform.rect.height + 1 >= message.preferredHeight &&
                    message.rectTransform.rect.height <= message.preferredHeight + 5 * unitScale + 1,
                    "The real confirmation fits every line at 1.6× system text: " + messagePrefix);
                Require(actions.Length > 0 && actions.All(b =>
                {
                    var rect = (RectTransform)b.transform;
                    return -rect.anchoredPosition.y >= bottom + 12 * unitScale &&
                        -rect.anchoredPosition.y + rect.rect.height <= panel.rect.height - 12 * unitScale;
                }), "No scaled paragraph covers an operation: " + messagePrefix);
            }
            finally { type.SetTextScale(1); Canvas.ForceUpdateCanvases(); }
        }

        internal static void Run()
        {
            CheckMenuContrast();
            CheckDecisionReadingColumn();
            CheckWindow(new Vector2(720, 1320), 720);
            CheckWindow(new Vector2(540, 990), 540);
            CheckWindow(new Vector2(800, 360), 540);
        }

        private static void CheckDecisionReadingColumn()
        {
            var root = new GameObject("Decision text size check", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var bounds = (RectTransform)root.transform;
                bounds.sizeDelta = new Vector2(720, 1280);
                root.SetActive(false);
                var shade = UiFactory.Panel(bounds, "Backdrop", 0, 0, 720, 1280, DialogUi.Scrim, false);
                DialogTypography.Attach(shade);
                var type = shade.GetComponent<DialogTypography>();
                var panel = UiFactory.Panel(shade.transform, "Confirmation", 64, 390, 592, 370, DialogUi.Surface);
                var title = UiFactory.Label(panel.transform, "重新开始？", 90, 24, 412, 66, 32, UiFactory.Ink,
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                var body = UiFactory.Label(panel.transform, "重新开始会替换本局进度，最高纪录会保留。", 32, 112, 528, 156, 25,
                    UiFactory.Muted, TextAnchor.MiddleCenter);
                DialogTypography.AlignDecisionText(title, body);
                root.SetActive(true);
                foreach (float scale in new[] { 1f, 1.6f, 1f })
                {
                    type.SetTextScale(scale);
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    bool wrapped = body.cachedTextGenerator.lineCount > 1;
                    Require(wrapped == (scale > 1), "The actual explanation wraps only at large text.");
                    Require(body.alignment == (wrapped ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter) &&
                        title.alignment == body.alignment, "A short question keeps its original layout until the explanation wraps.");
                    var rect = title.rectTransform;
                    float first = rect.anchoredPosition.x;
                    Require(Mathf.Abs(first - (wrapped ? body.rectTransform.anchoredPosition.x : 90)) < .5f &&
                        Mathf.Abs(first + rect.rect.width - 502) < .5f,
                        "Wrapped copy shares the heading's left edge and preserves the trailing close-button clearance.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void CheckMenuContrast()
        {
            var root = new GameObject("Menu contrast", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var bounds = (RectTransform)root.transform;
                bounds.sizeDelta = new Vector2(720, 1320);
                var hud = UiFactory.Label(bounds, "局内状态", 0, 0, 200, 40, 22, UiFactory.Muted);
                var shade = UiFactory.Panel(bounds, "Menu contrast overlay", 0, 0, 720, 1320, DialogUi.Scrim, false);
                DialogTypography.Attach(shade);
                var surface = UiFactory.Panel(shade.transform, "Surface", 0, 0, 720, 860, DialogUi.Surface);
                var note = UiFactory.Label(surface.transform, "设置说明", 20, 60, 680, 60, 42, UiFactory.Muted);
                var art = UiFactory.Panel(surface.transform, "Custom artwork", 0, 700, 400, 60, UiFactory.Hex("F8E3BC"));
                var artworkCaption = UiFactory.Label(art.transform, "画面原注", 0, 0, 320, 40, 24, UiFactory.Muted);
                UiFactory.Label(surface.transform, "标题", 20, 0, 300, 60, 46, UiFactory.Ink, style: FontStyle.Bold);
                var row = DialogUi.Disclosure(surface.transform, "玩法", 20, 130, 680, 88, () => {}, description: "玩法说明");
                var off = DialogUi.SwitchRow(surface.transform, "声音", 20, 240, 680, 88, false, _ => {});
                var on = DialogUi.SwitchRow(surface.transform, "触感", 20, 350, 680, 88, true, _ => {});
                var secondary = DialogUi.ActionButton(surface.transform, "取消", 20, 460, 680, 80, () => {});
                var primary = DialogUi.ActionButton(surface.transform, "完成", 20, 550, 680, 80, () => {}, true);
                var destructive = DialogUi.ActionButton(surface.transform, "清空", 20, 640, 680, 80, () => {}, destructive: true);
                Canvas.ForceUpdateCanvases();
                CheckContrast(note.color, surface.color, 4.5f, "Standard sheet note");
                Require(Em(note) <= DialogTypography.Note + .01f && hud.color == UiFactory.Muted && artworkCaption.color == UiFactory.Muted,
                    "Menu notes keep their type size and leave gameplay and artwork colors intact");
                CheckControlContrast(row, row.transform.Find("Row description").GetComponent<Text>(), 4.5f);
                CheckControlContrast(row, row.transform.Find("Disclosure").GetComponent<Graphic>(), 3);
                foreach (var action in new[] { secondary, primary, destructive, off, on })
                    CheckControlContrast(action, action.GetComponentInChildren<Text>(), 4.5f);
                foreach (var toggle in new[] { off, on })
                {
                    var track = toggle.transform.Find("Switch track").GetComponent<Image>();
                    var thumb = track.transform.Find("Thumb").GetComponent<Image>();
                    CheckControlContrast(toggle, track, 3);
                    CheckContrast(thumb.color, track.color, 3, "Switch thumb on " + toggle.name);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        internal static void CheckControlContrast(Button control, Graphic foreground, float minimum)
        {
            var state = control.colors;
            foreach (var tint in new[] { state.normalColor, state.highlightedColor, state.pressedColor, state.selectedColor })
                CheckContrast(foreground.color, control.targetGraphic.color * tint * state.colorMultiplier, minimum, control.name + "/" + foreground.name);
        }

        internal static void CheckContrast(Color foreground, Color background, float minimum, string role)
        {
            float Luminance(Color color)
            {
                float Linear(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
                return .2126f * Linear(color.r) + .7152f * Linear(color.g) + .0722f * Linear(color.b);
            }
            Require(background.a >= .999f, role + " requires its composited opaque background for contrast measurement");
            float a = Luminance(Color.Lerp(background, foreground, foreground.a)), b = Luminance(background);
            float ratio = (Mathf.Max(a, b) + .05f) / (Mathf.Min(a, b) + .05f);
            Require(ratio >= minimum, role + " contrast " + ratio.ToString("F3") + " must reach " + minimum);
        }

        internal static void CheckProductionSheet(Button action, string heading, bool lobby = false)
        {
            Canvas.ForceUpdateCanvases();
            var sheet = action.GetComponentInParent<DialogSheetLayout>();
            var surface = (RectTransform)sheet.transform;
            var title = surface.GetComponentsInChildren<Text>().Single(label => label.text == heading);
            var caption = action.GetComponentInChildren<Text>();
            Require(Em(title) <= 15.6f && Em(caption) <= 13.6f, heading + " uses the shared mobile heading and action sizes");
            if (lobby) Require(caption.fontSize < 25, "The lobby primary action is smaller than its original 25-unit label");
            var content = (RectTransform)title.transform.parent;
            Require(Inset(content, title.rectTransform) >= 19.2f, heading + " keeps at least twenty logical units of title margin");
            Require(Length((RectTransform)action.transform, action.image.rectTransform.rect.height) >= 43,
                heading + " preserves the original 44-unit action target");
            var paired = surface.GetComponentsInChildren<DialogSwitch>()
                .Where(s => s.name == "声音" || s.name == "触感").ToArray();
            Require(paired.Length == 2, heading + " exposes both feedback controls");
            var type = surface.GetComponentInParent<DialogTypography>();
            var original = paired.Select(s => (RectTransform)s.transform).Select(r => r.rect.size).ToArray();
            var originalFonts = paired.Select(s => s.GetComponentInChildren<Text>().fontSize).ToArray();
            type.SetTextScale(1.6f);
            try
            {
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < paired.Length; i++)
                {
                    var label = paired[i].GetComponentInChildren<Text>();
                    var labelRect = label.rectTransform;
                    var track = (RectTransform)paired[i].transform.Find("Switch track");
                    // The chess footer can be outside the current ScrollRect viewport.
                    var generated = new TextGenerator();
                    generated.Populate(label.text, label.GetGenerationSettings(labelRect.rect.size));
                    Require(label.fontSize >= originalFonts[i] * 1.5f && labelRect.rect.width + .1f >= label.preferredWidth &&
                        generated.lineCount == 1, "At 1.6× the real feedback label fits on one line: " + label.text);
                    Require(labelRect.anchoredPosition.x >= 0 && labelRect.anchoredPosition.x + labelRect.rect.width < track.anchoredPosition.x &&
                        ((RectTransform)paired[i].transform).rect.size == original[i], "Large text leaves switch track and touch area intact: " + label.text);
                }
            }
            finally { type.SetTextScale(1); Canvas.ForceUpdateCanvases(); }
        }

        private static void CheckWindow(Vector2 size, float designWidth)
        {
            var window = new GameObject("Dialog typography fixture", typeof(RectTransform), typeof(Canvas));
            try
            {
                window.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)window.transform;
                root.sizeDelta = size;
                var hud = UiFactory.Label(root, "积分 128", 0, 0, 240, 70, 43, UiFactory.Ink);
                var shade = UiFactory.Panel(root, "Type fixture", 0, 0, size.x, size.y, DialogUi.Scrim, false);
                DialogTypography.Attach(shade);
                var surface = UiFactory.Rect(shade.transform, "Surface", 0, 0, designWidth, 590);
                var body = UiFactory.Rect(surface, "Sheet content", 0, 0, designWidth, 590);
                DialogSheetLayout.Attach(surface, body, designWidth, 590);
                var title = UiFactory.Label(body, "对局设置", 8, 12, designWidth - 16, 72, 38, UiFactory.Ink,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                var reading = UiFactory.Label(body, "这里显示当前对局的说明。", 6, 100, designWidth - 12, 78, 35, UiFactory.Ink, TextAnchor.UpperLeft);
                var note = UiFactory.Label(body, "设置会自动保存", 30, 173, designWidth - 60, 32, 29, UiFactory.Muted, TextAnchor.MiddleLeft);
                float target = 44 * designWidth / 360;
                var toggle = DialogUi.SwitchRow(body, "声音", 26, 205, designWidth - 52, target, true, _ => {}, fontSize: 33);
                var primary = DialogUi.ActionButton(body, "完成", 26, 325, designWidth - 52, target, () => {}, true, fontSize: 33);
                Canvas.ForceUpdateCanvases();
                Require(Em(title) <= 15.6f && Em(reading) <= 13.6f, "Sheet heading and wide paragraph respect their individual type limits");
                Require(Em(note) <= 12.6f, "Secondary instructions retain their own smaller size");
                Require(Inset(body, title.rectTransform) >= 19.2f && Inset(body, reading.rectTransform) >= 15.2f,
                    "Full-width headings and paragraphs preserve both inner margins");
                foreach (var control in new[] { toggle, primary })
                {
                    var rect = (RectTransform)control.transform;
                    var label = control.GetComponentInChildren<Text>();
                    Require(Em(label) <= 13.6f && (!label.resizeTextForBestFit || label.resizeTextMaxSize <= label.fontSize),
                        "Best fit cannot enlarge a switch or button above its action size");
                    Require(Mathf.Abs(Length(rect, rect.rect.height) - 44) <= 1,
                        "Typography preserves authored button and switch hit targets through layout scaling");
                }
                Require(Inset((RectTransform)primary.transform, primary.GetComponentInChildren<Text>().rectTransform) >= 7.2f,
                    "Primary action labels keep space inside their touch targets");
                if (size.x > size.y) Require(body.GetComponentInParent<ScrollRect>()?.enabled == true,
                    "A short landscape menu scrolls to its original-size actions");
                var oldTitle = title.fontSize;
                var message = DialogUi.ScrollText(body, "使用较小字号时，两行说明完整显示。", 38, 430, designWidth * .6f,
                    designWidth * .145f, 42, fitHeight: true);
                var viewport = (RectTransform)message.transform.parent;
                Canvas.ForceUpdateCanvases();
                Require(Em(message) <= 13.6f && Mathf.Abs(viewport.rect.height - Mathf.Ceil(message.preferredHeight)) <= 1,
                    "The first reading area measures the capped font before positioning its footer");
                float reserved = viewport.rect.height;
                message.text = string.Concat(Enumerable.Repeat("A translated explanation with additional detail. ", 9));
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                var textScroll = viewport.GetComponent<ScrollRect>();
                Require(textScroll != null && textScroll.enabled && textScroll.content.rect.height > reserved &&
                    Mathf.Abs(viewport.rect.height - reserved) <= 1,
                    "Longer localized text scrolls inside the original reading space and keeps the actions reachable");
                var rebuilt = UiFactory.Label(body, "新说明", 6, 465, designWidth - 12, 68, 35, UiFactory.Ink, TextAnchor.UpperLeft);
                Canvas.ForceUpdateCanvases();
                Require(Em(rebuilt) <= 13.6f, "A label created after first presentation receives the same typography");
                rebuilt.text = "A longer translated description of the same settings";
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                Require(Em(rebuilt) <= 13.6f && title.fontSize == oldTitle && hud.fontSize == 43,
                    "Changing language or rendering repeatedly preserves existing type sizes and unrelated gameplay text");
                var type = shade.GetComponent<DialogTypography>();
                var originalActionSize = primary.GetComponentInChildren<Text>().fontSize;
                var originalActionTop = primary.transform.localPosition.y;
                reading.text = string.Concat(Enumerable.Repeat("可访问性说明文字。", 14));
                type.SetTextScale(1.6f);
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                Require(title.fontSize >= oldTitle * 1.5f && primary.GetComponentInChildren<Text>().fontSize >= originalActionSize * 1.5f,
                    "A larger system text scale increases heading and action fonts exactly once");
                Require(reading.rectTransform.rect.height + 1 >= reading.preferredHeight &&
                    primary.transform.localPosition.y < originalActionTop && hud.fontSize == 43,
                    "Wrapped reading rows grow and later actions move down without changing the gameplay HUD");
                type.SetTextScale(1);
                Canvas.ForceUpdateCanvases();
                Require(title.fontSize == oldTitle && Mathf.Abs(primary.transform.localPosition.y - originalActionTop) < 1,
                    "Restoring the default text scale restores the original menu geometry");
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        private static float Inset(RectTransform parent, RectTransform child)
        {
            var bounds = child.rect;
            float left = parent.InverseTransformPoint(child.TransformPoint(bounds.xMin, bounds.center.y, 0)).x;
            float right = parent.InverseTransformPoint(child.TransformPoint(bounds.xMax, bounds.center.y, 0)).x;
            return Length(parent, Mathf.Min(left - parent.rect.xMin, parent.rect.xMax - right));
        }

        private static float Em(Text label) => Length(label.rectTransform, label.fontSize);
        private static float Length(RectTransform owner, float localUnits)
        {
            var root = (RectTransform)owner.GetComponentInParent<Canvas>().rootCanvas.transform;
            float factor = root.InverseTransformVector(owner.TransformVector(Vector3.up)).magnitude;
            return localUnits * factor * 360 / Mathf.Min(root.rect.width, root.rect.height);
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }
    }
}

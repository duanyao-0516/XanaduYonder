using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Idiom;

namespace XanaduYonder.Runtime.Idiom
{
    internal sealed partial class IdiomPage
    {
        private Text dialogNotice;

        private RectTransform Dialog(string title, float height, Action back)
        {
            return DialogSheetLayout.Present(OpenDialog(title, height, back, false));
        }

        private RectTransform OpenDialog(string title, float height, Action back, bool settings, bool rules = false)
        {
            Save(); HideKeyboard(); Suspend();
            CloseDialog();
            var panel = (settings ? openSheet : openModal)(title, height, ReturnFromDialog);
            modalOpen = true; modalBack = back;
            dialogNotice = null;
            foreach (var text in panel.GetComponentsInChildren<Text>()) text.supportRichText = false;
            if (!settings && !rules) UiFactory.CircleButton(panel, UiIconKind.Close, panel.rect.width - 72, 43, 48, ReturnFromDialog);
            return panel;
        }

        private void CloseDialog()
        {
            if (modalOpen) closeModal();
            modalOpen = false; modalBack = null;
            dialogNotice = null;
        }

        private void ReturnFromDialog()
        {
            if (!modalOpen) return;
            var back = modalBack;
            CloseDialog();
            if (visible) back?.Invoke();
        }

        private void RequestHint()
        {
            if (!AcceptsInput || !Game.IsStarted || Game.IsEnded) return;
            if (Game.HintQuotaExhausted)
            {
                Game.Surrender(); Save(); Refresh(); Changed?.Invoke(); CheckEndState(); return;
            }
            var candidate = Game.RequestHint();
            if (candidate == null)
            {
                inlineError.text = "暂时没有可用提示，试试自己接一个词。";
                CheckEndState(); return;
            }
            Save(); Refresh(); Changed?.Invoke();
            if (Game.IsEnded) ShowSummary(); else ShowHint(candidate);
        }

        private void ShowHint(IdiomHint candidate)
        {
            if (candidate == null || Game == null || Game.IsEnded) return;
            var hintCount = IsLocal ? Game.HintCountFor(Game.NextActor) : Game.HintCount;
            var panel = Dialog((IsLocal ? TurnName + " · " : "本轮") + "第 " + hintCount + " 次提示", 282 + candidate.EntryIds.Count * 98, null);
            DialogUi.AlignReadingTitle(panel);
            IdiomUi.Label(panel, hintCount >= 3 ? "最后一次提示，仍可选词继续。" : "点选填入，或先看看释义。", 32, 104, 532, 44, 23, UiFactory.Muted);
            for (var i = 0; i < candidate.EntryIds.Count; i++)
            {
                var id = candidate.EntryIds[i];
                IdiomEntry entry;
                if (!lexicon.TryGetById(id, out entry)) continue;
                var y = 162 + i * 98;
                var row = DialogCorners.Panel(panel, "Hint candidate row", 32, y, 532, 84, DialogUi.Row, DialogCorners.Row);
                var word = DialogCorners.Panel(row.transform, entry.Word, 0, 0, 410, 84, DialogUi.Row, DialogCorners.Row);
                var choose = DialogUi.MenuButton(word, () =>
                {
                    CloseDialog(); SetDraft(entry.Word); draftDirty = true;
                    Save(); Refresh(); input.ActivateInputField();
                });
                IdiomUi.Label(choose.transform, entry.Word, 18, 1, 378, 48, 30, UiFactory.Ink, bold: true);
                IdiomUi.Label(choose.transform, IdiomDefinitionText.CompactPinyin(entry.Pinyin), 18, 48, 378, 30, 19, UiFactory.Accent);
                MenuAccessibilityDetails.Set(choose, entry.Word, "填入输入框", false);
                var meaning = DialogCorners.Panel(row.transform, "释义", 414, 0, 118, 84, DialogUi.Row, DialogCorners.Row);
                var explain = DialogUi.MenuButton(meaning, () => ShowDefinition(id, () => ShowHint(candidate), null));
                IdiomUi.Label(explain.transform, "释义", 0, 0, 118, 84, DialogTypography.FitSize(row.transform, 23, DialogTypography.Action),
                    UiFactory.Accent, TextAnchor.MiddleCenter);
                MenuAccessibilityDetails.Set(explain, "查看" + entry.Word + "的释义", "", false);
                UiFactory.Panel(row.transform, "Hint action divider", 411, 20, 2, 44, DialogUi.Secondary, false).raycastTarget = false;
            }
            DialogUi.ActionButton(panel, "先想一想", 32, panel.rect.height - 86, 532, 62, ReturnFromDialog);
        }

        private void ShowSummary()
        {
            if (Game == null || !Game.IsEnded || !visible) return;
            announcedResults.Add(Game);
            var candidate = Game.EndReason == IdiomEndReason.HintLimit ? Game.CurrentHint : null;
            var panel = Dialog("本轮回顾", candidate == null ? 490 : 478 + candidate.EntryIds.Count * 82, null);
            DialogUi.AlignReadingTitle(panel);
            var scores = new DialogMetricTable(panel, 32, 532);
            scores.Add("接成成语", CompletedCount + " 个");
            if (IsLocal)
            {
                scores.Add("左方", Game.LeftCount + " 个");
                scores.Add("右方", Game.RightCount + " 个");
            }
            var encouragement = CompletedCount == 0 ? "这次先认识几个新成语，下轮再试试。" :
                "把新认识的词收进生词本，\n下次又能多接几个。";
            if (IsLocal && Game.EndReason == IdiomEndReason.HintLimit)
                encouragement = TurnName + "的第 3 次提示已送达。\n一起把新成语收进生词本吧。";
            if (Game.EndReason == IdiomEndReason.RecommendationExhausted)
                encouragement = "这一轮适合的词先接到这里。\n一起回顾收获，下次再来相遇。";
            if (Game.EndReason == IdiomEndReason.Surrendered)
                encouragement = (IsLocal ? TurnName + "选择认输，" + (Game.NextActor == IdiomActor.Left ? "右方" : "左方") + "获胜。" : "你选择认输，APP 获胜。") + "\n一起回顾学到的成语吧。";
            if (Game.EndReason == IdiomEndReason.PlayerNoMoves || Game.EndReason == IdiomEndReason.AppNoMoves || Game.EndReason == IdiomEndReason.DictionaryExhausted)
                encouragement = (IsLocal ? TurnName + "已没有可接的成语，" + (Game.NextActor == IdiomActor.Left ? "右方" : "左方") + "获胜。" :
                    Game.NextActor == IdiomActor.App ? "APP 已没有可接的成语，你赢了。" : "你已没有可接的成语，APP 获胜。") + "\n一起回顾学到的成语吧。";
            if (ActiveSave.NewBestInRun) encouragement = "新纪录！ " + encouragement;
            var note = IdiomUi.Label(panel, encouragement, 32, 0, 532, 80, 23, UiFactory.Muted);
            RectTransform words = null;
            if (candidate != null)
            {
                words = UiFactory.Rect(panel, "Review words", 32, 0, 532, candidate.EntryIds.Count * 82);
                for (var i = 0; i < candidate.EntryIds.Count; i++)
                {
                    var id = candidate.EntryIds[i];
                    IdiomEntry entry;
                    if (!lexicon.TryGetById(id, out entry)) continue;
                    var surface = DialogCorners.Panel(words, entry.Word, 0, i * 82, 532, 72, DialogUi.Row, DialogCorners.Row);
                    var row = DialogUi.MenuButton(surface, () => ShowDefinition(id, ShowSummary, null));
                    MenuAccessibilityDetails.Set(row, entry.Word, "查看释义", false);
                    IdiomUi.Label(row.transform, entry.Word, 18, 0, 300, 42, 28, UiFactory.Ink, bold: true);
                    IdiomUi.Label(row.transform, IdiomDefinitionText.CompactPinyin(entry.Pinyin), 18, 39, 420, 28, 18, UiFactory.Accent);
                    IdiomUi.Label(row.transform, "释义 ›", 414, 14, 100, 42, 20, UiFactory.Accent, TextAnchor.MiddleRight);
                }
            }
            var actions = new DialogActionGroup(panel, 32, 0, 532, 76, columns: 3);
            actions.Add("再来一局", () => { CloseDialog(); Restart(); }, true);
            actions.Add("生词本", () => OpenNotebook(true));
            actions.Add("回看本轮", ReturnFromDialog);
            scores.FitCard(110, actions, note, words);
        }

        private void ShowDefinition(string id, Action back, IdiomNotebookItem saved, bool expanded = false)
        {
            if (!visible || !loaded) return;
            IdiomEntry entry;
            lexicon.TryGetById(id, out entry);
            IdiomDefinition definition;
            string detailError;
            var found = loader.TryGetDefinition(id, out definition, out detailError);
            if (saved != null && found && definition.SenseId != saved.SenseId) found = false;
            var word = saved != null ? saved.Word : entry == null ? id : entry.Word;
            var pinyin = saved != null ? saved.Pinyin : entry == null ? "" : entry.Pinyin;
            if (found) { word = definition.Word; pinyin = definition.Pinyin; }
            if ((found || saved != null) && entry != null && Game != null) Game.RecordDefinitionViewed(id);
            var panel = Dialog(word, Mathf.Clamp(root.rect.height * .74f, 680, 1000), back);
            DialogUi.AlignReadingTitle(panel);
            var pinyinCaption = found ? IdiomDefinitionText.PinyinCaption(definition) : IdiomDefinitionText.CompactPinyin(pinyin);
            IdiomUi.Label(panel, pinyinCaption, 32, 104, 532, 42, 25, UiFactory.Accent, TextAnchor.MiddleLeft);
            var added = FindNotebookItem(id) != null;
            var canRemove = added;
            var text = found ? DefinitionText(definition, expanded) : saved != null ?
                "已保存的释义\n" + saved.Meaning + "\n\n当前资料暂不可用，仍为你保留加入时的内容。" :
                "详情暂不可用。\n请重试，接龙进度不会受影响。";
            var longStories = found && IdiomDefinitionText.HasLongStories(definition);
            const float actionHeight = 64, gap = 12;
            int count = 2 + (longStories || !found ? 1 : 0) + (canRemove ? 1 : 0);
            float footerHeight = count * actionHeight + (count - 1) * gap + 62;
            float textHeight = ScrollDefinition(panel, text, Mathf.Max(1, panel.rect.height - 184 - footerHeight));
            float footerTop = 184 + textHeight;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, footerTop + footerHeight);
            var actions = new DialogActionGroup(panel, 32, footerTop, 532, actionHeight, gap, fontSize: 23);
            if (longStories)
                actions.Add(expanded ? "收起长典故" : "展开典故",
                    () => ShowDefinition(id, back, saved, !expanded));
            else if (!found)
                actions.Add("重新读取资料",
                    () => ShowDefinition(id, back, saved, expanded));
            var add = actions.Add(added ? "我记住了" : "加入生词本", () =>
            {
                if (store == null || !store.CanWrite || notebook == null)
                {
                    ConfirmNotebookRecovery(() => ShowDefinition(id, back, saved, expanded)); return;
                }
                if (added)
                {
                    if (entry == null) return;
                    var remembered = CopyNotebook();
                    remembered.Entries.RemoveAll(item => item.Id == id);
                    if (SaveNotebook(remembered, () => learning.Remember(id)))
                    {
                        setStatus("已记住“" + word + "”，今后也会出现在熟悉词中。");
                        ReturnFromDialog(); RefreshNotebook();
                    }
                    return;
                }
                if (!found || definition == null) return;
                var updated = CopyNotebook();
                var addedAt = UtcNow();
                updated.Entries.Add(new IdiomNotebookItem
                {
                    Id = definition.Id, SenseId = definition.SenseId, Word = definition.Word, Pinyin = definition.Pinyin,
                    Meaning = DefinitionText(definition, true), DictionaryVersion = lexicon.Version,
                    AddedAt = addedAt
                });
                if (SaveNotebook(updated, () => learning.AddNotebook(id, addedAt))) ShowDefinition(id, back, saved, expanded);
            }, true);
            add.interactable = added ? entry != null : found;
            actions.Add("复制成语", () =>
            {
                GUIUtility.systemCopyBuffer = word; setStatus("已复制“" + word + "”。");
            });
            if (canRemove)
                actions.Add("移出生词本", () =>
                {
                    if (notebook == null || store == null || !store.CanWrite)
                    {
                        ConfirmNotebookRecovery(() => ShowDefinition(id, back, saved, expanded)); return;
                    }
                    var updated = CopyNotebook();
                    updated.Entries.RemoveAll(item => item.Id == id);
                    if (SaveNotebook(updated, () => learning.RemoveNotebook(id))) { ReturnFromDialog(); RefreshNotebook(); }
                });
            var source = found ? (definition.Sources != null ? "各词库原文分别列示" : definition.SourceLabel) : saved != null ? "显示加入生词本时保存的资料" : "本地离线资料";
            var sourceLabel = IdiomUi.Label(panel, source, 32, panel.rect.height - 48, 532, 32, 16, UiFactory.Muted, TextAnchor.MiddleLeft);
            sourceLabel.verticalOverflow = VerticalWrapMode.Truncate;
            dialogNotice = sourceLabel;
        }

        private static string DefinitionText(IdiomDefinition definition, bool expanded)
        { return IdiomDefinitionText.Format(definition, expanded); }

        private static float ScrollDefinition(Transform panel, string text, float height)
        {
            RectTransform viewport, content;
            IdiomUi.Scroll(panel, "Scrollable explanation", out viewport, out content);
            IdiomUi.Place(viewport, 32, 164, 532, height);
            IdiomUi.Place(content, 0, 0, 532, height);
            var paragraphs = content.gameObject.AddComponent<DialogParagraphLayout>();
            paragraphs.childControlHeight = true;
            paragraphs.childForceExpandHeight = false;
            paragraphs.padding.bottom = 4;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var segment in IdiomDefinitionText.DisplaySegments(text))
                IdiomUi.Label(content, segment, 0, 0, 532, 1, DialogTypography.FitSize(content, 24, DialogTypography.Body), UiFactory.Ink, TextAnchor.UpperLeft);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float needed = Mathf.Ceil(LayoutUtility.GetPreferredHeight(content));
            float visible = Mathf.Clamp(needed, 1, height);
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visible);
            viewport.GetComponent<ScrollRect>().vertical = needed > visible;
            return visible;
        }

        private void ShowMenu()
        {
            var panel = OpenDialog("成语接龙 · 设置", 640, null, true);
            var sections = new DialogSheetSections(panel);
            sections.Heading("输入与显示");
            sections.Switch("发送后收起键盘", data == null || data.CloseKeyboardAfterSend, value =>
            {
                data.CloseKeyboardAfterSend = value; Save();
            }, data != null);
            sections.Switch("是否显示拼音", data != null && data.ShowPinyin, value =>
            {
                data.ShowPinyin = value; Save(); Refresh();
            }, data != null);
            sections.Switch("双人对战发送固定右侧", data == null || data.FixedLocalActionSides, value =>
            {
                data.FixedLocalActionSides = value; Save(); Refresh();
            }, data != null);

            sections.Heading("对局管理");
            sections.Body("结束本轮后仍可回顾。开启新局会替换本局进度，最佳记录与生词本会保留。");
            Action cancelPending = null;
            void ConfirmInline(string title, string confirm, bool enabled, Action next)
            {
                float top = sections.Reserve(88);
                var confirmActions = new DialogActionGroup(panel, sections.Inset, top, sections.Width, 88, columns: 2);
                Button open = null, cancel = null, apply = null;
                void Pending(bool pending)
                {
                    open.gameObject.SetActive(!pending);
                    cancel.gameObject.SetActive(pending);
                    apply.gameObject.SetActive(pending);
                }
                open = DialogUi.ActionButton(panel, title, sections.Inset, top, sections.Width, 88, () =>
                {
                    cancelPending?.Invoke();
                    Pending(true);
                    cancelPending = () => Pending(false);
                    if (UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject == null)
                        cancel.Select();
                });
                open.interactable = enabled;
                cancel = confirmActions.Add("取消", () =>
                {
                    Pending(false); cancelPending = null;
                });
                apply = confirmActions.Add(confirm,
                    DialogSheetLayout.AfterClose(panel, () => { CloseDialog(); next(); }), true);
                Pending(false);
            }
            bool active = Game != null && Game.IsStarted && !Game.IsEnded;
            ConfirmInline("结束本轮", "回顾本轮", active, () =>
            {
                Game.Finish(); Save(); Refresh(); Changed?.Invoke(); ShowSummary();
            });
            if (active) ConfirmInline("新一局", "确认新一局", true, ResetMode);
            else sections.Action("新一局", DialogSheetLayout.AfterClose(panel, () => { CloseDialog(); ResetMode(); }), enabled: Game != null);
            if (Game != null && store != null && store.NeedsRecovery)
            {
                sections.Body("恢复保存时会把旧档保留为诊断备份，再保存所有模式的进度与生词本。");
                ConfirmInline("保留旧档，保存当前进度", "保留并保存", true, () => RecoverCurrentGame());
            }
            sections.Heading("玩法说明");
            sections.Body(HelpText);
            sections.Action("继续", DialogSheetLayout.AfterClose(panel, ReturnFromDialog), true);
            sections.Finish();
        }

        private const string HelpText = "同字：上一词末字，接下一词首字。\n同音：首尾读音相同即可，声调不限。\n\n" +
                "人机对战可选机器或你先开始；双人本地对战可选左方或右方先开始，之后轮流接词。双方本局用过的成语都不能重复。\n\n" +
                "提示一直免费。每回合给一组，查看同组不重复计次。人机模式你有 3 次；双人模式双方各 3 次。第 3 次提示后仍可选词继续，提示用尽后按钮变为“认输”。除了主动认输或结束本轮，只有完整词库没有未用过的合法接法时，才会自动结算。\n\n" +
                "人机模式统计你接出的成语；双人模式统计总数和双方各自的数量。没有倒计时，也没有错误次数限制。\n\n" +
                "点开成语查看各词库的原拼音、释义和典故，加入生词本。APP 会适时带你复习生词。\n\n" +
                "人机对战中，生词本外独立接出的词会进入个人熟悉词；本回合提示过或查看过释义的词不算独立输入。生词仍由你点击“我记住了”确认。双人不会积累个人熟悉词。\n\n" +
                "生词本中的“我记住了”会把词转为熟悉词；单纯移出只取消收藏。四种对局各自续玩，生词本共用。";

        private void ShowHelp(Action back)
        {
            var panel = DialogSheetLayout.Present(OpenDialog("成语接龙 · 玩法", 750, back, false, rules: true));
            DialogUi.AlignReadingTitle(panel);
            var body = DialogUi.ScrollText(panel, HelpText, 32, 116, 532, panel.rect.height - 218, 24);
            DialogReadingHeader.Attach(panel, body);
            DialogUi.ActionButton(panel, "知道了", 32, panel.rect.height - 84, 532, 62, ReturnFromDialog, true);
        }

        private void Confirm(string title, string message, string action, Action confirmed, Action cancelled, bool destructive = false)
        {
            var panel = OpenDialog(title, 340, cancelled, false);
            var body = IdiomUi.Label(panel, message, 32, 110, 532, 1,
                DialogTypography.FitSize(panel, 25, DialogTypography.Note), UiFactory.Muted, TextAnchor.MiddleCenter);
            DialogTypography.AlignDecisionText(panel.GetComponentInChildren<Text>(true), body);
            var actions = new DialogActionGroup(panel, 32, 0, 532, 70, 16, columns: 2);
            actions.Add("取消", ReturnFromDialog);
            actions.Add(action, () => { CloseDialog(); confirmed(); }, true, destructive: destructive);
            DialogCompactTextLayout.Fit(panel, new[] { body }, actions);
        }

        private void Restart() { RestartWithReturn(null); }

        private void RestartWithReturn(Action back)
        {
            if (Game == null) return;
            if (Game.IsStarted && !Game.IsEnded)
            {
                Confirm("开始新的一局？", "当前这一局将结束，\n最佳记录和生词本会保留。", "新一局", ResetMode, back, destructive: true);
            }
            else ResetMode();
        }

        private void ResetMode()
        {
            HideKeyboard(); Suspend();
            var mode = data.ActiveMode;
            var replacement = NewMode(mode, data.ActiveMatchKind); replacement.Best = ActiveSave.Best;
            announcedResults.Remove(Game);
            if (IsLocal)
            {
                if (mode == IdiomMode.SameCharacter)
                { data.LocalCharacter = replacement; localCharacterGame = RestoreGame(replacement.Game); }
                else { data.LocalSound = replacement; localSoundGame = RestoreGame(replacement.Game); }
            }
            else if (mode == IdiomMode.SameCharacter)
            {
                data.Character = replacement; characterGame = RestoreGame(replacement.Game);
            }
            else { data.Sound = replacement; soundGame = RestoreGame(replacement.Game); }
            chatOffsets[ActiveSlot] = 0; inlineError.text = "";
            newReplies.gameObject.SetActive(false);
            Save(); Refresh(true); Changed?.Invoke();
        }

        private void ConfirmGameRecovery()
        {
            Confirm("保留旧档，重新开始？", "原文件先保留为诊断备份。\n所有接龙模式、生词本与\n个人学习记录将重新创建。", "重新开始", () =>
            {
                string error;
                if (!store.TryResetProtected(out error))
                {
                    saveError = "旧档暂未能归档，原文件仍保留，请稍后重试。";
                    setStatus(saveError); Refresh(); return;
                }
                data = NewSave(); RestoreGames(); notebook = data.Notebook; RebuildNotebookItems(); announcedResults.Clear();
                notebookError = null;
                saveError = null; saveFailed = false; initialWarning = null;
                Save(); Refresh(true); Changed?.Invoke();
            }, null);
        }

        private void ConfirmCurrentGameRecoveryWithReturn(Action back)
        {
            Confirm("恢复保存当前进度？", "旧文件先保留为诊断备份，\n再保存所有模式的当前进度。\n生词本不受影响。", "保留并保存", () =>
            {
                if (RecoverCurrentGame()) back?.Invoke();
            }, back);
        }

        private bool RecoverCurrentGame()
        {
            if (!store.TryResetProtected(out var error))
            {
                saveError = error ?? "旧档暂未能归档，请重试。";
                setStatus(saveError); Refresh(); return false;
            }
            initialWarning = null;
            Save(); Refresh(); Changed?.Invoke(); return true;
        }

        private void OpenNotebook(bool fromSummary)
        {
            if (!loaded || !visible) return;
            Save(); HideKeyboard(); Suspend(); CloseDialog();
            if (Game != null) chatOffsets[ActiveSlot] = chat.Offset;
            notebookFromSummary = fromSummary; notebookVisible = true;
            Refresh();
            if (notebook == null) ConfirmNotebookRecovery(null);
        }

        private void ReturnFromNotebook()
        {
            if (!notebookVisible) return;
            var summary = notebookFromSummary;
            notebookVisible = false; notebookFromSummary = false;
            Refresh();
            if (Game != null) chat.SetOffset(chatOffsets[ActiveSlot]);
            if (summary) ShowSummary();
        }

        private void RebuildNotebookItems()
        {
            notebookItems.Clear();
            if (notebook != null && notebook.Entries != null) notebookItems.AddRange(notebook.Entries);
            notebookItems.Sort((a, b) =>
            {
                var order = b.AddedAt.CompareTo(a.AddedAt);
                return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        private void RefreshNotebook()
        {
            bookCount.text = notebook == null ? "暂不可读取" : "已收录 " + notebookItems.Count + " 个";
            bookEmpty.gameObject.SetActive(notebookItems.Count == 0);
            bookEmpty.text = notebook == null ? "生词本暂不可读取，\n原文件已为你保留。" : "点开成语，加入想记住的词。";
            bookList.SetCount(notebookItems.Count, false);
            notebookRecovery.gameObject.SetActive(notebook == null || store != null && store.NeedsRecovery);
            IdiomUi.Caption(notebookRecovery, notebook == null ? "保留旧档，重新创建" : "保留旧档，保存当前生词本");
            layoutHeight = -1;
            Layout();
        }

        private IdiomNotebookItem FindNotebookItem(string id)
        {
            if (notebook != null && notebook.Entries != null)
                foreach (var item in notebook.Entries) if (item.Id == id) return item;
            return null;
        }

        private IdiomNotebookData CopyNotebook()
        {
            return new IdiomNotebookData { Entries = new List<IdiomNotebookItem>(notebook.Entries) };
        }

        private bool SaveNotebook(IdiomNotebookData proposed, Action updateLearning)
        {
            // Persist notebook, learner and all four games together; failed edits
            // roll back the same profile instance shared by every live game.
            CaptureSave();
            var previousProfile = learning.GetSnapshot();
            updateLearning();
            data.Profile = learning.GetSnapshot();
            data.Notebook = proposed;
            string error;
            if (!store.TrySave(data, out error))
            {
                learning.ReplaceSnapshot(previousProfile);
                data.Profile = previousProfile;
                data.Notebook = notebook;
                notebookError = error ?? "生词本暂未保存，请重试。"; setStatus(notebookError);
                if (dialogNotice != null) { dialogNotice.text = notebookError; dialogNotice.color = UiFactory.Hex("9B5143"); }
                if (notebookVisible) RefreshNotebook();
                Debug.LogWarning("XanaduYonder idiom notebook save failed: " + error);
                return false;
            }
            notebook = proposed; notebookError = null; saveError = null; saveFailed = false; draftDirty = false;
            RebuildNotebookItems();
            if (notebookVisible) RefreshNotebook();
            setStatus(saveError ?? "生词本已保存。");
            return true;
        }

        private void ConfirmNotebookRecovery(Action back)
        {
            if (store == null) return;
            if (data == null) ConfirmGameRecovery();
            else ConfirmCurrentGameRecoveryWithReturn(back);
        }
    }
}

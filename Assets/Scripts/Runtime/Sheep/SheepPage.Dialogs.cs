using System;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Sheep;

namespace XanaduYonder.Runtime.Sheep
{
    internal sealed partial class SheepPage
    {
        private const float ReadingInset = DialogTypography.ReadingInset * 2;

        private static string DifficultyName(SheepDifficulty difficulty)
        {
            switch (difficulty) { case SheepDifficulty.Easy: return "简单"; case SheepDifficulty.Hard: return "困难";
                case SheepDifficulty.Extreme: return "超难"; default: return "正常"; }
        }

        private enum ModeDetails { None, ChallengeSave, EndlessSave, ReplaceChallenge, ReplaceEndless, Difficulty, Settings }

        private void ShowModes() => ShowModeSheet(requireChoice: false);

        private void ShowModeSheet(bool requireChoice)
        {
            Suspend(); Save();
            var panel = openSheet("旸了个旸 · 选择模式", 620, returnLobby);
            panel.GetComponentInParent<DialogOutsideTap>().DismissOnBackdrop = !requireChoice;
            bool hasChallenge = data.Challenge != null && new SheepGame(data.Challenge).Phase != SheepPhase.Won;
            bool hasEndless = data.Endless != null;
            Draw(ModeDetails.None);

            void Draw(ModeDetails details)
            {
                // Keep the title, viewport and backdrop alive as rows expand in place.
                for (int i = panel.childCount - 1; i >= 1; i--)
                {
                    var row = panel.GetChild(i).gameObject;
                    row.SetActive(false);
                    row.transform.SetParent(null, false);
                    Destroy(row);
                }
                var rows = new DialogSheetSections(panel);
                RectTransform expandedRow = null;

                void ModeRow(string title, string description, Action select, bool expanded)
                {
                    const int size = 23;
                    const float height = 98;
                    float padding = DialogUi.DisclosureInset(rows.Width, size);
                    var row = DialogUi.Disclosure(panel, title, rows.Inset - padding, rows.Reserve(height),
                        rows.Width + 2 * padding, height, select, size, description: description);
                    if (expanded) expandedRow = (RectTransform)row.transform;
                }
                void Collapse() => Draw(ModeDetails.None);
                Action startChallenge = AfterMenu(panel, () => Begin(SheepMode.Challenge, data.Preferences.DefaultDifficulty));
                Action startEndless = AfterMenu(panel, () => Begin(SheepMode.Endless, SheepDifficulty.Normal));
                void NewChallenge()
                {
                    if (data.Preferences.SkipDifficultyPrompt) startChallenge();
                    else Draw(ModeDetails.Difficulty);
                }
                void SavedActions(SheepMode mode, ModeDetails replacement)
                {
                    rows.Body("已有进行中的对局。");
                    var actions = rows.ActionGroup(2);
                    actions.Add(mode == SheepMode.Challenge ? "继续第二关" : "继续无尽", AfterMenu(panel, () => Resume(mode)), true);
                    actions.Add("另开新局", () => Draw(replacement));
                }
                void ConfirmReplacement(ModeDetails saved, Action replace)
                {
                    rows.Heading("开始新的一局？");
                    rows.Body("将替换这个模式的当前进度，其他模式的对局会保留。");
                    var actions = rows.ActionGroup(2);
                    actions.Add("取消", () => Draw(saved));
                    actions.Add("开始新局", replace, true);
                }

                bool challengeExpanded = details == ModeDetails.ChallengeSave || details == ModeDetails.ReplaceChallenge || details == ModeDetails.Difficulty;
                ModeRow("第二关挑战", hasChallenge ? "有进行中的挑战" : "四档难度 · 清空全部牌面", () =>
                {
                    if (challengeExpanded) Collapse();
                    else if (hasChallenge) Draw(ModeDetails.ChallengeSave);
                    else NewChallenge();
                }, challengeExpanded);
                if (details == ModeDetails.ChallengeSave) SavedActions(SheepMode.Challenge, ModeDetails.ReplaceChallenge);
                if (details == ModeDetails.ReplaceChallenge) ConfirmReplacement(ModeDetails.ChallengeSave, NewChallenge);
                if (details == ModeDetails.Difficulty)
                {
                    rows.Heading("选择第二关难度");
                    DrawDifficulty(panel, rows, Collapse, "取消");
                }

                bool endlessExpanded = details == ModeDetails.EndlessSave || details == ModeDetails.ReplaceEndless;
                ModeRow("无尽模式", (hasEndless ? "可继续上次对局 · " : "") + "标准最高 " + data.EndlessBest, () =>
                {
                    if (endlessExpanded) Collapse();
                    else if (hasEndless) Draw(ModeDetails.EndlessSave);
                    else startEndless();
                }, endlessExpanded);
                if (details == ModeDetails.EndlessSave) SavedActions(SheepMode.Endless, ModeDetails.ReplaceEndless);
                if (details == ModeDetails.ReplaceEndless) ConfirmReplacement(ModeDetails.EndlessSave, startEndless);

                rows.Entry(data.Tutorial == null ? "第一关热身" : "继续热身", AfterMenu(panel, () =>
                {
                    if (data.Tutorial == null) Begin(SheepMode.Tutorial, SheepDifficulty.Normal); else Resume(SheepMode.Tutorial);
                }));
                var preferences = rows.Entry("玩法设置", () => Draw(details == ModeDetails.Settings ? ModeDetails.None : ModeDetails.Settings));
                if (details == ModeDetails.Settings)
                {
                    expandedRow = (RectTransform)preferences.transform;
                    DrawSettings(panel, rows, Collapse, inline: true);
                }
                rows.ActionGroup(1).Add("返回大厅", AfterMenu(panel, returnLobby));
                rows.Finish();
                var layout = panel.GetComponentInParent<DialogSheetLayout>();
                layout.NormalizedPosition = 1;
                if (expandedRow != null) layout.Reveal(expandedRow);
            }
        }

        private Action AfterMenu(RectTransform panel, Action next) =>
            DialogSheetLayout.AfterClose(panel, () => { closeModal(); next(); });

        private void ChooseChallenge()
        {
            if (data.Preferences.SkipDifficultyPrompt) { Begin(SheepMode.Challenge, data.Preferences.DefaultDifficulty); return; }
            var panel = openSheet("选择第二关难度", 540, CheckEndState);
            var sections = new DialogSheetSections(panel);
            DrawDifficulty(panel, sections, AfterMenu(panel, CheckEndState), "返回本局");
            sections.Finish();
        }

        private void DrawDifficulty(RectTransform panel, DialogSheetSections sections, Action cancel, string cancelLabel)
        {
            var selected = data.Preferences.DefaultDifficulty;
            float choicesTop = sections.Reserve(88);
            var description = sections.Body(DifficultyDescription(selected));
            DifficultyChoices(panel, choicesTop, selected, value =>
            {
                selected = value;
                description.text = DifficultyDescription(value);
            }, sections.Inset);
            bool remember = false;
            sections.Switch("下次直接使用此难度", false, value => remember = value);
            var actions = sections.ActionGroup(2);
            actions.Add("开始挑战", AfterMenu(panel, () =>
            {
                Suspend(); session.StartChallenge(selected, remember, NewSeed()); Save(); Refresh();
                setStatus(warning ?? "第 2 关 · " + DifficultyName(selected) + " · 挑战开始");
            }), true);
            actions.Add(cancelLabel, cancel);
        }

        private void OpenSettings()
        {
            if (!AcceptsInput) return;
            var panel = openSheet("旸了个旸 · 设置", 620, CheckEndState);
            var sections = new DialogSheetSections(panel);
            DrawSettings(panel, sections, CheckEndState, inline: false);
            sections.Finish();
        }

        private void DrawSettings(RectTransform panel, DialogSheetSections sections, Action finish, bool inline)
        {
            var draft = data.Preferences.Copy();
            Action AfterEditing(Action action) => inline ? action : AfterMenu(panel, action);
            sections.Heading("第二关难度");
            float choicesTop = sections.Reserve(88);
            var description = sections.Body(DifficultyDescription(draft.DefaultDifficulty));
            var choices = DifficultyChoices(panel, choicesTop, draft.DefaultDifficulty, value =>
            {
                draft.DefaultDifficulty = value;
                description.text = DifficultyDescription(value);
            }, sections.Inset);
            var skip = sections.Switch("直接使用默认难度", draft.SkipDifficultyPrompt, value => draft.SkipDifficultyPrompt = value);
            sections.Heading("新局道具次数");
            sections.Body("每种道具可用 0–99 次，0 表示禁用。无尽换波不补次数。自定义次数的对局不计入标准无尽纪录。");
            var remove = Stepper(panel, sections, "移出", draft.RemoveLimit, value => draft.RemoveLimit = value);
            var undo = Stepper(panel, sections, "撤回", draft.UndoLimit, value => draft.UndoLimit = value);
            var shuffle = Stepper(panel, sections, "洗牌", draft.ShuffleLimit, value => draft.ShuffleLimit = value);
            commonSettings(panel, sections);
            sections.Body("声音与触感在所有游戏中立即生效。");
            sections.Heading("玩法设置");
            sections.Body("保存后，难度与道具次数从下一局生效。");
            sections.Action("恢复玩法默认值", () =>
            {
                draft = new SheepPreferences();
                PaintDifficulties(choices, draft.DefaultDifficulty);
                description.text = DifficultyDescription(draft.DefaultDifficulty);
                skip.GetComponent<DialogSwitch>().SetValueWithoutNotify(draft.SkipDifficultyPrompt);
                remove.Set(draft.RemoveLimit);
                undo.Set(draft.UndoLimit);
                shuffle.Set(draft.ShuffleLimit);
            });
            float top = sections.Reserve(88);
            var actions = new DialogActionGroup(panel, sections.Inset, top, sections.Width, 88, 12, columns: 2);
            actions.Add("取消修改", AfterEditing(finish));
            actions.Add("保存玩法设置", AfterEditing(() =>
            {
                session.SetPreferences(draft); Save(); finish();
            }), true);
        }

        private static Button[] DifficultyChoices(RectTransform panel, float top, SheepDifficulty selected, Action<SheepDifficulty> select, float inset)
        {
            var buttons = new Button[4];
            float cell = (panel.rect.width - inset * 2 - 36) / 4;
            for (var i = 0; i < buttons.Length; i++)
            {
                var difficulty = (SheepDifficulty)i;
                buttons[i] = DialogUi.ActionButton(panel, DifficultyName(difficulty), inset + i * (cell + 12), top, cell, 88,
                    () => { select(difficulty); PaintDifficulties(buttons, difficulty); });
            }
            PaintDifficulties(buttons, selected); return buttons;
        }

        private static string DifficultyDescription(SheepDifficulty difficulty)
        {
            switch (difficulty)
            {
                case SheepDifficulty.Easy: return "连续消除更顺手，适合轻松游玩。";
                case SheepDifficulty.Hard: return "对子跨层交错，需要规划取牌顺序。";
                case SheepDifficulty.Extreme: return "容错很低，需反复尝试并善用道具。";
                default: return "留意叠层，给后续匹配预留卡槽。";
            }
        }

        private static void PaintDifficulties(Button[] buttons, SheepDifficulty selected)
        {
            for (var i = 0; i < buttons.Length; i++)
            {
                buttons[i].GetComponent<Image>().color = i == (int)selected ? UiFactory.Accent : UiFactory.Hex("E7EDE4");
                buttons[i].GetComponentInChildren<Text>().color = i == (int)selected ? Color.white : UiFactory.Ink;
            }
        }

        private sealed class QuotaStepper
        {
            public int Value { get; private set; }
            public Text Label; public Button Less, More; public Action<int> Changed;
            public void Set(int value) { Value = Mathf.Clamp(value, 0, 99); Label.text = Value.ToString(); Less.interactable = Value > 0; More.interactable = Value < 99; Changed(Value); }
        }

        private static QuotaStepper Stepper(RectTransform panel, DialogSheetSections sections, string name, int initial, Action<int> changed)
        {
            float top = sections.Reserve(88);
            float right = sections.Inset + sections.Width;
            UiFactory.Label(panel, name, sections.Inset, top, sections.Width - 272, 88, 24, UiFactory.Ink);
            var stepper = new QuotaStepper { Changed = changed };
            stepper.Less = DialogUi.ActionButton(panel, "−", right - 272, top, 88, 88, () => stepper.Set(stepper.Value - 1));
            stepper.Label = UiFactory.Label(panel, "", right - 180, top, 88, 88, 24, UiFactory.Ink, TextAnchor.MiddleCenter);
            stepper.More = DialogUi.ActionButton(panel, "+", right - 88, top, 88, 88, () => stepper.Set(stepper.Value + 1));
            stepper.Set(initial);
            return stepper;
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Snake;

namespace XanaduYonder.Runtime.Snake
{
    internal sealed partial class SnakePage
    {
        private RectTransform ShowDialog(string title,string message,string primary,Action primaryAction,
            string secondary=null,Action secondaryAction=null,string tertiary=null,Action tertiaryAction=null,float height=620,bool primaryEnabled=true,bool reading=false, bool preview=false, Action<DialogMetricTable> metrics=null, bool decision=false)
        {
            var panel = OpenDialog(title, height, reading: !decision);
            if (!decision) DialogSheetLayout.Present(panel);
            float actionSpace = tertiary != null ? 270 : secondary != null ? 182 : 94;
            float top = height - actionSpace - 8;
            var buttons = new DialogActionGroup(panel, 32, top, 532, 78, 12);
            var body = reading ? DialogUi.ScrollText(panel, message, 32, 116, 532, height - actionSpace - 132, 26) :
                UiFactory.Label(panel, message, 32, 116, 532, height - actionSpace - 132, 26, UiFactory.Muted,
                    decision ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            body.name = "Dialog message";
            if (reading) DialogReadingHeader.Attach(panel, body);
            body.supportRichText = false;
            if (decision) DialogTypography.AlignDecisionText(panel.GetComponentInChildren<Text>(true), body);
            var primaryButton=buttons.Add(primary,()=>{CloseDialog();primaryAction?.Invoke();},true);
            primaryButton.interactable=primaryEnabled;
            if(secondary!=null)buttons.Add(secondary,()=>{CloseDialog();secondaryAction?.Invoke();});
            if(tertiary!=null)buttons.Add(tertiary,()=>{CloseDialog();tertiaryAction?.Invoke();});
            if (metrics != null)
            {
                var table = new DialogMetricTable(panel, 32, 532);
                metrics(table);
                table.FitCard(110, buttons, body);
            }
            else if (reading) body.GetComponentInParent<DialogReadingArea>().FitCard(buttons, 24, 28);
            else
            {
                if (preview) body.fontSize = 24;
                DialogCompactTextLayout.Fit(panel, new[] { body }, buttons, preview ? 620 : 110);
            }
            dismissDialog=()=>{CloseDialog();if(secondaryAction!=null)secondaryAction();else ShowPause();};
            return panel;
        }

        private RectTransform OpenDialog(string title, float height, Action sheetBack = null, bool reading = false)
        {
            input.Cancel();session.Pause();board.FinishAnimation();levelDropdown.HideForDialog();countdown.SetActive(false);CloseDialog();Save();
            var overlay = DialogUi.ModalOverlay(root, "Snake dialog overlay");
            DialogOutsideTap.Bind(overlay, () => dismissDialog?.Invoke());
            dialog = overlay.gameObject;
            if (sheetBack != null)
            {
                var body = DialogSheetLayout.Create(overlay, "Snake settings sheet", 596, height, sheetBack);
                dismissDialog = DialogSheetLayout.AfterClose(body, sheetBack);
                UiFactory.Label(body, title, 32, 20, 532, 72, 36, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                return body;
            }
            var panel=DialogCorners.Panel(overlay.transform,"Snake dialog",0,0,596,height, DialogUi.Surface, DialogCorners.Surface);
            UiFactory.Center(panel.rectTransform);panel.raycastTarget=true;
            UiFactory.Label(panel.transform,title,32,30,532,72,36,UiFactory.Ink,
                reading ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter,FontStyle.Bold);
            return panel.rectTransform;
        }

        private void CloseDialog()
        { if(dialog!=null){DialogSheetLayout.Release(dialog);dialog=null;}dismissDialog=null;dialogBackReturnsToLobby=false; }
        private string RulesLabel()
        {
            var rules=session.Game.Rules;
            return (rules.Mode==SnakeMode.Classic?Difficulties[rules.Difficulty]:catalog.Name(profile.SelectedLevel))+" · "+(rules.Boundary==SnakeBoundary.Wrap?"四边相通":"围墙边界");
        }
        private static string FormatTime(double seconds)
        { long whole=(long)seconds;return (whole/60).ToString("00")+":"+(whole%60).ToString("00"); }
        private void ShowPause()
        {
            if(!Available)return;
            if(session.Game.State!=SnakeState.Playing){resultShown=null;CheckEndState();return;}
            string title=sessionStarted?"已暂停":"准备开始";
            ShowDialog(title, RulesLabel(),
                sessionStarted?"继续游戏":"开始游戏",ContinueGame,"重新开始",ConfirmRestart,"返回大厅",()=>returnLobby(),680, metrics: table =>
                {
                    table.Add("本局得分", session.Game.Score.ToString());
                    table.Add("用时", FormatTime(session.ElapsedSeconds));
                });
            // Back on the pause screen returns to the lobby without restarting or resuming.
            dismissDialog=()=>{CloseDialog();returnLobby();};
            dialogBackReturnsToLobby=true;
        }
        private void ContinueGame()
        {
            if(!Available)return;
            input.Cancel();sessionStarted=true;session.Resume();lastCountdown=0;Save();
            if(session.CountdownSeconds>0)countdownView.SetNumber(3);else countdownView.Hide();RefreshHud();
        }
        private void ConfirmRestart()
        {
            if(!Available)return;
            ShowDialog("重新开始？","当前对局将结束。\n纪录和其他难度的进度会保留。","重新开始",RestartCurrent,"取消",ShowCurrentState,decision:true);
        }
        private void RestartCurrent()
        {
            var rules=session.Game.Rules;
            if(rules.Mode==SnakeMode.Classic)StartClassic(rules.Difficulty,rules.Boundary,true);
            else StartCampaign(profile.SelectedLevel,true);
        }
        private void ConfirmBoundary()
        {
            if(!Available||session.Game.Rules.Mode!=SnakeMode.Classic)return;
            var rules=session.Game.Rules;
            var next=rules.Boundary==SnakeBoundary.Wrap?SnakeBoundary.Solid:SnakeBoundary.Wrap;
            string warningText=profile.GetClassic(rules.Difficulty,next)==null?"切换边界后将重新开始。":"切换后会替换目标边界的已有对局。\n当前边界的进度和纪录会保留。";
            ShowDialog(next==SnakeBoundary.Wrap?"开启四边相通？":"关闭四边相通？",warningText,"切换并重开",()=>StartClassic(rules.Difficulty,next,true),"取消",ShowCurrentState,decision:true);
        }
        private void ChooseMode()
        {
            if(Available)ShowModePicker(CaptureOverlayReturn());
        }
        private void ShowModePicker(Action after)
        {
            if(!Available)return;
            void Cancel() { CloseDialog(); after(); }
            var panel = OpenDialog("选择玩法", 420, Cancel);
            var rows = new DialogSheetSections(panel);
            rows.Body("经典无限挑战，或沿着障碍逐关前进。");
            rows.Entry("经典无限", DialogSheetLayout.AfterClose(panel, () =>
            {
                CloseDialog();
                StartClassic(profile.SelectedDifficulty, profile.SelectedBoundary, false);
            }));
            rows.Entry("障碍闯关", DialogSheetLayout.AfterClose(panel, () =>
            {
                CloseDialog();
                EnterCampaignMode(() => ShowModePicker(after));
            }));
            rows.Action("取消", dismissDialog);
            rows.Finish();
        }
        private void EnterCampaignMode(Action back)
        {
            if(profile.CampaignSlot!=null&&profile.CampaignSlot.Board.State==SnakeState.Playing)
                StartCampaign(profile.CampaignLevel,false);
            else PreviewCampaign(Mathf.Clamp(profile.SelectedLevel,0,profile.UnlockedLevel),back);
        }
        private void ChooseLevel(int selected)
        {
            if(!Available)return;
            var rules=session.Game.Rules;
            int current=rules.Mode==SnakeMode.Classic?rules.Difficulty:profile.SelectedLevel;
            var after=returnFromDropdown;returnFromDropdown=null;
            levelDropdown.SetValueWithoutNotify(current);levelDropdown.RefreshShownValue();levelDropdown.Hide();
            if(selected==current){if(after!=null)after();else ShowCurrentState();return;}
            if(rules.Mode==SnakeMode.Campaign)
            {
                PreviewCampaign(selected,()=>ReopenLevelDropdown(after));
                return;
            }
            if(selected<0||selected>=Difficulties.Length)return;
            // Each difficulty owns its own slot; ordinary selection never replaces another one.
            StartClassic(selected,rules.Boundary,false);
        }
        private void ReopenLevelDropdown(Action after)
        {
            if(!Available)return;
            returnFromDropdown=null;
            StartCoroutine(ReopenLevelDropdownAfterClose(after,interactionEpoch,session.SessionId));
        }
        private IEnumerator ReopenLevelDropdownAfterClose(Action after,int epoch,string sessionId)
        {
            // UGUI ignores Show until both the old list and the outgoing sheet have released input.
            while (Available && dialog == null && epoch == interactionEpoch && session.SessionId == sessionId)
            {
                if (!levelDropdown.IsExpanded && !DialogSheetLayout.BlocksNavigation && levelDropdown.IsInteractable()) break;
                yield return null;
            }
            if (!Available || dialog != null || epoch != interactionEpoch || session.SessionId != sessionId) yield break;
            returnFromDropdown=after??CaptureOverlayReturn();
            levelDropdown.Show();
        }
        private void PreviewCampaign(int level,Action cancel=null)
        {
            if(level<0||level>=catalog.Count)return;
            Action after=cancel??(Action)ShowCurrentState;
            var rules=catalog.Get(level);bool unlocked=level<=profile.UnlockedLevel;
            bool resumable=profile.CampaignSlot!=null&&profile.CampaignLevel==level&&profile.CampaignSlot.Board.State==SnakeState.Playing;
            string description="收集 "+rules.TargetFood+" 个果实 · "+rules.InitialTickMs+" ms / 格\n"+(rules.Boundary==SnakeBoundary.Wrap?"四边相通":"围墙边界")+(unlocked?"":" · 完成上一关后解锁");
            if(unlocked&&profile.CampaignSlot!=null&&profile.CampaignLevel!=level&&profile.CampaignSlot.Board.State==SnakeState.Playing)description+="\n开始将替换当前闯关对局，通关纪录保留。";
            var panel=ShowDialog((level+1).ToString("00")+" "+catalog.Name(level),description,
                unlocked?(resumable?"继续关卡":"开始关卡"):"尚未解锁",unlocked?(Action)(()=>StartCampaign(level,!resumable)):ShowCurrentState,
                "取消",after,null,null,1050,unlocked,preview:true);
            var preview=CreateBoard(panel,"Campaign map preview",98,120,400,480);
            preview.raycastTarget=false;preview.Render(rules,new SnakeGame(rules,1u).GetSnapshot());
        }
        private void ShowSettings()
        {
            if(!Available)return;
            OpenSnakeSettings(CaptureOverlayReturn());
        }
        private void OpenSnakeSettings(Action after)
        {
            if (!Available) return;
            var panel = OpenDialog("贪吃蛇设置", 594, () => { CloseDialog(); after(); });
            var sections = new DialogSheetSections(panel);
            sections.Heading("方向控制");
            DialogChoices.Create(panel, "方向控制选项", sections.Inset, sections.Reserve(74), sections.Width, 74,
                new[] { "圆盘四方向", "十字方向键" }, profile.ControlStyle == SnakeControlStyle.Disc ? 0 : 1, index =>
                {
                    profile.ControlStyle = index == 0 ? SnakeControlStyle.Disc : SnakeControlStyle.Cross;
                    RefreshControlStyle();
                    Save();
                });
            sections.Switch("吃食物停一帧", profile.PauseOnFood, value =>
            {
                profile.PauseOnFood = value;
                session.PauseOnFood = value;
                Save();
            });
            sections.Body("停顿期间仍可转向。", 21);
            sections.Heading("声音与触感");
            var warning = sections.Body("设置在所有游戏中共用。", 20);
            void SetFeedback(bool sound, bool enabled)
            {
                bool saved = setFeedback(sound, enabled);
                warning.text = saved ? "设置在所有游戏中共用。" : "设置未保存，请检查设备存储。";
                warning.color = saved ? UiFactory.Muted : DialogUi.Destructive;
            }
            DialogUi.FeedbackSwitches(panel, sections.Inset, sections.Reserve(72), sections.Width, 72, 14,
                soundEnabled(), hapticsEnabled(), value => SetFeedback(true, value), value => SetFeedback(false, value));
            sections.Action("完成", dismissDialog, true);
            sections.Finish();
        }
        private void ShowRules()
        {
            if(!Available)return;
            var after=CaptureOverlayReturn();
            ShowDialog("贪吃蛇玩法","用右侧方向键或在棋盘上滑动转向。\n收集果实，每个得 10 分，蛇身增长一格。\n\n四边相通时，会从对侧边缘回来。\n围墙模式越界即结束。\n撞到蛇身或障碍也会结束。\n\n经典挑战逐渐加速，填满可行走格即通关。\n障碍关卡达到果实目标即可进入下一关。\n\n暂停、返回和后台都会保留进度。\n继续前有 3 秒倒计时。","知道了",after,null,null,null,null,870,reading:true);
            dismissDialog=()=>{CloseDialog();after();};
        }
        private void ShowResult()
        {
            var game=session.Game;var rules=game.Rules;
            bool full=game.State==SnakeState.WonFullBoard,won=full||game.State==SnakeState.WonTarget;
            string title=full?"满盘通关":won?"关卡通关":"本局结束";
            string message = RulesLabel();
            void Scores(DialogMetricTable table)
            {
                table.Add("得分", game.Score.ToString());
                table.Add("果实", game.FoodEaten.ToString());
                table.Add("用时", FormatTime(session.ElapsedSeconds));
                if (full)
                {
                    table.Add("完成度", "100%");
                    table.Add("可行走格", game.Body.Length + " / " + rules.Capacity);
                }
            }
            if(rules.Mode==SnakeMode.Campaign&&won)
            {
                int next=profile.SelectedLevel+1;
                if(next>=catalog.Count)ShowDialog("本章已完成",message,"重玩关卡",RestartCurrent,"查看最终局面",InspectResult,null,null,760, metrics: Scores);
                else ShowDialog(title,message,"下一关",()=>StartCampaign(next,true),"重玩关卡",RestartCurrent,"查看最终局面",InspectResult,820, metrics: Scores);
            }
            else ShowDialog(title,message,"再来一局",RestartCurrent,"查看最终局面",InspectResult,null,null,full?820:660, metrics: Scores);
            dismissDialog=InspectResult;
        }

        private void InspectResult() => ResultPresentation.For(this, root).Inspect(CloseDialog);
    }
}

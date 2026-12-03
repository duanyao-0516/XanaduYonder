using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Core.Tetris;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.Tetris;
using Object = UnityEngine.Object;
namespace XanaduYonder.EditorTools
{
    [InitializeOnLoad]
    public static class TetrisUiChecks
    {
        private const string Pending = "Xanadu.TetrisChecks.Pending";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly StringBuilder Report = new StringBuilder();
        private static int checks;
        private static string output;
        private static readonly System.Collections.Generic.List<string> terminalLayoutErrors=new System.Collections.Generic.List<string>();
        static TetrisUiChecks() { EditorApplication.playModeStateChanged += StateChanged; }
        public static void Run()
        {
            SessionState.SetBool(Pending, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        private static void StateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            new GameObject("Tetris UI runner").AddComponent<Runner>().StartCoroutine(Execute());
        }
        private static IEnumerator Execute()
        {
            yield return null;
            int exit = 0; output = Path.GetFullPath("artifacts/validation/tetris-ui");
            Directory.CreateDirectory(output); Report.Clear(); terminalLayoutErrors.Clear(); checks = 0;
            var oldFont = UiFactory.Font;
            try
            {
                UiFactory.Font = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
                Require(UiFactory.Font != null, "Bundled CJK font available");
                foreach (int height in new[] { 784, 688 })
                using (var fixture = new Fixture(height)) { fixture.CheckLayout(); fixture.CheckStatesAndPersistence(); }
                Require(terminalLayoutErrors.Count==0,"Terminal inspection layout: "+string.Join(" | ",terminalLayoutErrors));
                CheckHostWiring();
                Report.AppendLine("TETRIS_UI_CHECKS_PASS: " + checks + " assertions");
            }
            catch (Exception error) { exit = 1; Report.AppendLine("TETRIS_UI_CHECKS_FAIL\n" + error); Debug.LogException(error); }
            finally { UiFactory.Font = oldFont; File.WriteAllText(Path.Combine(output,"report.txt"), Report.ToString()); Debug.Log(Report.ToString()); EditorApplication.Exit(exit); }
        }
        private static void Require(bool value,string reason) { if (!value) throw new InvalidOperationException(reason); checks++; Report.AppendLine("PASS " + reason.TrimEnd()); }
        private static object Invoke(object target,string method,params object[] args) { return target.GetType().GetMethod(method,Flags).Invoke(target,args); }
        private static object Get(object target,string field) { return target.GetType().GetField(field,Flags).GetValue(target); }
        private static void CheckHostWiring()
        {
            // An inactive shell lets us inspect the real lobby without executing Awake or touching user saves.
            var host = new GameObject("Isolated lobby fixture"); host.SetActive(false);
            try
            {
                var shell = host.AddComponent<AppController>();
                var frame = UiFactory.Rect(host.transform,"Safe frame",0,0,720,1455);
                typeof(AppController).GetField("frame",Flags).SetValue(shell,frame);
                typeof(AppController).GetField("canvasRoot",Flags).SetValue(shell,frame);
                Invoke(shell,"BuildLobby");
                LobbyDesignChecks.SetModeForCheck(shell,2);
                var cards = frame.GetComponentsInChildren<RectTransform>(true).Where(r=>r.name.EndsWith(" game card") && LobbyDesignChecks.ActiveWithin(frame,r)).ToArray();
                Require(cards.Count(r=>r.name=="Tetris game card")==1,"Lobby contains exactly one Tetris entry");
                var tetrisCard=cards.Single(r=>r.name=="Tetris game card");
                Require(tetrisCard.GetComponentsInChildren<Text>(true).Any(t=>t.text.StartsWith("15")),"Tetris preserves ordinal 15");
                Require(tetrisCard.GetComponentsInChildren<TetrisPage>(true).Length==0,"Lobby preview creates no live session");
                Require(tetrisCard.GetComponent<Button>()!=null && tetrisCard.GetComponentsInChildren<Button>(true).Length==1,
                    "Tetris uses its whole card as the sole entry");
                LobbyInputTestDriver.CheckBinding(tetrisCard.GetComponent<Button>(),shell,"EnterTetris",Require);
                var content=frame.GetComponentsInChildren<ScrollRect>(true).Single().content;
                Require(content.rect.height>LobbyDesignChecks.CardTop(content,cards.Last())+cards.Last().rect.height,"Lobby content includes the last compact card and footer");
                typeof(AppController).GetField("tetrisPreview",Flags).SetValue(shell,new TetrisLoadResult{Status=TetrisLoadStatus.UnsupportedVersion,CanWrite=false});
                Invoke(shell,"RefreshTetrisRecord");
                Require(LobbyDesignChecks.RecordForCheck(shell,"Tetris").text.Contains("存档暂不可用"),"Lobby preserves unreadable record semantics");
                typeof(AppController).GetField("tetrisPreview",Flags).SetValue(shell,new TetrisLoadResult{Status=TetrisLoadStatus.Missing,CanWrite=true,Data=new TetrisSaveData()});
                Invoke(shell,"RefreshTetrisRecord");
                CaptureLobby(frame);
                string[] help = { TetrisPage.ControlsHelp, "单 / 双 / 三 / 四行：\n100 / 300 / 500 / 800 × 当前等级。\n软降每格 1 分，直落每格 2 分。\n不加算 T-spin、连击、B2B、全清分。" };
                foreach (var body in help)
                {
                    Invoke(shell,"ShowRulesSheet","俄罗斯方块",body,"知道了",(Action)(()=>{}),"返回",(Action)(()=>{}));
                    var modal=(GameObject)Get(shell,"modal");
                    var text=modal.GetComponentsInChildren<Text>(true).Single(t=>t.text==body);
                    Require(text.preferredHeight<=text.rectTransform.rect.height+.1,"Host help body fits fixed dialog without overflow");
                    Invoke(shell,"CloseModal");
                }
            }
            finally { Object.DestroyImmediate(host); }
        }
        private static void CaptureLobby(RectTransform frame)
        {
            var originalParent=frame.parent;
            var canvasObject=new GameObject("Lobby render canvas",typeof(RectTransform),typeof(Canvas));
            var rect=(RectTransform)canvasObject.transform;rect.sizeDelta=new Vector2(720,784*720f/388);
            var cameraObject=new GameObject("Lobby render camera");var camera=cameraObject.AddComponent<Camera>();
            camera.enabled=false;camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;
            camera.orthographicSize=rect.rect.height/2;camera.aspect=388f/784;camera.nearClipPlane=.1f;camera.farClipPlane=100;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UiFactory.Paper;camera.cullingMask=1<<5;
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
            var texture=new RenderTexture(388,784,24);texture.Create();camera.targetTexture=texture;
            try
            {
                frame.SetParent(rect,false);UiFactory.Stretch(frame);
                SetLayerForRender(rect);Canvas.ForceUpdateCanvases();
                var scroll=frame.GetComponentInChildren<ScrollRect>();
                var card=LobbyDesignChecks.FindCard(scroll.content,"Tetris");
                scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(LobbyDesignChecks.CardTop(scroll.content,card)-(scroll.viewport.rect.height-card.rect.height)/2,
                    0,Mathf.Max(0,scroll.content.rect.height-scroll.viewport.rect.height)));
                Canvas.ForceUpdateCanvases();camera.Render();
                var previous=RenderTexture.active;RenderTexture.active=texture;
                var image=new Texture2D(388,784,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,388,784),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(output,"lobby-card-388x784.png"),image.EncodeToPNG());Object.DestroyImmediate(image);RenderTexture.active=previous;
            }
            finally { frame.SetParent(originalParent,false);Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(canvasObject);texture.Release();Object.DestroyImmediate(texture); }
        }
        private static void SetLayerForRender(Transform root){root.gameObject.layer=5;foreach(Transform child in root)SetLayerForRender(child);}
        private sealed class Fixture : IDisposable
        {
            private readonly GameObject root;
            private readonly Camera camera;
            private readonly RenderTexture texture;
            private readonly RectTransform frame;
            private readonly TetrisPage page;
            private readonly AppController host;
            private readonly string directory;
            private readonly int height;
            private readonly float designHeight;
            private bool hostAcceptsInput = true;
            private int lobbyReturns;
            public Fixture(int height)
            {
                this.height=height; designHeight=height*720f/388;
                directory=Path.Combine(output,"store-"+Guid.NewGuid().ToString("N"));
                root=new GameObject("Tetris fixture");
                camera=new GameObject("UI camera").AddComponent<Camera>();camera.transform.SetParent(root.transform);
                camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UiFactory.Paper;
                camera.cullingMask=1<<5;camera.orthographic=true;camera.enabled=false;camera.orthographicSize=designHeight*.5f;camera.aspect=388f/height;
                camera.nearClipPlane=.1f;camera.farClipPlane=100;
                texture=new RenderTexture(388,height,24);texture.Create();camera.targetTexture=texture;
                var canvasObject=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));canvasObject.transform.SetParent(root.transform);
                var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
                var rect=(RectTransform)canvasObject.transform;rect.sizeDelta=new Vector2(720,designHeight);
                frame=UiFactory.Rect(rect,"Tetris page",0,0,720,designHeight);UiFactory.Stretch(frame);
                if(EventSystem.current==null)new GameObject("Events",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(root.transform);
                page=frame.gameObject.AddComponent<TetrisPage>();
                var shell = new GameObject("Tetris dialog host");
                shell.SetActive(false);
                shell.transform.SetParent(root.transform);
                host = shell.AddComponent<AppController>();
                typeof(AppController).GetField("frame", Flags).SetValue(host, frame);
                typeof(AppController).GetField("canvasRoot", Flags).SetValue(host, rect);
                page.Initialize(frame,()=>{ lobbyReturns++; page.Leave(); },after=>after(),()=>hostAcceptsInput && (GameObject)Get(host, "modal") == null,()=>false,()=>false,null,_=>{},
                    (title, body, yes, confirm, no, cancel) =>
                    {
                        Invoke(host, "ShowDialog", title, body, yes, confirm, no, cancel);
                        // The game hides its own overlays in the host modal's first LateUpdate, before rendering.
                        Invoke(page, "LateUpdate");
                    },
                    (title, body, yes, confirm, no, cancel) =>
                    {
                        Invoke(host, "ShowRulesSheet", title, body, yes, confirm, no, cancel);
                        Invoke(page, "LateUpdate");
                    }, new TetrisSaveStore(directory));
                SetLayer(canvasObject.transform);Canvas.ForceUpdateCanvases();page.Enter();
            }
            private static void SetLayer(Transform t){t.gameObject.layer=5;foreach(Transform child in t)SetLayer(child);}
            public void CheckLayout()
            {
                var view=page.View;var layout=view.Layout;
                Require(Math.Abs(layout.BoardHeight/layout.BoardWidth-2)<.0001,"10 x 20 square-cell board at "+height);
                Require(Math.Abs(layout.BoardWidth*388/720-(height==784?237:194))<1,"Expected board width at "+height);
                Require(view.BoardRect.rect.height>0 && view.BoardRect.rect.width>0,"Board has real UGUI geometry");
                var targets=view.ActionTargets.Values.ToArray();
                Require(targets.Length==5,"Four control targets plus Hold");
                Require(!view.ActionTargets.ContainsKey(TetrisAction.CounterClockwise) && !view.ActionTargets.ContainsKey(TetrisAction.HardDrop),"No counterclockwise or separate hard-drop target");
                foreach(var action in new[]{TetrisAction.Left,TetrisAction.Right,TetrisAction.SoftDrop,TetrisAction.Clockwise})
                    Require(!view.ActionTargets[action].GetComponentsInChildren<Text>().Any(t=>!string.IsNullOrEmpty(t.text)),"Control area uses icons without instructions: "+action);
                var boardBefore=Bounds(view.BoardRect);
                foreach(bool swapped in new[]{false,true})
                {
                    view.SetSwapControls(swapped);view.RefreshLayout();Canvas.ForceUpdateCanvases();
                    var left=Bounds(view.ActionTargets[TetrisAction.Left]);var right=Bounds(view.ActionTargets[TetrisAction.Right]);
                    var down=Bounds(view.ActionTargets[TetrisAction.SoftDrop]);var rotate=Bounds(view.ActionTargets[TetrisAction.Clockwise]);
                    Require(left.center.x<down.center.x&&down.center.x<right.center.x&&down.center.y<left.center.y,"Three-direction layout has only left/right/down");
                    Require(swapped?rotate.xMax<left.xMin:right.xMax<rotate.xMin,"Direction and rotation groups exchange sides");
                    Require(Bounds(view.BoardRect)==boardBefore,"Control swap preserves exact board geometry");
                }
                view.SetSwapControls(false);view.RefreshLayout();
                foreach(var t in targets)Require(t.rect.width>=layout.MinimumTarget-.1 && t.rect.height>=layout.MinimumTarget-.1,"48px target "+t.name);
                for(int i=0;i<targets.Length;i++)for(int j=i+1;j<targets.Length;j++)Require(!Bounds(targets[i]).Overlaps(Bounds(targets[j])),"No gameplay hit overlap "+i+"/"+j);
                var icons=frame.GetComponentsInChildren<UiIconGraphic>(true);
                foreach(var kind in new[]{UiIconKind.Home,UiIconKind.Book,UiIconKind.Settings})Require(icons.Count(i=>i.Kind==kind)==1,"Shared navigation icon "+kind);
                Require(!File.Exists(Path.Combine(directory,"tetris-v1.json")),"Preview creates no active save");
                var coveredPause=frame.GetComponentsInChildren<Button>().Single(button=>button.name=="Tetris pause");
                ExecuteEvents.Execute(coveredPause.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                Require(!coveredPause.IsInteractable()&&page.Session.Phase==TetrisSessionPhase.Ready,
                    "The covered pause shortcut cannot start play behind the full-screen ready dialog");
                DialogSheetGeometryChecks.CompletePresentation(page.View.OverlayRoot);
                Capture("ready");
                CheckCanvasScrim();
                int returns = lobbyReturns;
                DialogScreenshotAudit.TapBackdrop(page.View.OverlayRoot, "回到大厅且未开始新局", () =>
                    lobbyReturns == returns+1 && !page.gameObject.activeSelf && page.Session.Phase == TetrisSessionPhase.Ready);
                page.Enter();
            }

            private void CheckCanvasScrim()
            {
                var overlay = page.View.OverlayRoot;
                DialogSheetGeometryChecks.CompletePresentation(overlay);
                var backdrop = overlay.GetComponentInChildren<DialogBackdrop>();
                Require(backdrop != null && !overlay.GetComponent<Image>().enabled, "The ready dialog uses a single full-canvas scrim.");
                var oldPivot = frame.pivot;
                frame.localScale = Vector3.one * .3f;
                frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
                frame.sizeDelta = new Vector2(720, designHeight);
                frame.anchoredPosition = Vector2.zero;
                frame.localRotation = Quaternion.Euler(0, 0, 23);
                try
                {
                    var samples = new[] { new Vector2Int(7, height - 8), new Vector2Int(380, height - 8),
                        new Vector2Int(194, height - 16), new Vector2Int(194, height - 8) };
                    var shaded = ReadScrimPixels(samples);
                    foreach (var point in samples)
                    {
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = (Vector2)point }, hits);
                        Require(hits.Count > 0 && hits[0].gameObject == backdrop.gameObject,
                            "The visible scrim receives taps beyond a scaled, rotated safe frame at " + point);
                    }
                    backdrop.enabled = false;
                    var clear = ReadScrimPixels(samples);
                    for (int i = 0; i < samples.Length; i++)
                        Require(shaded[i].grayscale + .08f < clear[i].grayscale, "The rendered scrim darkens the canvas edge " + samples[i]);
                    var innerCanvas = frame.gameObject.AddComponent<Canvas>();
                    try
                    {
                        innerCanvas.overrideSorting = true;
                        backdrop.enabled = true;
                        Canvas.ForceUpdateCanvases();
                        foreach (var point in samples)
                            Require(!backdrop.Raycast(point, camera), "An independent inner canvas limits the scrim to its own bounds.");
                    }
                    finally { Object.DestroyImmediate(innerCanvas); }
                }
                finally
                {
                    backdrop.enabled = true;
                    frame.localRotation = Quaternion.identity;
                    frame.localScale = Vector3.one;
                    frame.pivot = oldPivot;
                    UiFactory.Stretch(frame);
                    Canvas.ForceUpdateCanvases();
                }
            }

            private Color[] ReadScrimPixels(Vector2Int[] samples)
            {
                SetLayer(frame.parent);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                var previous = RenderTexture.active;
                var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                var values = new Color[samples.Length];
                try
                {
                    RenderTexture.active = texture;
                    for (int i = 0; i < samples.Length; i++)
                    {
                        pixel.ReadPixels(new Rect(samples[i].x, samples[i].y, 1, 1), 0, 0);
                        pixel.Apply();
                        values[i] = pixel.GetPixel(0, 0);
                    }
                    return values;
                }
                finally { RenderTexture.active = previous; Object.DestroyImmediate(pixel); }
            }
            private Rect Bounds(RectTransform r)
            {
                var corners=new Vector3[4];r.GetWorldCorners(corners);var a=frame.InverseTransformPoint(corners[0]);var b=frame.InverseTransformPoint(corners[2]);
                return new Rect(a.x+.001f,a.y+.001f,b.x-a.x-.002f,b.y-a.y-.002f);
            }
            public void CheckStatesAndPersistence()
            {
                var start = page.View.OverlayRoot.GetComponentsInChildren<Button>().Single(button =>
                    button.GetComponentInChildren<Text>()?.text == "开始游戏");
                Click(start);
                DialogSheetGeometryChecks.CompleteDismissal(page.View.OverlayRoot);
                Require(page.Session.Phase == TetrisSessionPhase.Running, "The reentered ready sheet starts only on explicit action");
                var touch=(TetrisTouchInput)Get(page,"touch");
                Canvas.ForceUpdateCanvases();camera.Render();
                foreach(var pair in page.View.ActionTargets)
                {
                    var position=RectTransformUtility.WorldToScreenPoint(camera,pair.Value.TransformPoint(pair.Value.rect.center));
                    var pointer=(TetrisPointer)Invoke(touch,"Pointer",1,position,TetrisPointerPhase.Began);
                    Require(pointer.Action==pair.Key,"Actual UGUI raycast acquires "+pair.Key);
                }
                page.Session.Input.ProcessFrame(new TetrisPointer[0],true,page.Session.Snapshot.PieceSerial);
                page.Session.Input.ProcessFrame(new[]{new TetrisPointer(7,TetrisAction.Hold,TetrisPointerPhase.Began,true)},true,page.Session.Snapshot.PieceSerial);
                page.Session.Advance(0);Invoke(page,"Refresh");Canvas.ForceUpdateCanvases();
                var holdTarget=page.View.ActionTargets[TetrisAction.Hold];
                var holdPoint=RectTransformUtility.WorldToScreenPoint(camera,holdTarget.TransformPoint(holdTarget.rect.center));
                Require(!page.Session.Snapshot.CanHold,"Real Hold command consumes permission");
                Require(((TetrisPointer)Invoke(touch,"Pointer",7,holdPoint,TetrisPointerPhase.Began)).Action==TetrisAction.None,"Used Hold cannot acquire another touch");
                Capture("hold-used");
                var state=page.Session.Snapshot;state.CanHold=true;state.HoldPiece=TetrisPiece.O;state.NextQueue=new[]{TetrisPiece.I,TetrisPiece.L,TetrisPiece.Z};state.Bag=new[]{TetrisPiece.J,TetrisPiece.S};state.Score=1240;state.Lines=8;state.X=3;state.Y=8;state.ActivePiece=TetrisPiece.T;
                for(int y=18;y<22;y++)for(int x=0;x<10;x++)if((x+y)%4!=0)state.Cells[y*10+x]=(TetrisPiece)(1+(x+y)%7);
                Require(state.TryValidate(out var reason),"Reference state valid: "+reason);
                Invoke(page,"SetSession",new TetrisGame(state),true);Invoke(page,"Begin");
                for(int i=0;i<30;i++)page.Session.Advance(.1);
                Invoke(page,"Refresh");Capture("game");
                var beforeFlash=page.Session.Snapshot;
                page.View.FlashLines(new[]{20,21});Require(page.View.HasClearFlash,"Clear feedback starts on visible rows");Capture("clear-feedback");
                page.View.TickVisuals(.12f);Require(!page.View.HasClearFlash,"Clear flash ends within120ms");
                Require(page.Session.Snapshot.ElapsedTicks==beforeFlash.ElapsedTicks,"Feedback advances no rule time");
                page.View.FlashLines(new[]{21});page.Suspend();Require(!page.View.HasClearFlash,"Pause cancels clear feedback");
                page.Session.Advance(.1);page.Suspend();var ticks=page.Session.Snapshot.ElapsedTicks;
                page.Session.Advance(.2);Require(page.Session.Snapshot.ElapsedTicks==ticks,"Pause freezes real model");
                Require(!page.View.OverlayRoot.gameObject.activeSelf,"Pause does not show the full-page result card");
                Require(page.View.PauseRoot.gameObject.activeSelf,"Pause shows its arena layer");
                CheckArenaPresentation(page.View.PauseRoot);
                var pauseTexts=page.View.PauseRoot.GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                Require(pauseTexts.Length==3&&pauseTexts.Contains("已暂停")&&pauseTexts.Contains("继续游戏")&&pauseTexts.Contains("重新开始"),"Pause contains only its title and two actions");
                Require(page.View.PauseRoot.GetComponentsInChildren<Text>().Single(t=>t.text=="已暂停").color==Color.white,"Pause title is white");
                Capture("paused");
                hostAcceptsInput = false;
                Invoke(page, "LateUpdate");
                Require(!page.View.PauseRoot.gameObject.activeSelf && !page.View.OverlayRoot.gameObject.activeSelf,
                    "While a host dialog owns input, the local arena and ready card add no second scrim.");
                hostAcceptsInput = true;
                Invoke(page, "LateUpdate");
                Require(page.View.PauseRoot.gameObject.activeSelf, "Returning from host settings restores the arena pause card.");
                DialogScreenshotAudit.TapBackdrop(page.View.PauseRoot, "回到同局的三秒倒数", () =>
                    page.Session.Phase == TetrisSessionPhase.Countdown && !page.View.PauseRoot.gameObject.activeSelf &&
                    page.Session.Snapshot.ElapsedTicks == ticks);
                Require(page.Session.Phase==TetrisSessionPhase.Countdown,"Continue button uses three-second countdown");
                Require(!page.View.OverlayRoot.gameObject.activeSelf,"Countdown does not reuse the pause dialog");
                Require(!page.View.PauseRoot.gameObject.activeSelf,"Countdown hides the pause actions");
                CheckArenaPresentation(page.View.CountdownRoot);
                Require(page.View.CountdownRoot.GetComponentsInChildren<Button>(true).Length==0,"Countdown has no card buttons");
                var countdownText=page.View.CountdownRoot.GetComponentsInChildren<Text>(true).Single();
                Require(countdownText.color==Color.white&&countdownText.fontSize==112,"Countdown uses the shared white digit");
                for(int number=3;number>=1;number--)
                {
                    Require(page.View.CountdownRoot.gameObject.activeSelf&&countdownText.text==number.ToString(),"Countdown presents only digit "+number);
                    Capture("countdown-"+number);
                    if(number>1){for(int i=0;i<10;i++)page.Session.Advance(.1);Invoke(page,"Refresh");}
                }
                page.SetForeground(false);page.SetForeground(true);Require(page.Session.Phase==TetrisSessionPhase.Paused,"Foreground return remains paused");
                Require(!page.View.CountdownRoot.gameObject.activeSelf&&page.View.PauseRoot.gameObject.activeSelf,"Pausing countdown replaces its arena digit with pause actions");
                var loaded=new TetrisSaveStore(directory).Load();Require(loaded.Status==TetrisLoadStatus.Loaded,"Page commits valid independent save");
                Require(loaded.Data.Game.ElapsedTicks==ticks && loaded.Data.Game.Score==1240,"Page saves full current dynamics");
                string beforeSwap=JsonUtility.ToJson(page.Session.Snapshot);
                page.SetSwapControls(true);
                Require(page.SwapControls&&new TetrisSaveStore(directory).Load().Data.SwapControls,"Control preference is committed through the actual page/store");
                Require(JsonUtility.ToJson(page.Session.Snapshot)==beforeSwap,"Changing preference preserves every board field");
                Invoke(page,"Load");Require(page.SwapControls,"Reload restores saved control preference");
                page.SetSwapControls(false);
                Invoke(page, "OpenHelp");
                Capture("controls-help");
                var pausedSession = page.Session;
                var stopped = JsonUtility.ToJson(pausedSession.Snapshot);
                bool SamePausedGame() => page.Session == pausedSession && page.Session.Phase == TetrisSessionPhase.Paused &&
                    JsonUtility.ToJson(page.Session.Snapshot) == stopped;
                DialogScreenshotAudit.TapBackdrop(((GameObject)Get(host, "modal")).transform, "收起操作说明并保留暂停棋盘", () =>
                    (GameObject)Get(host, "modal") == null && SamePausedGame());
                Invoke(page, "OpenHelp");
                Click(DialogAction("计分与续局"));
                Capture("scoring-help");
                DialogScreenshotAudit.TapBackdrop(((GameObject)Get(host, "modal")).transform, "回到操作说明并保留暂停棋盘", () =>
                    (GameObject)Get(host, "modal") != null && DialogAction("计分与续局") != null && SamePausedGame());
                Click(DialogAction("返回游戏"));
                var beforeRestart = page.Session;
                Invoke(page, "NewRound");
                Capture("restart-confirmation");
                DialogScreenshotAudit.TapBackdrop(((GameObject)Get(host, "modal")).transform, "取消重开并保留暂停棋盘", () =>
                    (GameObject)Get(host, "modal") == null && SamePausedGame());
                Require(page.Session == beforeRestart, "Declining a new round keeps the paused session");
                Invoke(page,"OpenSettings");Require(page.Session.Phase==TetrisSessionPhase.Paused,"Help/settings preserve pause");
                page.SetHostSaveWarning("公共设置暂未保存，请检查剩余空间。");page.View.RefreshLayout();Invoke(page,"Refresh");Capture("warning");
                Require(frame.GetComponentsInChildren<Text>(true).Any(t=>t.text.Contains("公共设置暂未保存")),"Shared warning remains visible");
                page.SetHostSaveWarning(null);page.View.RefreshLayout();
                var max=page.Session.Snapshot;max.Score=long.MaxValue;((TetrisSaveData)Get(page,"data")).BestScore=long.MaxValue;Invoke(page,"SetSession",new TetrisGame(max),true);Invoke(page,"Refresh");Capture("max-score");
                foreach(var text in frame.GetComponentsInChildren<Text>(true).Where(t=>t.text.Contains(long.MaxValue.ToString())))Require(text.horizontalOverflow!=HorizontalWrapMode.Wrap || text.resizeTextForBestFit,"Maximum score fits a single line");
                var ended=new TetrisGame(11);int tries=0;while(!ended.GameOver && tries++<100)ended.Execute(TetrisCommand.HardDrop);
                Require(ended.GameOver,"Real core produces terminal board");
                ((TetrisSaveData)Get(page,"data")).BestScore=Math.Max(1240L,ended.GetSnapshot().Score);
                CheckTerminalPresentation(ended,"terminal-lockout");
                // The codec also accepts a blocked-spawn terminal slot from an earlier run.
                var supported=new TetrisGame(11).GetSnapshot();supported.ActivePiece=TetrisPiece.O;
                supported.X=3;supported.Y=0;supported.Rotation=0;supported.Cells=new TetrisPiece[TetrisSnapshot.Width*TetrisSnapshot.Height];
                supported.Cells[2*TetrisSnapshot.Width+4]=TetrisPiece.J;supported.LockStarted=true;supported.LockTicks=TetrisRules.LockDelayTicks;
                var locked=new TetrisGame(supported);locked.Execute(TetrisCommand.HardDrop);
                var blocked=locked.GetSnapshot();blocked.ActivePiece=TetrisPiece.T;
                Require(blocked.TryValidate(out var terminalReason),"Blocked spawn terminal save remains valid: "+terminalReason);
                ((TetrisSaveData)Get(page,"data")).BestScore=Math.Max(1240L,blocked.Score);
                CheckTerminalPresentation(new TetrisGame(blocked),"terminal-restored-blocked-spawn");
                var maximumTerminal=ended.GetSnapshot();maximumTerminal.Score=long.MaxValue;
                ((TetrisSaveData)Get(page,"data")).BestScore=long.MaxValue;
                page.SetHostSaveWarning("公共设置暂未保存，请检查剩余空间。");page.View.RefreshLayout();
                CheckTerminalPresentation(new TetrisGame(maximumTerminal),"terminal-max-score-warning");
                page.SetHostSaveWarning(null);page.View.RefreshLayout();
                page.Suspend();Require(page.View.ResultRoot == null&&!page.View.OverlayRoot.gameObject.activeSelf,"Suspending clears the presented result and starts no immediate reopen");
                Require(!ResultPresentation.IsInspecting(page)&&!page.GetComponentsInChildren<Button>().Any(button=>button.name=="Reopen result"),"Suspend clears stale terminal inspection controls");
                page.Leave();Require(!page.gameObject.activeSelf,"Leave deactivates page");page.Enter();Require(page.Session.Phase==TetrisSessionPhase.Ended,"Reentry cannot resume terminal game");
                string file=Path.Combine(directory,"tetris-v1.json");
                string future="{\"schemaVersion\":2}";File.WriteAllText(file,future);Invoke(page,"Load");Invoke(page,"Begin");page.Save();Capture("future-save");
                Require(File.ReadAllText(file)==future,"Future save UI cannot start or overwrite file");
                Require(frame.GetComponentsInChildren<Text>(true).Any(t=>t.text=="存档暂不可用"),"Unsupported save has dedicated UI");
                Require(page.View.OverlayRoot.GetComponentsInChildren<Text>(true).Any(t=>t.text=="最高纪录暂不可读"),"Unsupported save does not invent zero best score");
                var errorLabel=frame.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Tetris warning text");
                Require(errorLabel.text==page.SaveError,"Load failure appears only once in persistent warning");
                void CheckErrorBackdrop(string action)
                {
                    int returns = lobbyReturns;
                    var original = page.Session;
                    string contents = File.ReadAllText(file);
                    var retry = frame.GetComponentsInChildren<Button>(true).Single(control=>control.name=="Tetris pause");
                    DialogScreenshotAudit.TapBackdrop(page.View.OverlayRoot, "保留原档并在原页提供存档详情", () =>
                        lobbyReturns == returns && page.Session == original && !page.View.OverlayRoot.gameObject.activeSelf &&
                        retry.isActiveAndEnabled && retry.IsInteractable() && retry.GetComponentInChildren<Text>().text == "存档详情" &&
                        File.ReadAllText(file) == contents);
                    Click(retry);
                    Require(page.View.OverlayRoot.GetComponent<Image>().color == DialogUi.Scrim, "Reopened storage error retains its shaded backdrop");
                    Require(page.View.OverlayRoot.gameObject.activeSelf && page.View.OverlayRoot.GetComponentsInChildren<Button>()
                        .Any(control=>control.IsInteractable() && control.GetComponentInChildren<Text>().text==action),
                        "Reopening the original storage error restores its real action: " + action);
                }
                CheckErrorBackdrop("重新读取");
                File.Delete(file+".bak");File.WriteAllText(file,"{");Invoke(page,"Load");page.Save();Capture("corrupt-save");
                Require(File.ReadAllText(file)=="{","Corrupt save stays intact before explicit reset");
                CheckErrorBackdrop("重置损坏存档");
                Require(frame.GetComponentsInChildren<Text>(true).Any(t=>t.text=="重置损坏存档"),"Corrupt save exposes explicit reset action");
                Invoke(page, "ConfirmReset");
                Require(!page.View.OverlayRoot.gameObject.activeSelf, "Only the host reset confirmation is visible");
                Capture("corrupt-save-confirmation");
                Click(DialogAction("取消"));
                Require(page.View.OverlayRoot.gameObject.activeSelf && File.ReadAllText(file) == "{",
                    "Cancelling the reset confirmation returns to the original error and preserves the damaged file");
                var reset = page.View.OverlayRoot.GetComponentsInChildren<Button>()
                    .Single(button => button.GetComponentInChildren<Text>()?.text == "重置损坏存档");
                var filesBefore = Directory.GetFiles(directory).OrderBy(path => path).ToArray();
                Click(reset);
                var confirmation = (GameObject)Get(host, "modal");
                Require(confirmation != null && !page.View.OverlayRoot.gameObject.activeSelf,
                    "The visible error action opens the reset confirmation and covers its source");
                SetLayer(frame.parent); Canvas.ForceUpdateCanvases(); camera.Render();
                var outside = new Vector2(7, height * .5f);
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = outside }, hits);
                Require(hits.Count > 0 && hits[0].gameObject == confirmation &&
                    confirmation.TryGetComponent<DialogOutsideTap>(out _), "The host scrim receives the outside press above the corrupt-save page");
                DialogScreenshotAudit.TapBackdrop(confirmation.transform, "回到可重试的存档异常页且保留原文件", () =>
                    (GameObject)Get(host, "modal") == null && reset.gameObject.activeInHierarchy && reset.IsInteractable() &&
                    File.ReadAllText(file) == "{" && Directory.GetFiles(directory).OrderBy(path => path).SequenceEqual(filesBefore));
                Require((GameObject)Get(host, "modal") == null && reset.gameObject.activeInHierarchy && reset.IsInteractable() &&
                    File.ReadAllText(file) == "{" && Directory.GetFiles(directory).OrderBy(path => path).SequenceEqual(filesBefore),
                    "A full outside tap returns to the original usable error action without archiving or replacing the file");
            }
            private void CheckArenaPresentation(RectTransform overlay)
            {
                Canvas.ForceUpdateCanvases();camera.Render();
                var arena=page.View.ArenaRect;
                Require(overlay.parent==arena&&Bounds(overlay)==Bounds(arena),"Presentation covers Hold, board and Next within the exact arena");
                var mask=arena.GetComponent<Mask>();
                Require(mask!=null&&mask.enabled&&mask.showMaskGraphic&&mask.graphic==arena.GetComponent<TetrisGraphic>(),"Arena overlays inherit the arena's own rounded graphic mask");
                foreach(Transform child in arena)
                    if(child.name=="Tetris Hold"||child.name=="Tetris next label"||child.name.StartsWith("Tetris next ")||child==page.View.BoardRect)
                        Require(overlay.GetSiblingIndex()>child.GetSiblingIndex(),"Arena overlay renders above "+child.name);
                foreach(string name in new[]{"Tetris navigation","Tetris title","Tetris information","Tetris operations"})
                    Require(!Bounds(overlay).Overlaps(Bounds((RectTransform)frame.Find(name))),"Arena mask leaves "+name+" unobscured");
                foreach(var target in page.View.ActionTargets.Values)
                    Require(!target.GetComponent<Button>().interactable&&!target.GetComponent<CanvasGroup>().blocksRaycasts,"Inactive gameplay target stays disabled: "+target.name);
                foreach(string name in new[]{"Tetris Home","Tetris pause","Tetris Book","Tetris Settings"})
                {
                    var button=frame.GetComponentsInChildren<Button>().Single(b=>b.name==name);
                    var target=(RectTransform)button.transform;
                    var point=RectTransformUtility.WorldToScreenPoint(camera,target.TransformPoint(target.rect.center));
                    var hits=new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
                    Require(button.interactable&&hits.Count>0&&(hits[0].gameObject.transform==target||hits[0].gameObject.transform.IsChildOf(target)),"Arena overlay keeps external control reachable: "+name);
                }
            }
            private void CheckTerminalPresentation(TetrisGame ended,string name)
            {
                Invoke(page,"SetSession",ended,true);Invoke(page,"Refresh");Capture(name+"-delay");
                Require(page.Session.Phase==TetrisSessionPhase.Ended&&page.View.ResultRoot == null&&!page.View.OverlayRoot.gameObject.activeSelf,"Terminal board is visible during delay: "+name);
                var presentation=page.GetComponent<ResultPresentation>();presentation.Advance(0);presentation.Advance(.4f);
                page.SetForeground(false);presentation.Advance(30f);
                Require(page.View.ResultRoot == null,"Background cannot consume terminal delay: "+name);
                page.SetForeground(true);Invoke(page,"Refresh");presentation.Advance(0);presentation.Advance(.79f);
                Require(page.View.ResultRoot == null,"Result remains hidden before 0.8 fresh foreground seconds: "+name);
                var expand = name == "terminal-lockout" ? DialogScoreSheetChecks.StartInShortWindow(frame) : null;
                presentation.Advance(.02f);
                DialogSheetGeometryChecks.CompleteRetiredSheets(frame);
                DialogSheetGeometryChecks.CompletePresentation(page.View.ResultRoot);
                Require(page.View.ResultRoot != null,"Result opens through the production delay: "+name);
                if (name == "terminal-lockout")
                {
                    DialogScoreSheetChecks.CheckSaveRetry(directory, page.View.ResultRoot, () =>
                    {
                        page.GetType().GetField("dirty", Flags).SetValue(page, true);
                        page.Save();
                    }, () => page.SaveError, Click, () =>
                    {
                        Report.AppendLine(DialogScoreSheetChecks.ExpandWithSaveError(page.View.ResultRoot, expand,
                            () => JsonUtility.ToJson(page.Session.Snapshot), page.SaveError));
                        Capture(name + "-save-retry");
                        Report.AppendLine(DialogScoreSheetChecks.CheckRaster(page.View.ResultRoot, camera,
                            Path.Combine(output, name + "-resized-retry-1080-from-" + height + ".png")));
                    });
                    Report.AppendLine(DialogScoreSheetChecks.CheckRaster(page.View.ResultRoot, camera,
                        Path.Combine(output, name + "-1080-from-" + height + ".png")));
                }
                Capture(name+"-result");CheckTerminalResultLayout();
                if (name == "terminal-max-score-warning")
                    Require(page.View.ResultRoot.GetComponentsInChildren<Text>().Any(t => t.text.Contains("公共设置暂未保存")),
                        "Host save warning remains readable on the opaque score surface");
                string terminal=JsonUtility.ToJson(page.Session.Snapshot);
                DialogScreenshotAudit.TapBackdrop(page.View.ResultRoot, "回看终盘并保持得分与方块不变", () =>
                    page.View.ResultRoot == null && page.Session.Phase == TetrisSessionPhase.Ended &&
                    JsonUtility.ToJson(page.Session.Snapshot) == terminal);
                Invoke(page,"Refresh");presentation.Advance(0);
                Require(page.View.ResultRoot == null&&!page.View.OverlayRoot.gameObject.activeSelf,"Inspect keeps the final board unobscured: "+name);
                var reopen=page.GetComponentsInChildren<Button>().Single(button=>button.name=="Reopen result");
                Capture(name+"-inspect");CheckInspectionBounds(reopen,name);
                Require(page.View.ActionTargets.Values.All(t=>!t.GetComponent<Button>().interactable),"Final board disables gameplay: "+name);
                presentation.Advance(2);page.Session.Advance(.2);
                Require(page.View.ResultRoot == null&&JsonUtility.ToJson(page.Session.Snapshot)==terminal,"Inspection stays frozen without automatic reopen: "+name);
                Click(reopen); DialogSheetGeometryChecks.CompletePresentation(page.View.ResultRoot);Capture(name+"-reopen");
                Require(page.View.ResultRoot != null&&JsonUtility.ToJson(page.Session.Snapshot)==terminal,"Real result entry preserves terminal state: "+name);
                var result = page.View.ResultRoot;
                Click(result.GetComponentsInChildren<Button>().Single(b => b.name == "查看棋盘"));
                DialogSheetGeometryChecks.CompleteDismissal(result);
                Require(page.View.ResultRoot == null && JsonUtility.ToJson(page.Session.Snapshot) == terminal,
                    "Explicit inspection keeps the same board and score: " + name);
                Click(page.GetComponentsInChildren<Button>().Single(b => b.name == "Reopen result"));
            }
            private void CheckTerminalResultLayout()
            {
                var result=page.View.ResultRoot;
                var sheet = result.GetComponentInChildren<DialogSheetLayout>();
                Require(sheet != null && !result.IsChildOf(page.View.ArenaRect) && !page.View.PauseRoot.gameObject.activeSelf,
                    "Terminal score sheet is outside the arena and the pause overlay is hidden");
                var surface = sheet.GetComponent<Image>();
                Require(surface.color == DialogUi.Surface && Mathf.Abs(Bounds(surface.rectTransform).yMin - Bounds(frame).yMin) <= 1,
                    "The opaque score surface extends to the bottom of the viewport");
                var labels = sheet.Content.GetComponentsInChildren<Text>();
                Require(labels.Any(t => t.text == "本局结束"), "The terminal sheet retains its heading");
                var rows = sheet.Content.GetComponentsInChildren<DialogMetricRow>();
                var scores = new[] { page.Session.Snapshot.Score.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    page.Session.Snapshot.Lines.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    page.BestScore.ToString(System.Globalization.CultureInfo.InvariantCulture) };
                Require(rows.Select(row => row.Label.text).SequenceEqual(new[] { "本局得分", "消除行数", "最高纪录" }) &&
                    rows.Select(row => row.Value.text).SequenceEqual(scores), "All three metrics retain their actual values");
                Require(rows.All(row => row.Label.color == UiFactory.Ink && row.Value.color == UiFactory.Ink
                    && row.Label.alignment == TextAnchor.MiddleLeft && row.Value.alignment == TextAnchor.MiddleRight),
                    "Metrics use dark ink and a shared pair of reading columns");
                var buttons = sheet.Content.GetComponentsInChildren<DialogMenuButton>();
                Require(buttons.Length == 2 && buttons[0].ActionGroup == buttons[1].ActionGroup &&
                    buttons[0].name == "再来一局" && buttons[1].name == "查看棋盘", "Both terminal actions use the same group");
                var clipped = labels.Where(t => t.preferredHeight > t.rectTransform.rect.height + 1)
                    .Select(t => $"{t.text} ({t.preferredHeight:F1}/{t.rectTransform.rect.height:F1})").ToArray();
                Require(clipped.Length == 0, "Terminal labels fit at the current viewport size. " + string.Join(", ", clipped));
            }
            private void CheckInspectionBounds(Button reopen,string context)
            {
                Canvas.ForceUpdateCanvases();Rect entry=Bounds(reopen.GetComponent<RectTransform>()),safe=Bounds(frame);
                CheckTerminalBounds(entry.xMin>=safe.xMin-.5f&&entry.xMax<=safe.xMax+.5f&&entry.yMin>=safe.yMin-.5f&&entry.yMax<=safe.yMax+.5f,context+" entry stays inside safe page");
                CheckTerminalBounds(!entry.Overlaps(Bounds(page.View.BoardRect)),context+" entry avoids board");
                foreach(var button in frame.GetComponentsInChildren<Button>())
                    if(button!=reopen&&button.gameObject.activeInHierarchy)
                        CheckTerminalBounds(!entry.Overlaps(Bounds(button.GetComponent<RectTransform>())),context+" entry avoids control "+button.name);
                foreach(var text in frame.GetComponentsInChildren<Text>())
                    if(text.gameObject.activeInHierarchy&&text.enabled&&text.color.a>0&&!string.IsNullOrWhiteSpace(text.text)&&!text.transform.IsChildOf(reopen.transform))
                        CheckTerminalBounds(!entry.Overlaps(Bounds(text.rectTransform)),context+" entry avoids visible text "+text.name+"="+text.text);
            }
            private void CheckTerminalBounds(bool valid,string message)
            {checks++;if(!valid){terminalLayoutErrors.Add("388x"+height+" "+message);Report.AppendLine("FAIL "+message);}}
            private Button DialogAction(string label)
            {
                var overlay = (GameObject)Get(host, "modal");
                return overlay.GetComponentsInChildren<Button>().Single(button => button.name == label);
            }
            private void Click(Button button)
            {
                var rect = (RectTransform)button.transform;
                DialogSheetGeometryChecks.CompleteRetiredSheets(frame);
                DialogSheetGeometryChecks.CompletePresentation(rect);
                rect.GetComponentInParent<DialogSheetLayout>()?.Reveal(rect);
                SetLayer(frame.parent);Canvas.ForceUpdateCanvases();camera.Render();Canvas.ForceUpdateCanvases();
                var data=new PointerEventData(EventSystem.current)
                {position=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(rect.rect.center)),button=PointerEventData.InputButton.Left};
                var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
                Require(hits.Count>0&&(hits[0].gameObject==button.gameObject||hits[0].gameObject.transform.IsChildOf(button.transform)),
                    "Top rendered UGUI hit reaches "+button.name+"; actual="+(hits.Count==0?"none":hits[0].gameObject.name));
                ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerClickHandler);
            }
            private void Capture(string name)
            {
                page.View.RefreshLayout();SetLayer(frame.parent);Canvas.ForceUpdateCanvases();camera.Render();var old=RenderTexture.active;RenderTexture.active=texture;
                var image=new Texture2D(388,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,388,height),0,0);image.Apply();
                string path=Path.Combine(output,name+"-388x"+height+".png");File.WriteAllBytes(path,image.EncodeToPNG());
                if(name.StartsWith("terminal-",StringComparison.Ordinal))Report.AppendLine("SCREENSHOT "+path);
                Object.DestroyImmediate(image);RenderTexture.active=old;
            }
            public void Dispose(){page.Leave();Object.DestroyImmediate(root);texture.Release();Object.DestroyImmediate(texture);if(Directory.Exists(directory))Directory.Delete(directory,true);}
        }
        private sealed class Runner:MonoBehaviour{}
    }
}

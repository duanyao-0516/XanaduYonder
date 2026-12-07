using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XanaduYonder.Core.BakeryBasket;

namespace XanaduYonder.Runtime.BakeryBasket
{
    internal sealed class BakeryPage : MonoBehaviour
    {
        private static readonly GameContentColumn ContentColumn = new GameContentColumn(UiFactory.DesignWidth, 32);
        internal const string DisplayName = "抓大鹅";
        private const float HighlightTime = .085f;
        private const float FlightTime = .29f;
        private const float MatchTime = .17f;
        private readonly System.Random entryRandom = new System.Random();
        private BakeryWorld world;
        private readonly Dictionary<BakeryTheme, BakeryModelCache> modelsByTheme = new Dictionary<BakeryTheme, BakeryModelCache>();
        private BakeryRound round;
        private RawImage image;
        private BakeryPointer input;
        private Button moveOutButton, collectButton, shuffleButton;
        private readonly Button[] reserveButtons = new Button[BakeryRound.ReserveSlotCount];
        private Text score, bottom, observation, message, clock;
        private Text moveOutLabel, collectLabel, shuffleLabel;
        private BakeryPreferences preferences;
        private GameFeedback feedback;
        private Func<bool> hostAcceptsInput, sound, haptics;
        private Action showResult;
        private int displayedSeconds = -1;
        private bool resultRequested, skipClockFrame;
        private bool warnedLastSlot;
        private float lastSlotWarningTime;
        private CanvasGroup lastSlotHint;
        private bool entranceCountsPending;
        private bool waitingForRest;
        private float restTimer, accumulator, pressedAt;
        private int pressed = -1;
        private readonly List<Flight> flights = new List<Flight>();
        private readonly List<int> displayedTray = new List<int>(BakeryRound.SlotCount);
        private int[] matching;
        private readonly int[] matchSlots = new int[3];
        private float matchElapsed;
        private Flight[] collecting;
        private float collectElapsed;
        internal BakeryWorld World => world;
        internal BakeryRound Round => round;
        internal IReadOnlyList<int> DisplayedTray => displayedTray;
        internal BakeryTheme ActiveTheme { get; private set; }

        private sealed class Flight
        {
            public int Id, Slot;
            public int[] Match;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Elapsed, Scale;
            public bool FromReserve;
        }

        internal void Initialize(RectTransform root, Action lobby, Func<bool> acceptsInput, Func<bool> soundEnabled,
            Func<bool> hapticsEnabled, GameFeedback commonFeedback, BakeryPreferences display, Action help, Action settings,
            Action onResult = null)
        {
            hostAcceptsInput = acceptsInput;
            sound = soundEnabled;
            haptics = hapticsEnabled;
            feedback = commonFeedback;
            preferences = display;
            showResult = onResult;

            var nav = UiFactory.Band(root, "Bakery navigation", 0, 102, 0);
            var slots = ContentColumn.Navigation(size: 62);
            UiFactory.NavigationButton(nav, UiIconKind.Home, lobby, slots);
            bottom = UiFactory.Label(nav, "", 126, 34, 246, 62, 19, UiFactory.Ink);
            score = UiFactory.Label(nav, "", 374, 34, 148, 62, 22, UiFactory.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.NavigationButton(nav, UiIconKind.Book, help, slots);
            UiFactory.NavigationButton(nav, UiIconKind.Settings, settings, slots);

            var heading = UiFactory.Band(root, "Bakery heading", 105, 120, .10f);
            UiFactory.Label(heading, DisplayName, ContentColumn.Inset, 0, 406, 73, 59, UiFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            clock = UiFactory.Label(heading, "", 456, 0, 232, 73, 32, UiFactory.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.Label(heading, "轻按看轮廓，松手取走。三件同类一起消除。", ContentColumn.Inset, 77, ContentColumn.Width, 38, 22, UiFactory.Muted);

            var table = UiFactory.Band(root, "Bakery play table", 240, BakeryWorld.ViewHeight, .42f);
            var stage = UiFactory.Panel(table, "Bakery board", ContentColumn.Inset, 0, BakeryWorld.ViewWidth, BakeryWorld.ViewHeight,
                UiFactory.Hex("EEE8DA")).rectTransform;
            UiFactory.Panel(stage, "Reserve background", 14, BakeryWorld.ReserveTop - 6, 628, 66, UiFactory.Hex("E5D9C0"));
            for (int i = 0; i < BakeryRound.ReserveSlotCount; i++)
                UiFactory.Panel(stage, "Bakery reserve " + (i + 1), BakeryWorld.ReserveLeft + i * BakeryWorld.ReservePitch,
                    BakeryWorld.ReserveTop, BakeryWorld.ReserveWidth, BakeryWorld.ReserveHeight, UiFactory.Hex("FFF5DF"));
            UiFactory.Panel(stage, "Tray background", 14, BakeryWorld.TrayTop - 9, 628, 90, UiFactory.Hex("C8D8D5"));
            for (int i = 0; i < BakeryRound.SlotCount; i++)
                UiFactory.Panel(stage, "Bakery slot " + (i + 1), BakeryWorld.TrayLeft + i * BakeryWorld.SlotPitch,
                    BakeryWorld.TrayTop, BakeryWorld.SlotWidth, BakeryWorld.SlotHeight, UiFactory.Hex("FFFAEF"));
            var screen = UiFactory.Rect(stage, "Bakery 3D viewport", 0, 0, BakeryWorld.ViewWidth, BakeryWorld.ViewHeight);
            image = screen.gameObject.AddComponent<RawImage>();
            input = screen.gameObject.AddComponent<BakeryPointer>();
            input.Initialize(this, screen);
            for (int i = 0; i < reserveButtons.Length; i++)
            {
                int slot = i;
                var hit = UiFactory.Panel(stage, "Return reserve " + (i + 1),
                    BakeryWorld.ReserveLeft + i * BakeryWorld.ReservePitch, BakeryWorld.ReserveTop,
                    BakeryWorld.ReserveWidth, BakeryWorld.ReserveHeight, Color.clear, false);
                reserveButtons[i] = UiFactory.ConfigureButton(hit, () => ReturnFromReserve(slot));
            }
            var status = UiFactory.Panel(stage, "Bakery result text", 62, 633, 532, 42, UiFactory.Paper);
            message = UiFactory.Label(status.transform, "", 12, 0, 508, 42, 23, UiFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var hint = UiFactory.Panel(stage, "Market last slot", 198, 351, 260, 60, new Color(.09f, .10f, .10f, .78f));
            UiFactory.Label(hint.transform, "仅剩一个空位", 8, 0, 244, 60, 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            lastSlotHint = hint.gameObject.AddComponent<CanvasGroup>();
            lastSlotHint.interactable = false;
            lastSlotHint.blocksRaycasts = false;
            hint.gameObject.SetActive(false);

            var primaryActions = UiFactory.Band(root, "Bakery actions", 1132, 66, .79f);
            moveOutButton = UiFactory.Button(primaryActions, "移出 3 件", 32, 0, 208, 66, () => MoveOut());
            moveOutLabel = moveOutButton.GetComponentInChildren<Text>();
            collectButton = UiFactory.Button(primaryActions, "凑齐", 256, 0, 208, 66, () => CollectMatch());
            shuffleButton = UiFactory.Button(primaryActions, "打乱", 480, 0, 208, 66, () => ShuffleRemaining());
            collectLabel = collectButton.GetComponentInChildren<Text>();
            shuffleLabel = shuffleButton.GetComponentInChildren<Text>();
            var notes = UiFactory.Band(root, "Bakery observation", 1210, 54, .86f);
            observation = UiFactory.Label(notes, "", 32, 0, 656, 46, 19, UiFactory.Muted, TextAnchor.MiddleCenter);
            ResultPresentation.For(this, root).SetReopenSlot((RectTransform)observation.transform, observation);
        }

        internal void Enter(bool animateOpening = true)
        {
            gameObject.SetActive(true);
            ActiveTheme = preferences.ChooseForEntry(entryRandom);
            StartRound(animateOpening);
        }

        internal void Leave()
        {
            input?.Clear();
            ResultPresentation.Clear(this);
            ReleaseWorldAndModels();
            gameObject.SetActive(false);
        }

        internal void Suspend()
        {
            if (world != null) input.Clear();
            skipClockFrame = true;
        }

        internal void StartRound(bool animateOpening = false)
        {
            input.Clear();
            world?.Dispose();
            world = null;
            ResultPresentation.Clear(this);
            resultRequested = false;
            warnedLastSlot = false;
            lastSlotWarningTime = 0;
            skipClockFrame = true;
            displayedSeconds = -1;
            pressed = -1;
            flights.Clear();
            collecting = null;
            displayedTray.Clear();
            matching = null;
            waitingForRest = false;
            accumulator = 0;
            var catalog = BakeryThemeCatalog.Get(ActiveTheme);
            round = catalog.CreateRound(BakeryOpeningPoses.Seed);
            if (!modelsByTheme.TryGetValue(ActiveTheme, out var models))
            {
                models = new BakeryModelCache(catalog);
                modelsByTheme.Add(ActiveTheme, models);
            }
            world = new BakeryWorld(image, round, BakeryOpeningPoses.Seed, ActiveTheme,
                animateOpening: animateOpening, models: models);
            entranceCountsPending = world.IsEntering;
            observation.text = "";
            clock.gameObject.SetActive(ActiveTheme == BakeryTheme.Produce);
            RefreshClock();
            ApplyDisplay();
        }

        internal void ChangeTheme(BakeryTheme theme)
        {
            ActiveTheme = theme;
            StartRound(true);
        }

        internal void ApplyDisplay()
        {
            bottom.gameObject.SetActive(preferences.ShowBottom);
            score.gameObject.SetActive(preferences.ShowRemaining);
            if (world.IsEntering) bottom.text = "";
            else RefreshBottom();
            RefreshProgress();
        }

        private void RefreshClock()
        {
            if (ActiveTheme != BakeryTheme.Produce) return;
            int seconds = Mathf.CeilToInt(round.RemainingSeconds);
            if (seconds == displayedSeconds) return;
            displayedSeconds = seconds;
            clock.text = $"{seconds / 60}:{seconds % 60:00}";
        }

        private bool CanAct => world != null && collecting == null && round.Phase == BakeryPhase.Playing && hostAcceptsInput();

        internal bool Press(Vector2 viewport)
        {
            if (!CanAct || pressed >= 0) return false;
            if (world.IsEntering)
            {
                world.FinishEntrance();
                return false;
            }
            pressed = world.Pick(viewport);
            if (pressed < 0) return false;
            pressedAt = Time.unscaledTime;
            world.Mark(pressed);
            world.Render();
            return true;
        }

        internal void Release(bool take)
        {
            if (pressed < 0) return;
            int id = pressed;
            pressed = -1;
            if (!take || !CanAct)
            {
                world.Mark(-1);
                world.Render();
                return;
            }
            int slot = round.NextTraySlot(id);
            int[] match = round.Take(id);
            EnqueueFlight(id, slot, match, -Mathf.Max(.035f, HighlightTime - (Time.unscaledTime - pressedAt)));
            world.RemoveFromBasket(id);
            waitingForRest = true;
            restTimer = .60f;
            RefreshProgress();
        }

        private void EnqueueFlight(int id, int slot, int[] match, float offset, bool fromReserve = false)
        {
            var piece = world.Pieces[id];
            flights.Add(new Flight
            {
                Id = id, Slot = slot, Match = match,
                Position = piece.Root.position, Rotation = piece.Root.rotation,
                Elapsed = offset, Scale = piece.Root.localScale.x, FromReserve = fromReserve
            });
        }

        private bool TraySettled => flights.Count == 0 && matching == null && collecting == null;
        private bool CanTransfer => world != null && hostAcceptsInput() && pressed < 0 && TraySettled;

        internal bool MoveOut()
        {
            if (!CanTransfer || !round.MoveOut()) return false;
            displayedTray.Clear();
            displayedTray.AddRange(round.Tray);
            PlaceDisplayedTray();
            PlaceReserve();
            feedback?.Pulse(haptics());
            RefreshProgress();
            world.Render();
            return true;
        }

        internal bool ReturnFromReserve(int slot)
        {
            if (!CanTransfer || slot < 0 || slot >= round.Reserve.Count) return false;
            int id = round.Reserve[slot];
            int traySlot = round.NextTraySlot(id);
            int[] match = round.ReturnFromReserve(slot);
            if (match == null) return false;
            EnqueueFlight(id, traySlot, match, 0, fromReserve: true);
            RefreshProgress();
            return true;
        }

        internal bool CollectMatch()
        {
            if (!CanTransfer || world.IsEntering) return false;
            var ids = round.CollectMatch();
            if (ids == null) return false;
            int target = displayedTray.IndexOf(ids[0]);
            collecting = new Flight[ids.Length];
            collectElapsed = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                var piece = world.Pieces[ids[i]];
                collecting[i] = new Flight { Id = ids[i], Slot = target, Match = ids, Position = piece.Root.position,
                    Rotation = piece.Root.rotation, Scale = piece.Root.localScale.x };
                if (piece.InBasket) world.RemoveFromBasket(ids[i]);
            }
            PlaceReserve();
            waitingForRest = true;
            restTimer = .6f;
            RefreshProgress();
            return true;
        }

        internal bool ShuffleRemaining()
        {
            if (!CanTransfer || world.IsEntering || !round.CanShuffle) return false;
            if (!world.ShuffleRemaining())
            {
                observation.text = "当前没有可换位的物件，打乱次数已保留。";
                return false;
            }
            round.UseShuffle();
            observation.text = "篮中物件已重新排列。";
            waitingForRest = true;
            restTimer = .6f;
            feedback?.Pulse(haptics());
            RefreshProgress();
            return true;
        }

        private void PlaceReserve()
        {
            for (int i = 0; i < round.Reserve.Count; i++) world.PlaceReserve(round.Reserve[i], i);
        }

        private void PlaceDisplayedTray()
        {
            for (int i = 0; i < displayedTray.Count; i++) world.PlaceTray(displayedTray[i], i);
        }

        private void Update()
        {
            if (world != null) Advance(Time.unscaledDeltaTime);
        }

        internal void Advance(float delta, bool render = true)
        {
            if (!hostAcceptsInput())
            {
                skipClockFrame = true;
                return;
            }
            if (world.IsEntering)
            {
                world.AdvanceEntrance(Mathf.Min(delta, .10f), render);
                return;
            }
            if (!skipClockFrame)
            {
                var previous = round.Phase;
                round.AdvanceClock(delta);
                RefreshClock();
                if (previous != round.Phase)
                {
                    input.Clear();
                    RefreshProgress();
                }
            }
            skipClockFrame = false;
            delta = Mathf.Min(delta, .10f);
            if (entranceCountsPending)
            {
                entranceCountsPending = false;
                RefreshBottom();
                RefreshProgress();
            }
            bool animated = !TraySettled;
            accumulator += delta;
            while (accumulator >= BakeryWorld.Step)
            {
                accumulator -= BakeryWorld.Step;
                world.Simulate();
            }
            if (matching != null) AdvanceMatch(delta);
            if (collecting != null)
            {
                collectElapsed += delta;
                float t = Mathf.Clamp01(collectElapsed / FlightTime);
                foreach (var item in collecting)
                    world.MoveToTray(item.Id, item.Slot, item.Position, item.Rotation, item.Scale, t);
                if (t >= 1)
                {
                    BeginMatch(collecting[0].Match, collecting[0].Slot);
                    collecting = null;
                    feedback?.Play(true, sound(), haptics());
                    RefreshProgress();
                }
            }
            if (flights.Count > 0) AdvanceFlights(delta);
            if (waitingForRest)
            {
                restTimer -= delta;
                if (restTimer <= 0) { waitingForRest = false; RefreshBottom(); }
            }
            if (lastSlotWarningTime > 0)
            {
                lastSlotWarningTime -= delta;
                lastSlotHint.alpha = Mathf.Clamp01(Mathf.Min(lastSlotWarningTime, 1.08f - lastSlotWarningTime) / .045f);
                if (lastSlotWarningTime <= 0) RefreshProgress();
            }
            if (render) world.RenderWhenChanged(animated);
        }

        private void AdvanceFlights(float delta)
        {
            for (int index = 0; index < flights.Count; index++)
            {
                var flight = flights[index];
                // Every piece can fly at once. Only the oldest can land, once the tray has finished clearing.
                float limit = index == 0 && matching == null ? FlightTime : FlightTime * .76f;
                flight.Elapsed = Mathf.Min(flight.Elapsed + delta, limit);
                if (flight.Elapsed < 0) continue;
                if (world.Selected == flight.Id) world.Mark(-1);
                world.MoveToTray(flight.Id, flight.Slot, flight.Position, flight.Rotation, flight.Scale, flight.Elapsed / FlightTime);
                if (index == 0 && matching == null && flight.Slot < displayedTray.Count)
                {
                    float slide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.50f * FlightTime, FlightTime, flight.Elapsed));
                    for (int i = flight.Slot; i < displayedTray.Count; i++)
                        world.SlideTray(displayedTray[i], i, i + 1, slide);
                }
                if (flight.Elapsed < FlightTime) continue;
                flights.RemoveAt(index--);
                displayedTray.Insert(flight.Slot, flight.Id);
                if (flight.FromReserve) PlaceReserve();
                if (flight.Match.Length > 0)
                {
                    BeginMatch(flight.Match);
                }
                feedback?.Play(flight.Match.Length > 0, sound(), haptics());
                RefreshProgress();
            }
        }

        private void BeginMatch(int[] ids, int collectedAt = -1)
        {
            matching = ids;
            matchElapsed = 0;
            if (ActiveTheme != BakeryTheme.Produce) return;
            for (int i = 0; i < ids.Length; i++)
                matchSlots[i] = collectedAt >= 0 ? collectedAt : displayedTray.IndexOf(ids[i]);
        }

        private void AdvanceMatch(float delta)
        {
            matchElapsed += delta;
            float fraction = Mathf.Clamp01(matchElapsed / MatchTime);
            for (int i = 0; i < matching.Length; i++)
            {
                if (ActiveTheme == BakeryTheme.Produce && matchSlots[i] != matchSlots[1])
                    world.SlideTray(matching[i], matchSlots[i], matchSlots[1], Mathf.SmoothStep(0, 1, fraction));
                world.ShrinkMatch(matching[i], fraction);
            }
            if (fraction < 1) return;
            foreach (int id in matching) displayedTray.Remove(id);
            matching = null;
            PlaceDisplayedTray();
            RefreshProgress();
        }

        private void RefreshProgress()
        {
            score.text = $"篮中 {round.Remaining} / {round.PieceCount}";
            moveOutButton.interactable = TraySettled && round.CanMoveOut;
            collectButton.interactable = TraySettled && !world.IsEntering && round.CanCollectMatch;
            shuffleButton.interactable = TraySettled && !world.IsEntering && round.CanShuffle;
            collectLabel.text = round.CollectUsed ? "凑齐 ×0" : "凑齐 ×1";
            shuffleLabel.text = round.ShuffleUsed ? "打乱 ×0" : "打乱 ×1";
            int moveCount = round.CanMoveOut ? round.MoveOutCount : BakeryRound.MaxMoveOutCount;
            moveOutLabel.text = $"移出 {moveCount} 件";
            for (int i = 0; i < reserveButtons.Length; i++)
                reserveButtons[i].interactable = TraySettled && round.Phase == BakeryPhase.Playing && i < round.Reserve.Count;
            bool lastSlot = ActiveTheme == BakeryTheme.Produce && round.Phase == BakeryPhase.Playing &&
                round.Tray.Count == BakeryRound.SlotCount - 1;
            if (!lastSlot) { warnedLastSlot = false; lastSlotWarningTime = 0; }
            else if (TraySettled && !warnedLastSlot) { warnedLastSlot = true; lastSlotWarningTime = 1.08f; lastSlotHint.alpha = 0; }
            lastSlotHint.gameObject.SetActive(lastSlotWarningTime > 0 && TraySettled);
            message.text = !TraySettled ? "" :
                round.Phase == BakeryPhase.Cleared ? "篮子清空了！" :
                round.Phase == BakeryPhase.TimedOut ? "时间到了" :
                round.Phase == BakeryPhase.Full ? (round.CanMoveOut ? $"消除栏满了，可以移出 {moveCount} 件。" :
                    round.CanCollectMatch ? "消除栏满了，可以用凑齐消除一组。" : "消除栏满了，重开再试。") :
                round.Remaining == 0 && round.Reserve.Count > 0 ? "点暂存物件，放回消除栏消除。" : "";
            message.transform.parent.gameObject.SetActive(message.text.Length > 0);
            if (!resultRequested && showResult != null && TraySettled && IsFinal)
            {
                resultRequested = true;
                showResult();
            }
        }

        internal bool IsFinal => round != null && round.IsFinal;

        private void RefreshBottom()
        {
            if (!preferences.ShowBottom) return;
            List<int> ids = world.BottomSmall();
            bottom.text = $"篮底小件 {ids.Count}  ·  可点约 {world.VisibleCount(ids)}";
        }

        private void OnDisable() => Suspend();
        private void OnDestroy() => ReleaseWorldAndModels();

        private void ReleaseWorldAndModels()
        {
            world?.Dispose();
            world = null;
            foreach (var models in modelsByTheme.Values) models.Dispose();
            modelsByTheme.Clear();
        }
    }

    internal sealed class BakeryPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, ICancelHandler
    {
        private BakeryPage owner;
        private RectTransform viewport;
        private int? pointer;
        private Vector2 start;

        internal void Initialize(BakeryPage page, RectTransform area) { owner = page; viewport = area; }

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue || data.button != PointerEventData.InputButton.Left || !Position(data, out start)) return;
            if (owner.Press(start)) pointer = data.pointerId;
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer == data.pointerId && !WithinTap(data)) Clear();
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (pointer != data.pointerId) return;
            pointer = null;
            bool cancelledTouch = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId == data.pointerId && touch.phase == TouchPhase.Canceled) cancelledTouch = true;
            }
            owner.Release(!cancelledTouch && WithinTap(data));
        }

        public void OnCancel(BaseEventData data) => Clear();

        internal void Clear()
        {
            if (!pointer.HasValue) return;
            pointer = null;
            owner.Release(false);
        }

        private bool WithinTap(PointerEventData data) => Position(data, out var at) &&
            at.x >= 0 && at.x <= 1 && at.y >= BakeryWorld.PickBottom && at.y <= 1 && (at - start).sqrMagnitude <= .035f * .035f;

        private bool Position(PointerEventData data, out Vector2 position)
        {
            position = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.pressEventCamera, out var local)) return false;
            var bounds = viewport.rect;
            position = new Vector2((local.x - bounds.xMin) / bounds.width, (local.y - bounds.yMin) / bounds.height);
            return true;
        }
    }
}

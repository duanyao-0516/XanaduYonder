using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XanaduYonder.Core;
using XanaduYonder.Runtime;
using XanaduYonder.Core.BakeryBasket;
using XanaduYonder.Runtime.BakeryBasket;

namespace XanaduYonder.EditorTools
{
    public static partial class BakeryBasketChecks
    {
        // The dialog is requested by the page through the same host callback and timing gate as on device.
        private sealed class MarketResultHost : IDisposable
        {
            private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;
            private readonly AppController shell;
            internal readonly BakeryPreferences Preferences;

            internal MarketResultHost(Canvas canvas, BakeryPage page, BakeryPreferences preferences)
            {
                Preferences = preferences;
                var host = new GameObject("Market result host");
                host.SetActive(false);
                shell = host.AddComponent<AppController>();
                Set("canvasRoot", (RectTransform)canvas.transform);
                Set("bakeryPage", page);
                Set("bakeryPreferences", preferences);
                Set("data", new SaveData());
                var field = typeof(AppController).GetField("activePage", Members);
                field.SetValue(shell, Enum.Parse(field.FieldType, "BakeryBasket"));
                Set("focused", true);
            }

            internal GameObject Modal => (GameObject)typeof(AppController).GetField("modal", Members).GetValue(shell);
            private void Set(string name, object value) => typeof(AppController).GetField(name, Members).SetValue(shell, value);
            private void Call(string name) => typeof(AppController).GetMethod(name, Members).Invoke(shell, null);
            internal void OpenSettings() => Call("OpenBakerySettings");
            internal void OpenHelp() => Call("ShowBakeryHelp");
            internal void RequestResult() => Call("ShowBakeryResult");

            internal void Inspect(BakeryPage page, Camera camera, string filename, string message)
            {
                var round = page.Round;
                var phase = round.Phase;
                var inspection = page.GetComponent<ResultPresentation>();
                Require(page.IsFinal && inspection != null && Modal == null, filename + " preserves the board before presenting the result");
                inspection.Advance(.1f);
                inspection.Advance(.81f);
                var modal = Modal;
                Require(modal && modal.GetComponentInChildren<DialogSheetLayout>() &&
                    modal.GetComponentsInChildren<Text>().Any(label => label.text.Contains(message)),
                    filename + " has its matching result message in a bottom sheet");
                foreach (var child in modal.GetComponentsInChildren<Transform>()) child.gameObject.layer = 5;
                DialogSheetGeometryChecks.CompletePresentation(modal.transform);
                Capture(camera, filename + ".png");
                DialogScreenshotAudit.CaptureCurrent(modal.transform);
                DialogScreenshotAudit.TapBackdrop(modal.transform, "回看同一篮终局", () =>
                    Modal == null && page.Round == round && round.Phase == phase && ResultPresentation.IsInspecting(page));
                UnityEngine.Object.DestroyImmediate(modal);
                var reopen = page.GetComponentsInChildren<Button>().Single(button => button.name == "Reopen result");
                reopen.onClick.Invoke();
                Require(Modal != null && page.Round == round, filename + " can reopen the same result");
                var reopened = Modal;
                var restart = reopened.GetComponentsInChildren<Button>().Single(button =>
                    button.GetComponentInChildren<Text>().text == "再来一局");
                restart.onClick.Invoke();
                DialogSheetGeometryChecks.CompleteDismissal(reopened.transform);
                Require(Modal == null && page.Round != round && !page.IsFinal,
                    filename + " restarts from the result with a fresh round");
                UnityEngine.Object.DestroyImmediate(reopened);
                page.World.FinishEntrance(false);
                Advance(page, 1, false);
            }

            public void Dispose()
            {
                Call("CloseModal");
                UnityEngine.Object.Destroy(shell.gameObject);
            }
        }

        // Every sample goes through the same visible-triangle picker as a player's tap.
        private sealed class MarketSurface
        {
            internal const int StandardGrid = 48;
            internal readonly int Grid;
            internal readonly int[] Ids;
            internal readonly Dictionary<int, List<int>> Cells = new Dictionary<int, List<int>>();
            private readonly Rect mouth;

            internal MarketSurface(BakeryWorld world, Rect mouth, int grid = StandardGrid)
            {
                Grid = grid;
                Ids = new int[grid * grid];
                this.mouth = mouth;
                for (int i = 0; i < Ids.Length; i++)
                {
                    int id = Ids[i] = world.Pick(Point(i));
                    if (id < 0) continue;
                    if (!Cells.TryGetValue(id, out var points)) Cells[id] = points = new List<int>();
                    points.Add(i);
                }
            }

            internal Vector2 Point(int i)
            {
                return new Vector2(
                    mouth.xMin + mouth.width * ((i % Grid + .5f) / Grid),
                    mouth.yMin + mouth.height * ((i / Grid + .5f) / Grid));
            }

            internal int VisibleSpan(List<int> cells) => Math.Max(
                cells.Max(i => i % Grid) - cells.Min(i => i % Grid) + 1,
                Mathf.RoundToInt((cells.Max(i => i / Grid) - cells.Min(i => i / Grid) + 1) *
                    mouth.height * BakeryWorld.ViewHeight / (mouth.width * BakeryWorld.ViewWidth)));

            internal Vector2 VisibleCenter(List<int> cells) => new Vector2(
                (cells.Min(i => i % Grid) + cells.Max(i => i % Grid) + 1) / (2f * Grid),
                1 - (cells.Min(i => i / Grid) + cells.Max(i => i / Grid) + 1) / (2f * Grid));

            internal (float area, float width) LargestPile()
            {
                var visited = new bool[Ids.Length];
                var queue = new Queue<int>();
                int largest = 0, width = 0;
                for (int i = 0; i < Ids.Length; i++)
                {
                    if (Ids[i] < 0 || visited[i]) continue;
                    visited[i] = true;
                    queue.Enqueue(i);
                    int count = 0, left = Grid, right = -1;
                    while (queue.Count > 0)
                    {
                        int at = queue.Dequeue(), x = at % Grid, y = at / Grid;
                        count++;
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy, next = yy * Grid + xx;
                                if (xx < 0 || yy < 0 || xx >= Grid || yy >= Grid || visited[next] || Ids[next] < 0) continue;
                                visited[next] = true;
                                queue.Enqueue(next);
                            }
                    }
                    if (count > largest) { largest = count; width = right - left + 1; }
                }
                return ((float)largest / Ids.Length, (float)width / Grid);
            }
        }

        private static Rect ProjectMarketMouth(BakeryWorld world)
        {
            var basket = world.Pieces[0].Root.parent.Find("Bakery basket");
            var view = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Single(camera => camera.targetTexture == world.Texture);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector3 vertex in basket.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                if (Mathf.Abs(vertex.y - world.Depth) > .10f) continue;
                Vector2 screen = view.WorldToViewportPoint(basket.TransformPoint(vertex));
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void CheckMarketPlaythrough(BakeryPage page, Camera camera, MarketResultHost resultHost)
        {
            bool previousBottom = resultHost.Preferences.ShowBottom;
            resultHost.Preferences.ShowBottom = false;
            page.ApplyDisplay();
            var world = page.World;
            var round = page.Round;
            var mouth = ProjectMarketMouth(world);
            Require(mouth.width > .5f && mouth.height > .35f && mouth.yMin >= BakeryWorld.PickBottom &&
                mouth.xMin >= -.02f && mouth.xMax <= 1.02f && mouth.yMax <= 1.02f,
                "the full fixed market mouth fits the interactive viewport");
            var worldCamera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Single(item => item.targetTexture == world.Texture);
            // PNG origin is top left; the raycast grid uses lower-left Unity viewport coordinates.
            File.WriteAllText(Path.Combine(Output, "market-mouth.csv"), "left,top,right,bottom\n" + FormattableString.Invariant(
                $"{mouth.xMin * world.Texture.width:F2},{(1 - mouth.yMax) * world.Texture.height:F2},{mouth.xMax * world.Texture.width:F2},{(1 - mouth.yMin) * world.Texture.height:F2}\n"));
            var milestones = new HashSet<int> { 0, 19, 25, 43, 50, 53, 63, 69, 75, 90, 94, 100 };
            var samples = new Dictionary<int, (float area, float width)>();
            using var progress = new StreamWriter(Path.Combine(Output, "market-progress.csv"));
            using var picks = new StreamWriter(Path.Combine(Output, "market-picks.csv"));
            progress.WriteLine("groups,remaining,largest_area_pct,largest_width_pct,visible_ids,simulation_seconds,top_height_over_depth,p90_top_over_depth,median_top_over_depth");
            picks.WriteLine("pick,id,kind,matched_groups_before,visible_long_side_pct,mouth_x,mouth_y,revealed_ids_200ms,revealed_ids_500ms,mesh_long_side_pct,visible_cells,initial_height_over_depth,pickup_height_over_depth,sample_grid");
            int picked = 0, completed = 0, exposedLate = 0, largeLate = 0, reserveTransfers = 0;
            float simTime = 0;
            // Follow the filmed kind order when visible. Screen position and physical model size never participate in choosing a kind.
            // An unavailable triple may be played later as the fixture uncovers it through legal moves.
            var names = BakeryThemeCatalog.Get(BakeryTheme.Produce).Names;
            bool edgeRoute = SessionState.GetBool(EdgeRoute, false);
            bool noHelp = SessionState.GetBool(NoHelpRoute, false);
            var sourceOrder = File.ReadLines("docs/research/goose-market-match-log.csv").Skip(1).Select(line =>
            {
                var name = line.Split(',')[3];
                int index = Array.IndexOf(names, name == "土豆状圆块" ? "土豆" : name);
                if (index < 0) throw new InvalidDataException("No playable market model for " + name);
                return index;
            }).ToList();
            Require(sourceOrder.Count == 100, "the capture follows the complete source kind list");
            using var groupOrder = new StreamWriter(Path.Combine(Output, "market-group-order.csv"));
            groupOrder.WriteLine("match,kind,original_pending_index");
            float originY = world.Pieces[0].Root.parent.position.y;
            var initialHeight = world.Pieces.Select(piece => (piece.Rigidbody.position.y - originY) / world.Depth).ToArray();
            var surface = new MarketSurface(world, mouth);
            Record(0);
            while (picked < round.PieceCount || round.Reserve.Count > 0)
            {
                // Normal play favours a recognisable face within each kind. The edge route deliberately
                // takes any tappable identity, even through one ray cell, to exercise hard occlusion.
                if (noHelp && !surface.Cells.Keys.GroupBy(round.KindOf).Any(items =>
                    items.Count() + round.Tray.Count(heldId => round.KindOf(heldId) == items.Key) >= 3))
                    surface = new MarketSurface(world, mouth, MarketSurface.StandardGrid * 2);
                var available = surface.Cells.Keys.OrderByDescending(id => edgeRoute ? 0 : surface.Cells[id].Count)
                    .ThenBy(id => id).ToList();
                var board = available.GroupBy(round.KindOf).ToDictionary(g => g.Key, g => g.ToList());
                var held = round.Tray.GroupBy(round.KindOf).ToDictionary(g => g.Key, g => g.Count());
                var reserved = round.Reserve.GroupBy(round.KindOf).ToDictionary(g => g.Key, g => g.Count());
                // The source's smallest measurable outline is 8% of basket width. Allow narrower slivers
                // if necessary, but a player who can see a whole triple can recognize it before a single-pixel one.
                var recognizable = available.Where(id => surface.VisibleSpan(surface.Cells[id]) / (float)surface.Grid >= .08f)
                    .GroupBy(round.KindOf).ToDictionary(g => g.Key, g => g.Count());
                int free = BakeryRound.SlotCount - round.Tray.Count;
                int kind = Enumerable.Range(0, round.KindCount)
                    .Where(k => board.ContainsKey(k) || round.Reserve.Any(id => round.KindOf(id) == k))
                    .OrderByDescending(k => free >= 3 - Count(held, k) &&
                        Count(held, k) + (board.TryGetValue(k, out var safe) ? safe.Count : 0) + Count(reserved, k) >= 3)
                    .ThenByDescending(k => !edgeRoute && Count(held, k) + Count(recognizable, k) + Count(reserved, k) >= 3)
                    .ThenByDescending(k => Count(held, k) + (board.TryGetValue(k, out var ids) ? ids.Count : 0) + Count(reserved, k) >= 3)
                    .ThenByDescending(k => Count(held, k))
                    .ThenBy(k => sourceOrder.IndexOf(k))
                    .ThenBy(k => k).DefaultIfEmpty(-1).First();
                if (kind < 0)
                    throw new InvalidOperationException($"No selectable object at {picked} market picks ({round.Remaining} remain)");
                int groupBefore = completed;
                if (round.Phase == BakeryPhase.Full)
                {
                    if (noHelp) throw new InvalidOperationException($"Unassisted route filled the tray at pick {picked} ({completed} triples)");
                    Require(page.MoveOut(), $"market full tray can make a legal move at pick {picked}");
                    reserveTransfers++;
                }
                int slot = round.Reserve.ToList().FindIndex(id => round.KindOf(id) == kind);
                if (slot >= 0)
                {
                    Require(page.ReturnFromReserve(slot), "market can return a reserved piece");
                    Advance(page, 50, false);
                    simTime += 50 * BakeryWorld.Step;
                }
                else
                {
                    var candidates = board[kind];
                    int id = candidates[0];
                    var cells = surface.Cells[id];
                    int center = cells[cells.Count / 2];
                    Vector2 point = surface.Point(center);
                    float pickHeight = (world.Pieces[id].Rigidbody.position.y - originY) / world.Depth;
                    var bounds = ProjectMesh(world.Pieces[id], worldCamera);
                    float meshSpan = Mathf.Max(bounds.width, bounds.height * BakeryWorld.ViewHeight / BakeryWorld.ViewWidth) / mouth.width;
                    Vector2 visibleCenter = surface.VisibleCenter(cells);
                    float longSide = (float)surface.VisibleSpan(cells) / surface.Grid;
                    if (!page.Press(point) || world.Selected != id)
                        throw new InvalidOperationException($"Failed to press visible market piece {id} at pick {picked}");
                    page.Release(true);
                    if (world.Pieces[id].InBasket) throw new InvalidOperationException("Release did not take the market piece");
                    picked++;
                    Advance(page, 18, false);
                    int exposed200 = NewlyExposed(cells, surface, world);
                    Advance(page, 27, false);
                    int exposed500 = NewlyExposed(cells, surface, world);
                    Advance(page, 5, false);
                    simTime += 50 * BakeryWorld.Step;
                    if (groupBefore >= 75 && longSide >= .25f) largeLate++;
                    if (groupBefore >= 50 && exposed200 > 0) exposedLate++;
                    picks.WriteLine(FormattableString.Invariant(
                        $"{picked},{id},{kind},{groupBefore},{longSide * 100:F2},{visibleCenter.x:F4},{visibleCenter.y:F4},{exposed200},{exposed500},{meshSpan * 100:F2},{cells.Count},{initialHeight[id]:F3},{pickHeight:F3},{surface.Grid}"));
                }
                surface = new MarketSurface(world, mouth);
                completed = (picked - round.Tray.Count - round.Reserve.Count) / 3;
                if (completed != groupBefore)
                {
                    int rank = sourceOrder.IndexOf(kind);
                    if (rank < 0) throw new InvalidOperationException("A matching kind is absent from the reference deal");
                    groupOrder.WriteLine($"{completed},{kind},{rank}");
                    sourceOrder.RemoveAt(rank);
                    if (milestones.Contains(completed)) Record(completed);
                }
            }
            File.WriteAllText(Path.Combine(Output, "market-run.csv"),
                $"picked,triples,reserve_transfers,collect_used,shuffle_used,recoveries\n{picked},{completed},{reserveTransfers},{(round.CollectUsed ? 1 : 0)},{(round.ShuffleUsed ? 1 : 0)},{world.Recoveries}\n");
            Debug.Log($"BAKERY_MARKET_COMPLETE picks={picked}, triples={completed}, reserveUses={reserveTransfers}, " +
                $"largePicksAfter75={largeLate}, newlyExposedAt200msAfter50={exposedLate}, recoveries={world.Recoveries}");
            Require(completed == 100 && round.Phase == BakeryPhase.Cleared && page.DisplayedTray.Count == 0 &&
                world.Recoveries == 0 && samples.Count == milestones.Count, "market clears through 300 visible taps and all 100 triples");
            Require(largeLate > 0 && exposedLate > 0,
                "the late market retains large visible picks and reveals previously covered identities within 0.2 seconds");
            Require(samples[25].area < samples[0].area && samples[50].area < samples[25].area &&
                samples[75].width < samples[50].width && samples[90].area < samples[75].area && samples[100].area == 0,
                "visible market pile narrows towards the center over a full round");

            resultHost.Inspect(page, camera, "market-cleared", "篮子清空了");
            CheckMarketTimeout(page, camera, resultHost);
            CheckMarketShuffleAvailability(page);
            CheckMarketAssists(page, camera);
            CheckFullTray(page, camera, resultHost, "market");
            resultHost.Preferences.ShowBottom = previousBottom;
            page.ApplyDisplay();

            void Record(int groups)
            {
                Require(ProjectMarketMouth(world) == mouth, "market rim stays fixed at " + groups + " triples");
                var size = surface.LargestPile();
                samples.Add(groups, size);
                world.Render();
                Capture(camera, $"market-groups-{groups:D3}.png");
                Capture(worldCamera, $"market-basket-{groups:D3}.png");
                float baseY = world.Pieces[0].Root.parent.position.y;
                var heights = world.Pieces.Where(piece => piece.InBasket).Select(piece =>
                    (piece.Renderers.Max(renderer => renderer.bounds.max.y) - baseY) / world.Depth).OrderBy(v => v).ToArray();
                float Height(float percentile) => heights.Length == 0 ? 0 :
                    heights[Mathf.RoundToInt((heights.Length - 1) * percentile)];
                progress.WriteLine(FormattableString.Invariant(
                    $"{groups},{round.Remaining},{size.area * 100:F2},{size.width * 100:F2},{surface.Cells.Count},{simTime:F2},{Height(1):F3},{Height(.90f):F3},{Height(.50f):F3}"));
                progress.Flush();
                picks.Flush();
                Debug.Log(FormattableString.Invariant($"BAKERY_MARKET_PROGRESS {groups} area={size.area:P1}, width={size.width:P1}"));
            }
        }

        private static Rect ProjectMesh(BakeryWorld.Piece piece, Camera view)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var surface in piece.Surfaces)
            {
                var transform = surface.transform.localToWorldMatrix;
                foreach (Vector3 vertex in surface.sharedMesh.vertices)
                {
                    Vector2 screen = view.WorldToViewportPoint(transform.MultiplyPoint3x4(vertex));
                    min = Vector2.Min(min, screen);
                    max = Vector2.Max(max, screen);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void CheckMarketTimeout(BakeryPage page, Camera camera, MarketResultHost host)
        {
            var round = page.Round;
            round.AdvanceClock(round.RemainingSeconds - .8f);
            host.OpenSettings();
            float before = round.RemainingSeconds;
            page.Advance(12, false);
            Require(round.RemainingSeconds == before && round.Phase == BakeryPhase.Playing,
                "the market timer is paused while reading settings");
            var settings = host.Modal;
            foreach (var child in settings.GetComponentsInChildren<Transform>()) child.gameObject.layer = 5;
            DialogScreenshotAudit.TapBackdrop(settings.transform, "回到同一菜市场对局", () => host.Modal == null && page.Round == round);
            UnityEngine.Object.DestroyImmediate(settings);
            page.Advance(12, false);
            Require(round.RemainingSeconds == before,
                "the resumed clock ignores time spent away from the board");
            page.Advance(.75f, false);
            Require(round.RemainingSeconds > 0 && round.RemainingSeconds < .1f,
                "the clock counts foreground time independently of the physics step cap");
            int visible = Enumerable.Range(0, round.PieceCount).First(id => page.World.TryFindVisiblePoint(id, out _));
            var viewport = page.GetComponentInChildren<BakeryPointer>();
            page.World.TryFindVisiblePoint(visible, out var point);
            var contact = MakePointer(page.GetComponentInParent<Canvas>(), viewport, EventSystem.current, point);
            ExecuteEvents.Execute(viewport.gameObject, contact, ExecuteEvents.pointerDownHandler);
            Require(page.World.Selected == visible, "a real pointer can press the market before the final tick");
            page.Advance(.1f, false);
            ExecuteEvents.Execute(viewport.gameObject, contact, ExecuteEvents.pointerUpHandler);
            Require(page.World.Selected == -1 && round.Phase == BakeryPhase.TimedOut && round.Remaining == round.PieceCount && round.RemainingSeconds == 0 &&
                !page.Press(new Vector2(.5f, .55f)) && !page.MoveOut() && !page.ReturnFromReserve(0),
                "zero time preserves the board and rejects further picks and transfers");
            host.Inspect(page, camera, "market-timeout", "时间到了");
            Require(page.Round.RemainingSeconds > 599, "the new market has a fresh ten minutes");
        }

        private static void CheckMarketShuffleAvailability(BakeryPage page)
        {
            page.StartRound();
            var round = page.Round;
            var world = page.World;
            // A temporary solid volume blocks every destination. The full mixed deal is still eligible
            // under the rules, so this specifically exercises a failed physical rearrangement and retry.
            var blocker = world.Pieces[0].Root.parent.Find("Bakery basket/Containment rim").GetComponent<MeshCollider>();
            var guardMesh = blocker.sharedMesh;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(cube);
            try
            {
                blocker.sharedMesh = cubeMesh;
                blocker.convex = true;
                blocker.transform.localPosition = Vector3.up * world.Depth * .5f;
                blocker.transform.localScale = new Vector3(16, world.Depth * 3, 16);
                Physics.SyncTransforms();
                Require(round.CanShuffle && !page.ShuffleRemaining() && !round.ShuffleUsed &&
                    page.GetComponentsInChildren<Text>().Any(label => label.text.Contains("打乱次数已保留")),
                    "a blocked physical rearrangement explains the failure and preserves the charge");
            }
            finally
            {
                blocker.transform.localPosition = Vector3.zero;
                blocker.transform.localScale = Vector3.one;
                blocker.convex = false;
                blocker.sharedMesh = guardMesh;
                Physics.SyncTransforms();
            }
            var initialHeights = world.Pieces.Select(piece => piece.Rigidbody.position.y).ToArray();
            int[] identities = world.Pieces.Select((piece, id) => id).Where(id => world.Pieces[id].InBasket).ToArray();
            Require(identities.Length == 300 && page.ShuffleRemaining() && world.LastShuffleChangedPieces > 0 &&
                initialHeights.Where((height, id) => Mathf.Abs(height - world.Pieces[id].Rigidbody.position.y) > .1f).Any() &&
                identities.SequenceEqual(Enumerable.Range(0, round.PieceCount).Where(id => world.Pieces[id].InBasket)) &&
                round.ShuffleUsed && !page.ShuffleRemaining(),
                "a full 300-piece shuffle lifts actual models between supports, preserves every ID, and spends one use");

            // Construct the rare end state through the ordinary rules in triples, keeping precisely
            // the three instances of one market kind. The separate full round above exercises real taps.
            page.StartRound();
            world = page.World;
            round = page.Round;
            var kinds = Enumerable.Range(0, round.PieceCount).GroupBy(round.KindOf).ToList();
            var last = kinds.First(group => group.Count() == 3).ToArray();
            foreach (var id in kinds.SelectMany(group => group).Except(last)) RemoveFixturePiece(id);
            page.ApplyDisplay();
            Require(round.Remaining == 3 && round.Tray.Count == 0 && !world.ShuffleRemaining() &&
                world.LastShuffleChangedPieces == 0 && !page.ShuffleRemaining() && !round.ShuffleUsed &&
                !page.GetComponentsInChildren<Button>().Single(button => button.name == "打乱").interactable &&
                page.GetComponentsInChildren<Text>().Any(label => label.text == "打乱 ×1"),
                "the last three identical models cannot spend the shuffle charge");
            RemoveFixturePiece(last[0]);
            RemoveFixturePiece(last[1]);
            page.ApplyDisplay();
            Require(round.Remaining == 1 && !round.CanShuffle && !page.ShuffleRemaining() && !round.ShuffleUsed &&
                !page.GetComponentsInChildren<Button>().Single(button => button.name == "打乱").interactable,
                "one remaining model disables shuffle and keeps the unused charge");

            void RemoveFixturePiece(int id)
            {
                if (round.Take(id) == null) throw new InvalidOperationException("Cannot arrange the sparse market fixture");
                world.RemoveFromBasket(id);
                world.Pieces[id].Root.gameObject.SetActive(false);
            }
        }

        private static void CheckMarketAssists(BakeryPage page, Camera camera)
        {
            page.StartRound(true);
            var round = page.Round;
            var world = page.World;
            var buttons = page.GetComponentsInChildren<Button>(true);
            var collect = buttons.Single(button => button.name == "凑齐");
            var shuffle = buttons.Single(button => button.name == "打乱");
            Require(!shuffle.interactable && !page.ShuffleRemaining() && !page.CollectMatch(),
                "the entrance protects the two free assists");
            float initialClock = round.RemainingSeconds;
            int steps = 0;
            while (world.IsEntering && steps++ < 300) page.Advance(BakeryWorld.Step, false);
            Advance(page, 1, false);
            Require(!world.IsEntering && shuffle.interactable && !collect.interactable &&
                initialClock - round.RemainingSeconds < .05f, "the market opens with the clock and free assists ready");

            var available = Enumerable.Range(0, round.PieceCount).Where(id => world.TryFindVisiblePoint(id, out _))
                .GroupBy(round.KindOf).ToArray();
            int firstKind = available.First(g => g.Count() >= 3).Key;
            int secondKind = available.First(g => g.Key != firstKind).Key;
            int first = Tap(firstKind), other = Tap(secondKind), second = Tap(firstKind);
            Require(round.Tray.SequenceEqual(new[] { first, second, other }),
                "consecutive market taps insert the later sibling next to the first even while the pieces fly");
            Advance(page, 140, false);
            Require(page.DisplayedTray.SequenceEqual(round.Tray) && collect.interactable, "the finished tray matches the logical sibling ordering");
            Require(page.MoveOut() && round.Reserve.SequenceEqual(new[] { first, second, other }), "move out preserves ordered identities");
            Require(page.ReturnFromReserve(0), "returning the first matching item from reserve succeeds");
            Advance(page, 50, false);
            int beforeCount = round.Remaining;
            collect.onClick.Invoke();
            Require(!shuffle.interactable && round.CollectUsed && !page.CollectMatch() && round.Remaining == beforeCount - 1 &&
                round.Reserve.SequenceEqual(new[] { other }) && round.Tray.Count == 0,
                "collect uses the matching reserve and one basket model exactly once");
            Advance(page, 100, false);
            Require(shuffle.interactable && page.DisplayedTray.Count == 0 && !world.Pieces[first].Root.gameObject.activeSelf &&
                !world.Pieces[second].Root.gameObject.activeSelf && world.Pieces[other].Root.gameObject.activeSelf,
                "the collected three finish animating while the unmatched reserve model stays visible");
            var remaining = world.Pieces.Select(piece => piece.InBasket).ToArray();
            var positions = world.Pieces.Select(piece => piece.Root.position).ToArray();
            shuffle.onClick.Invoke();
            Advance(page, 18, false);
            CheckMarketRim(world, camera, "200ms");
            Advance(page, 99, false);
            CheckMarketRim(world, camera, "1.3s");
            int quiet = 0;
            for (int step = 0; step < 900 && quiet < 15; step++)
            {
                Advance(page, 1, false);
                bool stable = world.Pieces.Where(piece => piece.InBasket).All(piece => piece.Rigidbody.IsSleeping() ||
                    (piece.Rigidbody.linearVelocity.sqrMagnitude < .11f * .11f && piece.Rigidbody.angularVelocity.sqrMagnitude < .8f * .8f));
                quiet = stable ? quiet + 1 : 0;
            }
            Require(quiet == 15, "the shuffled stack comes to rest");
            CheckMarketRim(world, camera, "settled");
            Require(round.ShuffleUsed && world.LastShuffleChangedPieces > 0 && !page.ShuffleRemaining() && round.Reserve.SequenceEqual(new[] { other }) &&
                round.Remaining == beforeCount - 1 && remaining.SequenceEqual(world.Pieces.Select(piece => piece.InBasket)) &&
                world.Pieces.Where((piece, id) => remaining[id] && Vector3.Distance(piece.Root.position, positions[id]) > .1f).Count() > 3 &&
                world.Recoveries == 0, "shuffle moves the remaining models, preserves identities and reserve, and costs its single use");
            Require(page.ReturnFromReserve(0), "the surviving reserve model can return after a shuffle");
            Advance(page, 50, false);
            Require(page.DisplayedTray.SequenceEqual(new[] { other }) && round.Reserve.Count == 0,
                "the last reserve return restores exactly its own tray model");

            int trioKind = Enumerable.Range(0, round.PieceCount).Where(id => round.KindOf(id) != secondKind &&
                world.TryFindVisiblePoint(id, out _)).GroupBy(round.KindOf).First(g => g.Count() >= 3).Key;
            int left = Tap(trioKind);
            Advance(page, 55, false);
            int middle = Tap(trioKind);
            Advance(page, 55, false);
            int right = Tap(trioKind);
            int frames = 0;
            while (!page.DisplayedTray.Contains(right) && frames++ < 55) Advance(page, 1, false);
            Require(page.DisplayedTray.Contains(right), "a normal third sibling enters its visible slot before vanishing");
            float initialSpan = Vector3.Distance(world.Pieces[left].Root.position, world.Pieces[right].Root.position);
            Vector3 target = world.Pieces[middle].Root.position;
            Advance(page, 8, false);
            Require(initialSpan > .001f && Vector3.Distance(world.Pieces[left].Root.position, world.Pieces[right].Root.position) < initialSpan * .85f &&
                Vector3.Distance(world.Pieces[middle].Root.position, target) < .001f,
                "both outer members of a normal market triple converge on the middle slot");
            Advance(page, 24, false);
            Require(new[] { left, middle, right }.All(id => !world.Pieces[id].Root.gameObject.activeSelf) &&
                page.DisplayedTray.SequenceEqual(new[] { other }), "the trio then vanishes and leaves the unrelated model in place");

            int Tap(int kind)
            {
                int id = Enumerable.Range(0, round.PieceCount).First(candidate => round.KindOf(candidate) == kind &&
                    world.TryFindVisiblePoint(candidate, out _));
                if (!world.TryFindVisiblePoint(id, out var point) || !page.Press(point) || world.Selected != id)
                    throw new InvalidOperationException("Market tray fixture could not tap a visible surface");
                page.Release(true);
                Advance(page, 2, false);
                return id;
            }
        }

        private static void CheckClassicResults(BakeryPage page, Camera camera, MarketResultHost host, string stem)
        {
            page.StartRound();
            var round = page.Round;
            var world = page.World;
            page.Advance(610, false);
            Require(float.IsPositiveInfinity(round.RemainingSeconds) && round.Phase == BakeryPhase.Playing,
                stem + " remains untimed");
            // Leave one whole trio on its original supports. All earlier removals go through
            // the rule engine, then the final three are taken via exposed model surfaces.
            var ids = Enumerable.Range(0, round.PieceCount).ToArray();
            var trio = ids.Where(id => world.TryFindVisiblePoint(id, out _)).GroupBy(round.KindOf)
                .First(group => group.Count() >= 3).Take(3).ToArray();
            foreach (int id in ids.Except(trio).OrderBy(round.KindOf))
            {
                if (round.Take(id) == null) throw new InvalidOperationException("Invalid end-of-round fixture");
                var piece = world.Pieces[id];
                world.RemoveFromBasket(id);
                world.MoveToTray(id, 0, piece.Root.position, piece.Root.rotation, piece.Root.localScale.x, 1);
                world.ShrinkMatch(id, 1);
            }
            int taken = 0;
            while (round.Remaining > 0)
            {
                int visible = trio.First(id => world.Pieces[id].InBasket && world.TryFindVisiblePoint(id, out _));
                Require(world.TryFindVisiblePoint(visible, out var point) && page.Press(point) && world.Selected == visible,
                    stem + " final trio can be taken from the visible model");
                page.Release(true);
                Advance(page, 55, false);
                taken++;
            }
            Require(taken == 3 && round.Phase == BakeryPhase.Cleared && world.Recoveries == 0,
                stem + " clears all three real tray models");
            host.Inspect(page, camera, stem + "-cleared", "篮子清空了");
            CheckFullTray(page, camera, host, stem);
        }

        private static void CheckFullTray(BakeryPage page, Camera camera, MarketResultHost host, string stem)
        {
            page.StartRound();
            var round = page.Round;
            int initial = Enumerable.Range(0, round.PieceCount).First(id => page.World.TryFindVisiblePoint(id, out _));
            Require(page.World.TryFindVisiblePoint(initial, out var initialPoint) && page.Press(initialPoint), "terminal fixture has an item to collect");
            page.Release(true);
            Advance(page, 50, false);
            Require(page.CollectMatch(), "terminal fixture consumes its one allowed collect assist");
            Advance(page, 100, false);
            for (int i = 0; i < BakeryRound.SlotCount + BakeryRound.ReserveSlotCount; i++)
            {
                if (round.Phase == BakeryPhase.Full)
                    Require(!page.IsFinal && page.MoveOut(), "the full tray stays playable while reserve room remains");
                var kindCounts = round.Tray.GroupBy(round.KindOf).ToDictionary(g => g.Key, g => g.Count());
                int id = Enumerable.Range(0, round.PieceCount).First(candidate => Count(kindCounts, round.KindOf(candidate)) < 2 &&
                    page.World.TryFindVisiblePoint(candidate, out _));
                Require(page.World.TryFindVisiblePoint(id, out var point) && page.Press(point), "a distinct market item fits the tray");
                page.Release(true);
                Advance(page, 50, false);
                if (i == 5 && page.ActiveTheme == BakeryTheme.Produce)
                {
                    var warn = page.GetComponentsInChildren<Text>().Single(label => label.text == "仅剩一个空位");
                    Require(round.Tray.Count == 6 && !warn.raycastTarget && !warn.transform.parent.GetComponent<Image>().raycastTarget &&
                        !warn.GetComponentInParent<CanvasGroup>().blocksRaycasts,
                        "the one-empty-cell warning does not intercept touches");
                    page.World.Render();
                    Capture(camera, "market-last-slot.png");
                    Advance(page, 142, false);
                    Require(round.Tray.Count == 6 && !page.GetComponentsInChildren<Text>().Any(label => label.text == "仅剩一个空位"),
                        "the last-slot warning expires while the board stays playable");
                }
            }
            Require(round.Phase == BakeryPhase.Full && round.Tray.Count == 7 && round.Reserve.Count == 6 && !round.CanMoveOut,
                "seven occupied tray cells and six occupied reserve cells form a terminal board");
            host.Inspect(page, camera, stem + "-full", "消除栏和暂存区都满了");
        }

        private static void CheckMarketRim(BakeryWorld world, Camera camera, string stage)
        {
            var view = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Single(item => item.targetTexture == world.Texture);
            var mouth = ProjectMarketMouth(world);
            var pan = world.Pieces[0].Root.parent.Find("Bakery basket");
            world.Render();
            Capture(camera, $"market-shuffle-{stage}.png");
            float physicalEdge = 0;
            foreach (var piece in world.Pieces.Where(p => p.InBasket))
            {
                // A leaf or tip can overhang naturally. The object's center and complete rendered
                // silhouette must not leave the fixed rim after shuffling.
                var center = pan.InverseTransformPoint(piece.Rigidbody.position);
                float edge = Mathf.Max(Mathf.Abs(center.x), Mathf.Abs(center.z));
                physicalEdge = Mathf.Max(physicalEdge, edge);
                var silhouette = ProjectMesh(piece, view);
                bool overEdge = edge > BakeryBasketGeometry.MouthRadius + .05f;
                Vector2 projectedCenter = view.WorldToViewportPoint(piece.Rigidbody.position);
                bool outside = !mouth.Contains(projectedCenter);
                if (!mouth.Overlaps(silhouette) || (overEdge && center.y <= world.Depth + .25f) ||
                    (stage != "200ms" && overEdge && outside))
                    throw new InvalidOperationException($"Shuffle {stage}: {piece.Root.name} has left the rim, center={center}, screen={silhouette}, mouth={mouth}");
            }
            Require(world.Recoveries == 0, $"shuffle {stage} keeps every model inside the rim without hard resets (furthest center {physicalEdge:F2})");
        }

        private static int Count(Dictionary<int, int> counts, int key) => counts.TryGetValue(key, out var value) ? value : 0;

        // An ID only counts as newly exposed if no part of it was tappable on the entire prior grid.
        private static int NewlyExposed(List<int> cells, MarketSurface previous, BakeryWorld world) =>
            cells.Select(i => world.Pick(previous.Point(i))).Where(id => id >= 0 && !previous.Cells.ContainsKey(id)).Distinct().Count();
    }
}

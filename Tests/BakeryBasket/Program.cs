using System;
using System.Linq;
using XanaduYonder.Core.BakeryBasket;

static void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}

var round = new BakeryRound(17);
var ids = Enumerable.Range(0, round.PieceCount).ToArray();
var kinds = ids.Select(round.KindOf).ToArray();
Check(kinds.SequenceEqual(ids.Select(new BakeryRound(17).KindOf)) &&
    !kinds.SequenceEqual(ids.Select(new BakeryRound(18).KindOf)) &&
    round.PieceCount == 180 && round.KindCount == 15 &&
    kinds.GroupBy(kind => kind).OrderBy(group => group.Key).Select(group => group.Count())
        .SequenceEqual(new[] { 12, 12, 15, 15, 9, 12, 12, 15, 15, 9, 12, 9, 12, 12, 9 }),
    "same seed deals the same 180 pieces across 15 uneven kinds");
var groups = ids.GroupBy(round.KindOf).Select(group => group.ToArray()).ToArray();
for (var i = 0; i < 5; i++) round.Take(groups[i][0]);
round.Take(groups[0][1]);
var matched = round.Take(groups[0][2]);
Check(matched.SequenceEqual(groups[0].Take(3)) && round.Tray.SequenceEqual(groups.Skip(1).Take(4).Select(group => group[0])) &&
    round.Phase == BakeryPhase.Playing && round.Remaining == round.PieceCount - 7, "seventh selection matches before a full tray loses");
Check(round.Take(groups[0][2]) == null && round.Take(-1) == null && round.Remaining == round.PieceCount - 7,
    "duplicate and invalid picks are atomic");

round = new BakeryRound(17);
foreach (var group in groups.Take(7)) round.Take(group[0]);
Check(round.Phase == BakeryPhase.Full && round.Take(groups[7][0]) == null && round.Tray.Count == 7,
    "seven unmatched pieces block further picks until rescued");

round = new BakeryRound(17);
foreach (var group in groups)
    foreach (var id in group) round.Take(id);
Check(round.Phase == BakeryPhase.Cleared && round.Remaining == 0 && round.Tray.Count == 0,
    "clearing all triples wins");

round = new BakeryRound(17);
var firstSeven = groups.Take(7).Select(group => group[0]).ToArray();
foreach (int id in firstSeven) round.Take(id);
int beforeMove = round.Remaining;
Check(round.CanMoveOut && round.MoveOut() && round.Phase == BakeryPhase.Playing &&
    round.Reserve.SequenceEqual(firstSeven.Take(3)) && round.Tray.SequenceEqual(firstSeven.Skip(3)) &&
    round.Remaining == beforeMove, "moving out the oldest three rescues a full tray without taking new pieces");
Check(round.MoveOut() && round.Reserve.SequenceEqual(firstSeven.Take(6)) &&
    round.Tray.SequenceEqual(firstSeven.Skip(6)) && !round.MoveOut(), "the six-slot reserve rejects an overflow atomically");
Check(round.Take(firstSeven[0]) == null, "a reserved piece is no longer in the basket");
round.Take(groups[0][1]);
round.Take(groups[0][2]);
int beforeReturn = round.Remaining;
matched = round.ReturnFromReserve(0);
Check(matched.SequenceEqual(new[] { groups[0][1], groups[0][2], firstSeven[0] }) &&
    round.Reserve.SequenceEqual(firstSeven.Skip(1).Take(5)) && round.Remaining == beforeReturn &&
    round.Tray.SequenceEqual(firstSeven.Skip(6)), "returning a reserved piece can complete a triple without changing the basket count");
Check(round.ReturnFromReserve(-1) == null && round.ReturnFromReserve(5) == null &&
    round.ReturnFromReserve(6) == null, "invalid reserve taps leave the round alone");
foreach (var group in groups.Skip(7).Take(6)) round.Take(group[0]);
Check(round.Phase == BakeryPhase.Full && round.MoveOut() && round.Reserve.Count == 6 &&
    round.Reserve[5] == firstSeven[6] && round.Tray.Count == 6 && round.Phase == BakeryPhase.Playing,
    "one free reserve cell can still rescue a full tray");

round = new BakeryRound(17);
foreach (var group in groups.Take(groups.Length - 1))
    foreach (var id in group) round.Take(id);
var last = groups[groups.Length - 1];
round.Take(last[0]);
Check(round.MoveOut() && round.Reserve.SequenceEqual(last.Take(1)), "a small tray can move its remaining items");
foreach (var id in last.Skip(1)) round.Take(id);
Check(round.Remaining == 0 && round.Phase == BakeryPhase.Playing && round.Reserve.Count == 1,
    "an empty basket still has to clear the reserve");
Check(round.ReturnFromReserve(0).Length == 3 && round.Phase == BakeryPhase.Cleared && round.Reserve.Count == 0,
    "clearing the last reserved piece finishes the round");

var market = BakeryRound.CreateMarket(71);
var marketIds = Enumerable.Range(0, market.PieceCount).ToArray();
var marketKinds = marketIds.Select(market.KindOf).ToArray();
Check(market.PieceCount == 300 && market.KindCount == 22 && market.Remaining == 300 &&
    marketKinds.SequenceEqual(marketIds.Select(BakeryRound.CreateMarket(71).KindOf)) &&
    !marketKinds.SequenceEqual(marketIds.Select(BakeryRound.CreateMarket(72).KindOf)) &&
    marketKinds.GroupBy(kind => kind).OrderBy(group => group.Key).Select(group => group.Count())
        .SequenceEqual(new[] { 30, 27, 24, 18, 18, 18, 18, 18, 15, 15, 12, 12, 12, 9, 9, 9, 9, 9, 6, 6, 3, 3 }),
    "market inventory matches all 22 kinds and counts from the recorded 300-piece round");
int marketMatches = 0;
market.AdvanceClock(599.5f);
foreach (var group in marketIds.GroupBy(market.KindOf))
    foreach (int id in group)
        if (market.Take(id).Length == 3) marketMatches++;
Check(marketMatches == 100 && market.Phase == BakeryPhase.Cleared && market.Remaining == 0 &&
    market.Tray.Count == 0 && market.Reserve.Count == 0, "all 300 market pieces clear in 100 triples");
market.AdvanceClock(1);
Check(market.Phase == BakeryPhase.Cleared && market.RemainingSeconds == .5f, "winning before the deadline freezes the clock");
market = BakeryRound.CreateMarket(71);
Check(market.RemainingSeconds == 600, "market starts with ten minutes");
var different = marketIds.GroupBy(market.KindOf).Select(group => group.First()).ToArray();
market.Take(different[0]);
market.MoveOut();
foreach (int id in different.Skip(1).Take(7)) market.Take(id);
market.AdvanceClock(599.75f);
Check(market.Phase == BakeryPhase.Full && market.RemainingSeconds == .25f, "a full tray still uses elapsed play time");
market.AdvanceClock(.25f);
Check(market.Phase == BakeryPhase.TimedOut && market.RemainingSeconds == 0 &&
    market.Take(different[8]) == null && market.ReturnFromReserve(0) == null && !market.CanMoveOut &&
    !market.MoveOut() && market.Tray.Count == 7 && market.Reserve.Count == 1, "time out preserves the board and disables further moves");
market = BakeryRound.CreateMarket(71);
market.Take(different.Last());
market.CollectMatch();
foreach (int id in different.Take(7)) market.Take(id);
market.MoveOut();
foreach (int id in different.Skip(7).Take(3)) market.Take(id);
market.MoveOut();
foreach (int id in different.Skip(10).Take(3)) market.Take(id);
market.AdvanceClock(700);
Check(market.Phase == BakeryPhase.Full && market.IsFinal && !market.CanMoveOut && !market.CanCollectMatch && market.RemainingSeconds == 600,
    "a final tray loss freezes the clock while the player reviews the board");
round = new BakeryRound(17);
round.AdvanceClock(1200);
Check(round.Phase == BakeryPhase.Playing && float.IsPositiveInfinity(round.RemainingSeconds), "other themes keep untimed play");

market = BakeryRound.CreateMarket(71);
var marketGroups = marketIds.GroupBy(market.KindOf).Select(g => g.ToArray()).ToArray();
var a = marketGroups[0];
var b = marketGroups[1];
Check(!market.CanCollectMatch && market.CollectMatch() == null && !market.CollectUsed,
    "opening an empty tray preserves the collection tool");
Check(market.CanShuffle && market.UseShuffle() && !market.CanShuffle && !market.UseShuffle() &&
    market.ShuffleUsed && market.Remaining == 300, "a market shuffle consumes its one use without changing inventory");
market.Take(a[0]);
market.Take(b[0]);
market.Take(b[1]);
Check(market.NextTraySlot(a[1]) == 1, "new scallion slides in after the first, before the two peppers");
market.Take(a[1]);
Check(market.Tray.SequenceEqual(new[] { a[0], a[1], b[0], b[1] }),
    "the market keeps same-kind arrivals together in the tray");
var collected = market.CollectMatch();
Check(collected.Length == 3 && collected[0] == a[0] && collected[1] == a[1] &&
    market.KindOf(collected[2]) == market.KindOf(a[0]) && market.Take(collected[2]) == null &&
    market.Tray.SequenceEqual(new[] { b[0], b[1] }) && market.Remaining == 295 &&
    !market.CanCollectMatch && market.CollectMatch() == null, "the first pair collects one actual basket item exactly once");

market = BakeryRound.CreateMarket(71);
market.Take(b[1]);
market.MoveOut();
market.Take(a[0]);
market.Take(b[0]);
market.Take(b[2]);
int basketBefore = market.Remaining;
collected = market.CollectMatch();
Check(collected.SequenceEqual(new[] { b[0], b[2], b[1] }) && market.Reserve.Count == 0 &&
    market.Tray.SequenceEqual(a.Take(1)) && market.Remaining == basketBefore,
    "the tool prioritizes a pair over the leading single and looks in the reserve before the basket");

market = BakeryRound.CreateMarket(71);
foreach (int id in different.Take(7)) market.Take(id);
market.MoveOut();
foreach (int id in different.Skip(7).Take(3)) market.Take(id);
market.MoveOut();
foreach (int id in different.Skip(10).Take(3)) market.Take(id);
market.AdvanceClock(1);
Check(market.Phase == BakeryPhase.Full && !market.CanMoveOut && market.CanCollectMatch && !market.CanShuffle &&
    !market.IsFinal && market.RemainingSeconds == 599, "a full tray and reserve can still be rescued by the collection tool");
var oldTray = market.Tray.ToArray();
basketBefore = market.Remaining;
collected = market.CollectMatch();
Check(collected.Length == 3 && collected[0] == oldTray[0] && collected.All(id => market.KindOf(id) == market.KindOf(oldTray[0])) &&
    market.Tray.SequenceEqual(oldTray.Skip(1)) && market.Phase == BakeryPhase.Playing && market.Remaining == basketBefore - 2,
    "rescuing seven unmatched objects consumes two real objects without staging an eighth slot");
market.AdvanceClock(700);
Check(!market.CanShuffle && !market.UseShuffle() && !market.ShuffleUsed && !market.CanCollectMatch && market.IsFinal,
    "the clock locks unused tools on timeout");
round = new BakeryRound(17);
Check(!round.CanCollectMatch && round.CollectMatch() == null && !round.CollectUsed && round.CanShuffle &&
    round.UseShuffle() && !round.UseShuffle() && round.Remaining == 180,
    "classic themes get one independent shuffle and retain collection while the tray is empty");
// A B C B C keeps the leading single, then two nonadjacent pairs in arrival order.
round.Take(groups[1][2]);
round.MoveOut();
var classicOrder = new[] { groups[0][0], groups[1][0], groups[2][0], groups[1][1], groups[2][1] };
foreach (int id in classicOrder) round.Take(id);
Check(round.Tray.SequenceEqual(classicOrder) && round.NextTraySlot(groups[1][3]) == classicOrder.Length,
    "classic picks continue to append without grouping siblings");
basketBefore = round.Remaining;
collected = round.CollectMatch();
Check(collected != null && collected.SequenceEqual(new[] { groups[1][0], groups[1][1], groups[1][2] }) &&
    round.Tray.SequenceEqual(new[] { groups[0][0], groups[2][0], groups[2][1] }) && round.Reserve.Count == 0 &&
    round.Remaining == basketBefore && round.CollectUsed && !round.CanCollectMatch && round.CollectMatch() == null,
    "classic collection takes the earliest nonadjacent pair before a single, consumes its reserve sibling once and preserves tray order");

round = new BakeryRound(17);
foreach (var group in groups.Take(6)) round.Take(group[0]);
round.MoveOut();
round.MoveOut();
foreach (var group in groups.Skip(6).Take(7)) round.Take(group[0]);
Check(round.Phase == BakeryPhase.Full && !round.IsFinal && !round.CanMoveOut && !round.CanShuffle &&
    !round.UseShuffle() && !round.ShuffleUsed && round.CanCollectMatch, "classic full tray and reserve still allow a collection rescue");
basketBefore = round.Remaining;
collected = round.CollectMatch();
Check(collected != null && collected.SequenceEqual(groups[6].Take(3)) && round.Remaining == basketBefore - 2 &&
    round.Tray.SequenceEqual(groups.Skip(7).Take(6).Select(group => group[0])) && round.Phase == BakeryPhase.Playing &&
    round.Reserve.Count == 6 && round.CanShuffle, "classic full tray collection draws only two real basket pieces to rescue the oldest single");
round.Take(groups[13][0]);
round.AdvanceClock(3600);
Check(round.Phase == BakeryPhase.Full && round.IsFinal && !round.CanMoveOut && !round.CanCollectMatch && !round.CanShuffle &&
    float.IsPositiveInfinity(round.RemainingSeconds), "classic tray loss is final when both rescue routes are exhausted, without a clock");
market = BakeryRound.CreateMarket(71);
foreach (var group in Enumerable.Range(0, market.PieceCount).GroupBy(market.KindOf).Skip(1))
    foreach (int id in group) market.Take(id);
Check(market.Remaining >= 2 && market.Phase == BakeryPhase.Playing && !market.CanShuffle &&
    !market.UseShuffle() && !market.ShuffleUsed, "a single remaining kind cannot spend the shuffle charge");

foreach (int fps in new[] { 30, 60, 120 })
{
    market = BakeryRound.CreateMarket(71);
    for (int frame = 1; frame < fps * 600; frame++) market.AdvanceClock(1f / fps);
    Check(market.Phase == BakeryPhase.Playing && Math.Abs(market.RemainingSeconds - 1f / fps) < .0001f,
        $"the ten-minute clock is still on its final playable frame at {fps} fps");
    market.AdvanceClock(1f / fps);
    Check(market.Phase == BakeryPhase.TimedOut && market.RemainingSeconds == 0, $"timeout lands on the deadline at {fps} fps");
}

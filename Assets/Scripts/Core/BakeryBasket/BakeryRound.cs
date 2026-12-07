using System;
using System.Collections.Generic;

namespace XanaduYonder.Core.BakeryBasket
{
    public enum BakeryPhase { Playing, Full, Cleared, TimedOut }

    public sealed class BakeryRound
    {
        public const int SlotCount = 7;
        public const int ReserveSlotCount = 6;
        public const int MaxMoveOutCount = 3;
        private static readonly int[] ClassicCounts = { 12, 12, 15, 15, 9, 12, 12, 15, 15, 9, 12, 9, 12, 12, 9 };
        // Kind order matches the produce models. Counts come from the complete market round.
        private static readonly int[] MarketCounts =
            { 30, 27, 24, 18, 18, 18, 18, 18, 15, 15, 12, 12, 12, 9, 9, 9, 9, 9, 6, 6, 3, 3 };
        private static readonly int[] NoMatch = Array.Empty<int>();
        private readonly int[] kinds;
        private readonly bool[] taken;
        private readonly bool market;
        private double secondsLeft;
        private readonly List<int> tray = new List<int>(SlotCount);
        private readonly List<int> reserve = new List<int>(ReserveSlotCount);
        public IReadOnlyList<int> Tray { get; }
        public IReadOnlyList<int> Reserve { get; }
        public int KindCount { get; }
        public int PieceCount => kinds.Length;
        public int Remaining { get; private set; }
        public float RemainingSeconds => (float)secondsLeft;
        public BakeryPhase Phase { get; private set; }
        public bool CollectUsed { get; private set; }
        public bool ShuffleUsed { get; private set; }
        public bool CanCollectMatch => !CollectUsed && tray.Count > 0 &&
            (Phase == BakeryPhase.Playing || Phase == BakeryPhase.Full);
        public bool CanShuffle => !ShuffleUsed && Phase == BakeryPhase.Playing &&
            Remaining >= 2 && HasDifferentKindsInBasket();
        public bool IsFinal => Phase == BakeryPhase.Cleared || Phase == BakeryPhase.TimedOut ||
            (Phase == BakeryPhase.Full && !CanMoveOut && !CanCollectMatch);
        public int MoveOutCount => Phase == BakeryPhase.TimedOut ? 0 :
            Math.Min(MaxMoveOutCount, Math.Min(tray.Count, ReserveSlotCount - reserve.Count));
        public bool CanMoveOut => MoveOutCount > 0;

        public BakeryRound(int seed) : this(seed, false) { }
        public static BakeryRound CreateMarket(int seed) => new BakeryRound(seed, true);

        private BakeryRound(int seed, bool market)
        {
            this.market = market;
            var counts = market ? MarketCounts : ClassicCounts;
            KindCount = counts.Length;
            secondsLeft = market ? 600 : double.PositiveInfinity;
            foreach (int count in counts) Remaining += count;
            kinds = new int[Remaining];
            taken = new bool[Remaining];
            Tray = tray.AsReadOnly();
            Reserve = reserve.AsReadOnly();
            int next = 0;
            for (int kind = 0; kind < counts.Length; kind++)
            {
                Array.Fill(kinds, kind, next, counts[kind]);
                next += counts[kind];
            }
            var random = new Random(seed);
            for (int i = PieceCount - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int kind = kinds[i];
                kinds[i] = kinds[j];
                kinds[j] = kind;
            }
        }

        public int KindOf(int id) => kinds[id];

        private bool HasDifferentKindsInBasket()
        {
            int first = -1;
            for (int id = 0; id < kinds.Length; id++)
            {
                if (taken[id]) continue;
                if (first >= 0 && kinds[id] != first) return true;
                first = kinds[id];
            }
            return false;
        }

        // Read this before a pick or reserve return to animate the same cell the rules will use.
        public int NextTraySlot(int id)
        {
            if (id < 0 || id >= PieceCount) return -1;
            if (market)
                for (int i = tray.Count - 1; i >= 0; i--)
                    if (KindOf(tray[i]) == KindOf(id)) return i + 1;
            return tray.Count;
        }

        public void AdvanceClock(float seconds)
        {
            if (!market || !(seconds > 0) || float.IsInfinity(seconds) || IsFinal) return;
            secondsLeft = Math.Max(0, secondsLeft - seconds);
            if (secondsLeft == 0) Phase = BakeryPhase.TimedOut;
        }

        // A null return means the requested piece could not be taken.
        public int[] Take(int id)
        {
            if (Phase != BakeryPhase.Playing || id < 0 || id >= PieceCount || taken[id]) return null;
            taken[id] = true;
            Remaining--;
            return AddToTray(id);
        }

        public bool MoveOut()
        {
            int count = MoveOutCount;
            if (count == 0) return false;
            for (int i = 0; i < count; i++) reserve.Add(tray[i]);
            tray.RemoveRange(0, count);
            UpdatePhase();
            return true;
        }

        // Finish an existing pair before choosing a single from the front of the tray.
        // The three identities move directly into the match even if all seven slots are full.
        public int[] CollectMatch()
        {
            if (!CanCollectMatch) return null;
            int kind = KindOf(tray[0]);
            foreach (int id in tray)
            {
                int candidate = KindOf(id);
                if (CountInTray(candidate) != 2) continue;
                kind = candidate;
                break;
            }
            var matched = new int[3];
            int count = 0;
            foreach (int id in tray)
                if (KindOf(id) == kind) matched[count++] = id;
            foreach (int id in reserve)
                if (count < matched.Length && KindOf(id) == kind) matched[count++] = id;
            for (int id = 0; id < PieceCount && count < matched.Length; id++)
                if (!taken[id] && KindOf(id) == kind) matched[count++] = id;
            // Every kind is dealt in triples and only leaves play in triples.
            if (count != matched.Length) throw new InvalidOperationException("Incomplete basket triple");
            foreach (int id in matched)
            {
                if (!taken[id]) { taken[id] = true; Remaining--; }
                else if (!tray.Remove(id)) reserve.Remove(id);
            }
            CollectUsed = true;
            UpdatePhase();
            return matched;
        }

        public bool UseShuffle()
        {
            if (!CanShuffle) return false;
            ShuffleUsed = true;
            return true;
        }

        // A reserve piece is already taken from the basket, so returning it never changes Remaining.
        public int[] ReturnFromReserve(int slot)
        {
            if (Phase != BakeryPhase.Playing || slot < 0 || slot >= reserve.Count) return null;
            int id = reserve[slot];
            reserve.RemoveAt(slot);
            return AddToTray(id);
        }

        private int[] AddToTray(int id)
        {
            tray.Insert(NextTraySlot(id), id);

            int kind = KindOf(id);
            int[] match = NoMatch;
            if (CountInTray(kind) == 3)
            {
                match = new int[3];
                int matchIndex = 0;
                foreach (int slot in tray)
                    if (KindOf(slot) == kind) match[matchIndex++] = slot;
                tray.RemoveAll(slot => KindOf(slot) == kind);
            }

            UpdatePhase();
            return match;
        }

        private int CountInTray(int kind)
        {
            int count = 0;
            foreach (int id in tray)
                if (KindOf(id) == kind) count++;
            return count;
        }

        private void UpdatePhase()
        {
            if (Remaining == 0 && tray.Count == 0 && reserve.Count == 0) Phase = BakeryPhase.Cleared;
            else Phase = tray.Count == SlotCount ? BakeryPhase.Full : BakeryPhase.Playing;
        }
    }
}

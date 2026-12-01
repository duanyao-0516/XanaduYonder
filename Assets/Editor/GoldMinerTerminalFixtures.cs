using System;
using XanaduYonder.Core.GoldMiner;
using XanaduYonder.Runtime.GoldMiner;

namespace XanaduYonder.EditorTools
{
    internal static class GoldMinerTerminalFixtures
    {
        private const uint Seed = 31;
        internal const long MaximumValidatedWallet = 1000000000000L;

        internal static GoldMinerRunSnapshot Create(GoldMinerLevelCatalog catalog, GoldMinerMode mode)
        {
            bool solo = mode == GoldMinerMode.Solo;
            int last = GoldMinerSourceRules.MaximumLevel(mode);
            // Solo reuses the same map group every ten levels after the opening set.
            int mapLevel = solo ? GoldMinerSourceRules.MapGroup(last) + 1 : last;
            GoldMinerRunSnapshot run = null;
            for (int level = 1; level <= mapLevel; level++)
            {
                var start = catalog.CreateSourceStart(mode, level, Seed, run);
                if (solo && level == mapLevel)
                {
                    start.LevelIndex = last;
                    start.OpeningCash = MaximumValidatedWallet;
                    start.OpeningPlayers[0].TotalCollected = start.OpeningCash + start.OpeningShopSpent;
                }
                run = new GoldMinerRunSnapshot
                {
                    RunId = solo ? "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" : "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
                    Mode = mode, RunSeed = Seed, BalanceProfile = GoldMinerBalanceProfile.Source,
                    Checkpoint = start, Current = start.CreateState(mode)
                };
                if (level < mapLevel) InstallPriorShop(run);
            }
            var state = run.Current;
            int duration = GoldMinerSourceRules.DurationTicks(mode);
            state.Phase = GoldMinerPhase.Running;
            state.RemainingTicks = 1;
            state.SimulationTick = duration - 1;
            if (solo)
            {
                // The codec accepts old shops with a balanced ledger. A live victory at
                // this level would exceed the wallet limit and cannot enter a new shop.
                state.Phase = GoldMinerPhase.Shop;
                state.RemainingTicks = 0;
                state.SimulationTick = duration;
                state.Shop = GoldMinerEconomy.CreateShop(run);
            }
            if (!run.TryValidate(out var reason)) throw new InvalidOperationException(reason);
            return run;
        }

        private static void InstallPriorShop(GoldMinerRunSnapshot run)
        {
            // Build catalog-valid preceding shops to select the shipped final map and
            // carry the prior balance. The final round uses production settlement.
            var state = run.Current;
            foreach (var entity in state.Entities)
            {
                entity.Status = GoldMinerEntityStatus.Collected;
                var details = entity.Source;
                details.Award = details.Reward == "money" ? GoldMinerSourceRules.Value(entity, state.ActiveBuffs, run.Mode) : 0;
                details.AwardPlayer = 0;
                state.Players[0].TotalCollected += details.Award;
                state.Players[0].LevelCollected += details.Award;
                state.Cash += details.Award;
            }
            state.Phase = GoldMinerPhase.Shop;
            state.SimulationTick = GoldMinerSourceRules.DurationTicks(run.Mode);
            state.RemainingTicks = 0;
            state.Shop = GoldMinerEconomy.CreateShop(run);
        }
    }
}

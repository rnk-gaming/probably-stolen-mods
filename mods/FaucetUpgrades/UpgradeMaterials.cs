using System;
using LocalMods;

namespace FaucetUpgrades
{
    // Pure design prices are not registered with the game. Shared Material owns all per-unit Tinkerer rolls.
    internal static class UpgradeMaterials
    {
        internal static Func<GameItem, string> Identifier = item => item.identifier;

        private static bool Pay(GameItem source, Func<GameItem, GameItem, bool> apply,
            Func<GameItem, GameItem, bool> ready) =>
            Material.Held(source, () => Material.Dropped(source, null, apply,
                () => ready(source, null), false, true, ready));

        internal static bool Drop(FaucetState state, GameItem source, int offered = int.MaxValue)
        {
            if (state == null || state.HasInvalidEntries || source == null
                || offered < 1 || state.Level < 1 || state.Level >= Levels.HighestBuilt)
                return false;
            bool any = false;
            Storage.Guard("faucet material drop", () =>
            {
                int level = state.Level;
                int used = 0;
                var price = Levels.All[level].Materials;
                string id = Identifier(source);
                if (price == null || !price.TryGetValue(id, out int needed))
                    return;
                int Count() => state.Materials.TryGetValue(id, out int n) ? n : 0;
                bool Ready(GameItem s, GameItem t) =>
                    state.Level == level && used < offered && Count() >= 0 && Count() < needed;
                bool Apply(GameItem s, GameItem t)
                {
                    if (!Ready(s, t))
                        return false;
                    Material.UseOne(s);
                    used++;
                    state.Materials[id] = Count() + 1;
                    bool complete = true;
                    foreach (var cost in price)
                        if (!state.Materials.TryGetValue(cost.Key, out int paid) || paid < cost.Value)
                            complete = false;
                    if (complete)
                    {
                        state.Level++;
                        state.Materials.Clear();
                    }
                    return true;
                }
                any = Pay(source, Apply, Ready);
            });
            return any;
        }

        internal static bool GrowTank(FaucetState state, string tank, bool storageRunning, GameItem source)
        {
            if (state == null || state.HasInvalidEntries || source == null || !storageRunning
                || tank != "sludge" && tank != "mineral" && tank != "heavy_metal")
                return false;
            bool any = false;
            Storage.Guard("faucet tank material drop", () =>
            {
                if (Identifier(source) != "metal_ingot")
                    return;
                int Steps() => state.TankSteps.TryGetValue(tank, out int n) ? n : 0;
                bool Ready(GameItem s, GameItem t) => Steps() >= 0 && Steps() < 9;
                bool Apply(GameItem s, GameItem t)
                {
                    if (!Ready(s, t))
                        return false;
                    Material.UseOne(s);
                    state.TankSteps[tank] = Steps() + 1;
                    return true;
                }
                any = Pay(source, Apply, Ready);
            });
            return any;
        }
    }
}

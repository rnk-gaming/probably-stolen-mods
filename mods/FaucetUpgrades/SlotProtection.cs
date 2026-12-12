using System;
using System.Runtime.CompilerServices;

namespace FaucetUpgrades
{
    internal static class SlotProtection
    {
        [ThreadStatic] internal static GameItem Releasing;

        private sealed class ContentGuard
        {
            internal readonly GameItem Item;
            internal Func<GameItem, GameInventory, bool> Wrapper;

            internal ContentGuard(GameItem item)
            {
                Item = item;
            }
        }

        private static ConditionalWeakTable<GameInventory, ContentGuard> guarded =
            new ConditionalWeakTable<GameInventory, ContentGuard>();

        internal static void Reset()
        {
            guarded = new ConditionalWeakTable<GameInventory, ContentGuard>();
            Releasing = null;
        }

        internal static FaucetSession Session()
        {
            if (!FaucetRuntime.SlotsRunning)
                return null;
            var session = FaucetRuntime.Current;
            return session != null && ReferenceEquals(session.Token, FaucetRuntime.Token) ? session : null;
        }

        internal static string Slot(GameItem item)
        {
            if (item == null)
                return null;
            var session = Session();
            if (session == null)
                return null;
            // Only live ports are inspected; removals can happen inside a drop callback.
            foreach (var pair in session.Archive.Ports)
                if (ReferenceEquals(pair.Value.Read(), item))
                    return pair.Key;
            return null;
        }

        internal static bool BlocksStack(GameItem item) => !ReferenceEquals(item, Releasing) && Slot(item) != null;

        internal static bool RefuseTarget(GameItem source, GameItem target)
        {
            // A waste container used on the faucet would draw tap water, not sludge.
            if (SlotPolicy.WasteTank(Slot(source)) != null && WaterHelper.IsFaucet(target))
                return true;
            if (source != null && IsReader(source.identifier))
                return false;
            string slot = Slot(target);
            if (SlotPolicy.IsContainer(slot) && source != null && IsTreatmentTool(source))
                return false;
            string tank = SlotPolicy.WasteTank(slot);
            if (tank != null)
            {
                if (source == null || !GameAccess.IsLiquid(source))
                    return true;
                foreach (var part in GameAccess.Liquids(source))
                    if (part.Value > 0 && !TankRules.Contains(tank, part.Key))
                        return true;
                return false;
            }
            return slot == "container" && (source == null || !GameAccess.IsLiquid(source));
        }

        private static bool IsReader(string id) =>
            id == "aquascan" || id == "chem_scanner" || id == "water_test_strip";

        private static bool IsTreatmentTool(GameItem source) =>
            source.identifier == "uv_filter" || source.identifier == "portable_water_purifier"
            || source.IsTag("WATER_PURIFICATION_TABLET");

        internal static void GuardContents(GameItem item)
        {
            if (item == null)
                return;
            foreach (var inventory in GraphUtils.FindAllChildrenType<GameInventory>(item))
                Protect(inventory, item);
        }

        internal static void Protect(GameInventory inventory, GameItem item)
        {
            if (guarded.TryGetValue(inventory, out _))
                return;
            guarded.Add(inventory, new ContentGuard(item));
            inventory.mayInventoryAddItemFunc = WrapAssignedRule(inventory, inventory.mayInventoryAddItemFunc);
        }

        internal static Func<GameItem, GameInventory, bool> WrapAssignedRule(
            GameInventory inventory, Func<GameItem, GameInventory, bool> original)
        {
            if (!guarded.TryGetValue(inventory, out var guard)
                || ReferenceEquals(original, guard.Wrapper) && original != null)
                return original;
            // A delegate's invocation list is immutable. Snapshot on assignment, not on each drag query.
            var rules = original?.GetInvocationList();
            guard.Wrapper = (source, destination) =>
            {
                string slot = null;
                try
                {
                    // Not knowing whether the container is slotted counts as slotted: an item let
                    // into a slotted container by mistake would stop the slots from being saved.
                    if (FaucetRuntime.Running)
                        slot = Slot(guard.Item);
                }
                catch (Exception error)
                {
                    FaucetMod.Fault("finding the faucet slot of a nested inventory", error);
                    return false;
                }
                if (slot != null)
                {
                    try
                    {
                        if (!SlotPolicy.IsContainer(slot)
                            || !ReferenceEquals(destination, inventory)
                            || GameAccess.HasItems(guard.Item)
                            || !GameAccess.SafeContent(guard.Item, source, destination))
                            return false;
                    }
                    catch (Exception error)
                    {
                        // A slotted container takes nothing we could not judge.
                        FaucetMod.Fault("protecting faucet nested inventory", error);
                        return false;
                    }
                }
                // Keep the game's OR aggregate inside our AND veto. Original exceptions escape unchanged.
                if (rules == null)
                    return true;
                bool accepted = false;
                foreach (Func<GameItem, GameInventory, bool> rule in rules)
                    accepted |= rule(source, destination);
                return accepted;
            };
            return guard.Wrapper;
        }
    }
}

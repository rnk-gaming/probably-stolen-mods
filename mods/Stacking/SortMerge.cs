using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static class SortMerge
    {
        internal static Func<bool> ShapeFits = Fits;
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Action<GameItem> Destroy = ItemAccess.Destroy;
        internal static bool Installed;
        private static bool gaveUp;

        internal static bool Fits() =>
            typeof(InventorySortHelper).IsPublic && typeof(InventorySortHelper).IsAbstract
            && typeof(InventorySortHelper).IsSealed && !typeof(InventorySortHelper).IsGenericType
            && PatchSupport.MethodFits(AccessTools.Method(typeof(InventorySortHelper), "Sort",
                new[] { typeof(GameGridInventory), typeof(bool), typeof(bool) }), typeof(bool), true, true,
                typeof(GameGridInventory), typeof(bool), typeof(bool))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(InventorySortHelper), "CanSort",
                new[] { typeof(GameGridInventory) }), typeof(bool), true, true, typeof(GameGridInventory))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(ItemPinHelper), "IsPinned",
                new[] { typeof(GameItem) }), typeof(bool), true, true, typeof(GameItem))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(DebrisHelper), "IsDebris",
                new[] { typeof(GameItem) }), typeof(bool), true, true, typeof(GameItem))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GameItem), "MayStack",
                new[] { typeof(GameItem) }), typeof(bool), false, true, typeof(GameItem))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GameItem), "GetStackSlot",
                new[] { typeof(GameItem) }), typeof(SlotMarker), false, true, typeof(GameItem))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(SlotMarker), "IsValid", Type.EmptyTypes),
                typeof(bool), false, true)
            && PatchSupport.MethodFits(AccessTools.Method(typeof(SlotMarker), "TryAcceptOnce", new[] { typeof(int) }),
                typeof(int), false, true, typeof(int));

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, prefix = null;
            try
            {
                if (!Bridge.Active || Installed || gaveUp)
                    return;
                if (!ShapeFits())
                {
                    gaveUp = true;
                    Bridge.Reject("sort merge shape", "the game's sorting or stacking is laid out differently; "
                        + "stacking before sorting was not patched.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                target = AccessTools.Method(typeof(InventorySortHelper), "Sort",
                    new[] { typeof(GameGridInventory), typeof(bool), typeof(bool) });
                prefix = AccessTools.Method(typeof(SortMerge), nameof(Prefix));
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                Installed = true;
                Bridge.Report("sort merge installed", "matching items stack before an inventory is sorted.");
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, target, prefix, "removing an incomplete sort merge patch", Bridge.Fault);
                Bridge.Fault("connecting stacking before sorting", error, true);
            }
        }

        // The loader removes all patches under Bridge.HarmonyId before enabling again.
        internal static void Reset() => Installed = gaveUp = false;

        internal static void Prefix(GameGridInventory __0)
        {
            try
            {
                if (!Installed || !Bridge.Active || !Bridge.Switch("enabled") || !Bridge.Switch("merge_on_sort")
                    || (Runtime.Mode != StackMode.Own && Runtime.Mode != StackMode.Economy)
                    || __0 == null || !InventorySortHelper.CanSort(__0))
                    return;
                Merge(__0);
            }
            catch (Exception error) { Bridge.Fault("stacking before sorting", error, true); }
        }

        private static bool Present(GameItem item, GameGridInventory inventory) =>
            item != null && !Gone(item) && ReferenceEquals(item.parentInventory, inventory);

        private static bool Eligible(GameItem item, GameGridInventory inventory) =>
            Present(item, inventory) && !ItemPinHelper.IsPinned(item) && !DebrisHelper.IsDebris(item);

        // Only a delivered single can take up its earlier offer. The slot checks the live capacity again.
        internal static void MergeMoved(GameItem source, GameItem target)
        {
            if (Installed && Bridge.Active && source.unitCount == 1 && source.parentInventory is GameGridInventory grid
                && source != target && source.identifier == target.identifier
                && Eligible(source, grid) && Eligible(target, grid))
                Transfer(target, source, grid);
        }

        private static void Merge(GameGridInventory inventory)
        {
            var items = new List<GameItem>(inventory.childItems);
            var groups = items.Where(item => Eligible(item, inventory))
                .OrderBy(item => item.modifiedShape.minY).ThenBy(item => item.modifiedShape.minX)
                .GroupBy(item => item.identifier).Select(group => group.ToList()).ToList();
            foreach (List<GameItem> group in groups)
                for (int targetIndex = 0; targetIndex < group.Count; targetIndex++)
                {
                    GameItem target = group[targetIndex];
                    for (int sourceIndex = targetIndex + 1; sourceIndex < group.Count; sourceIndex++)
                    {
                        if (!Present(target, inventory))
                            break;
                        GameItem source = group[sourceIndex];
                        if (Present(source, inventory))
                            Transfer(target, source, inventory);
                    }
                }
        }

        private static void Transfer(GameItem target, GameItem source, GameGridInventory inventory)
        {
            // Other stack rules can run callbacks; do not use an item they moved or destroyed.
            if (!target.MayStack(source) || !Present(target, inventory) || !Present(source, inventory))
                return;
            SlotMarker slot = target.GetStackSlot(source);
            if (!Present(target, inventory) || !Present(source, inventory) || slot == null || !slot.IsValid())
                return;
            try
            {
                slot.TryAcceptOnce();
            }
            catch (Exception error)
            {
                try
                {
                    CleanUp(source);
                }
                catch (Exception cleanupError)
                {
                    throw new AggregateException(error, cleanupError);
                }
                throw;
            }
            CleanUp(source);
        }

        // A transfer expels an emptied item; the drag handler normally destroys it afterwards.
        private static void CleanUp(GameItem source)
        {
            if (source.parentInventory == null && !Gone(source))
                Destroy(source);
        }
    }
}

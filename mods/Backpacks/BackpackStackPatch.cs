using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Backpacks
{
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MaxNumAdd), new[] { typeof(SlotMarker) })]
    [HarmonyPriority(Priority.Last)]
    [HarmonyAfter("mod.rnk.stacking")]
    internal static class BackpackStackPatch
    {
        private const string StackPlaceTag = "RNK_STACK_PLACE_TAG";
        internal static Func<bool> Shape = GameFits;
        internal static bool Ready;
        private static bool stackingRunning;

        private static bool GameFits() =>
            GameShape.Method(AccessTools.Method(typeof(GameItem), nameof(GameItem.MaxNumAdd),
                new[] { typeof(SlotMarker) }), typeof(int), true, false, typeof(SlotMarker))
            && Readable(AccessTools.Field(typeof(SlotMarker), "inventory"),
                AccessTools.Property(typeof(SlotMarker), "inventory"), typeof(GameInventory))
            && Readable(AccessTools.Field(typeof(SlotMarker), "targetItem"),
                AccessTools.Property(typeof(SlotMarker), "targetItem"), typeof(GameItem))
            && Readable(AccessTools.Field(typeof(GameItem), "unitCount"),
                AccessTools.Property(typeof(GameItem), "unitCount"), typeof(int))
            && GameShape.Method(AccessTools.Method(typeof(GameInventory), "GetParentItem"),
                typeof(GameItem), true, false);

        private static bool Readable(FieldInfo field, PropertyInfo property, Type value) =>
            GameShape.Readable((MemberInfo)field ?? property, value);

        internal static void Reset() => stackingRunning = false;

        // Local mods can start before Workshop mods; refresh after mod discovery as well as on enable.
        internal static void RefreshStacking()
        {
            try
            {
                stackingRunning = Incompatible.Running("rnk.stacking");
            }
            catch (Exception error)
            {
                stackingRunning = true;
                Storage.Fault("looking for Stacking", error);
            }
        }

        internal static void AssetsLoaded(LoadedMod mod) => RefreshStacking();

        internal static bool Prepare()
        {
            Ready = false;
            try
            {
                if (!Shape())
                    throw new InvalidOperationException("game API shape differs; backpack stack limit is disabled");
                Ready = true;
            }
            catch (Exception error)
            {
                Storage.Fault("preparing backpack stack limit", error);
            }
            return Ready;
        }

        internal static void Postfix(SlotMarker slot, ref int __result)
        {
            if (__result <= 0)
                return;
            try
            {
                if (!Ready || !(slot?.inventory is GameGridInventory grid))
                    return;
                GameItem target = slot.targetItem;
                if (__result == 1 && target == null)
                    return;
                // Stacking treats explicitly marked grids as machine bays, even under a backpack.
                if (stackingRunning && grid.dict != null && grid.IsTag(StackPlaceTag))
                    return;
                // Compartments belong to the same item; an attached bag owns its own grids and saved step.
                int? limit = Backpacks.StackLimit(grid.GetParentItem());
                if (limit.HasValue)
                    __result = BackpackRules.StackLimit(__result, limit.Value, target?.unitCount ?? 0);
            }
            catch (Exception error)
            {
                Storage.Fault("limiting a backpack stack", error);
            }
        }
    }
}

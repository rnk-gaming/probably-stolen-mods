using System;
using HarmonyLib;
using LocalMods;

namespace Backpacks
{
    // A slot of the game stands every item upright: when it offers a place for a dragged
    // item it turns the item's shape to the slot's own fixed orientation. Side bag
    // slots keep the held orientation so bags can lie down and the panel stays lower.
    // For our side bag slots only, the place the game
    // offers is given the orientation the dragged bag has. Nothing else about the place
    // is changed, and the game's own checks have already passed for it.
    [HarmonyPatch(typeof(GameSlotInventory), nameof(GameSlotInventory.TryInventorySlot),
        new[] { typeof(GameItem), typeof(int), typeof(UnityEngine.Vector2), typeof(GridShape), typeof(TagSystem) })]
    internal static class SideBagOrientationPatch
    {
        internal static Func<GameSlotInventory, bool> Ours = slot => slot != null
            && Pockets.SideBagSlots.TryGetValue(slot, out _);
        // Always on: a side bag keeps the direction it is held in. There is no setting for it.
        internal static Func<bool> On = () => true;

        // Whether the offered place is turned: our slot, a real offer, and the bag held
        // another way than the slot would stand it.
        internal static bool Turn(bool on, bool ours, int transfer, int held, int slot) => on && ours
            && transfer >= 1 && ((held % 4) + 4) % 4 != ((slot % 4) + 4) % 4;

        private static void Postfix(GameSlotInventory __instance, GameItem item, GridShape tempShape,
            SlotMarker __result)
        {
            try
            {
                if (__result == null || item == null || !Ours(__instance) || !On())
                    return;
                GridShape shape = tempShape ?? item.modifiedShape;
                if (shape == null || __result.itemGridShape == null)
                    return;
                var held = new GridShapeBuilder(shape);
                if (!Turn(true, true, __result.numTransfer, held.orientation, __instance.defaultOrientation))
                    return;
                __result.itemGridShape = held.SetTransform(0, 0, false, held.orientation);
            }
            catch (Exception error)
            {
                Storage.Fault("keeping a side bag's orientation", error);
            }
        }
    }
}

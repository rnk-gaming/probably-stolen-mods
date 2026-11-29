using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> night = new Lazy<bool>(() => Checked("faucet night callbacks", CheckNight));
        internal static bool NightFits() => night.Value;

        private static bool CheckNight() =>
            Member((System.Reflection.MemberInfo)typeof(GameItem).GetField("onCycleEndSlotItemFunc", Any)
                ?? typeof(GameItem).GetProperty("onCycleEndSlotItemFunc", Any),
                typeof(Action<GameItem, GameInventory, SlotMarker>), false)
            && MemberShape.Method(typeof(GameItem).GetMethod("GetIncompleteSlotInInventory", Type.EmptyTypes),
                typeof(SlotMarker), false, true);
    }
}

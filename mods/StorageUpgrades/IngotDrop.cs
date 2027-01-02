using System;
using LocalMods;
using Attempt = LocalMods.DropEnding.Attempt;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        static partial void ConfigureUpgradeDrop(ref Func<GameItem, GameItem, bool> pair) => pair = IngotPair;
        static partial void ConfigureUpgradeClick(ref Func<GameItem, GameItem, bool> pair) => pair = IngotPair;

        static partial void ConfigureUpgradePreview(ref Func<GameItem, GameItem, bool> question) =>
            question = (source, target) => IngotPair(source, target) && TargetAllows(source, target);

        private static bool IngotPair(GameItem source, GameItem target)
        {
            try
            {
                return source.identifier == "metal_ingot" && StorageUpgrades.IngotDrop.Ready
                    && (StorageUpgrades.MachineStorage.Pair(source, target)
                        ? StorageUpgrades.MachineStorage.On(target.identifier)
                        : Storage.Pair(source, target) && Storage.On(target.identifier));
            }
            catch (Exception error)
            {
                Storage.Fault("identifying an ingot drop target", error);
                return false;
            }
        }

        static partial void ConfigureUpgradeRepeat(ref Func<bool> repeat, ref Func<GameItem, bool> spent)
        {
            repeat = () => Storage.Switch("stack_steps");
            spent = Material.Spent;
        }
    }
}

namespace StorageUpgrades
{
    internal static class IngotDrop
    {
        internal static bool Ready => NativeUpgradePayment.Ready;

        internal static Attempt Match(GameItem source, GameItem target) => source?.identifier == "metal_ingot"
            ? DropEnding.Match(source, target) : null;
    }
}

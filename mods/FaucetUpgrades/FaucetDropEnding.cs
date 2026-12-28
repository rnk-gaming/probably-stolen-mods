using System;
using FaucetUpgrades;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        private const string LogName = "[Faucet Upgrades]";
        private static readonly bool Sections = true;
        private static Action<string> Log => FaucetMod.Log;
        private static Action<string, Exception> LogFault => FaucetMod.GameFault;
        private static bool Enabled() => FaucetRuntime.Running && FaucetRuntime.Current?.Fetching == false;
        private static long FaultCount() => Storage.Faults + FaucetMod.Faults;
        private static int PackedUnits(GameItem source) => CompactedMaterial.ContainedUnits(source);

        private static void ReportAttempt(GameItem source, Drop drop)
        {
            var session = FaucetRuntime.Current;
            GameItem target = drop.Target;
            string targetReason = target == null ? null : SlotProtection.TargetReason(source, target);
            if (targetReason != null)
            {
                DropRefusals.Report(source, target, (_, _) => targetReason, null, "used on the target",
                    LogName, Log, LogFault);
                return;
            }
            if (target != null
                && (ReferenceEquals(session.Faucet, target) || ReferenceEquals(session.core?.Item, target)))
            {
                ReportUpgrade(source, target, (item, _) => session.UpgradeReasons(item, drop.Offered, false),
                    FaucetCompactedMaterial.OtherAllows);
                return;
            }
            bool aimedAtInventory = drop.Inventory != null && !ReferenceEquals(drop.Inventory, source.parentInventory);
            if (aimedAtInventory && ReferenceEquals(session.UpgradeIntake, drop.Inventory)
                && session.core?.Item == null)
            {
                DropRefusals.Report(source, FaucetCore.Identifier,
                    (item, _) => session.UpgradeReasons(item, drop.Offered, true), id => id,
                    "used for an upgrade", LogName, Log, LogFault);
                return;
            }
            var port = aimedAtInventory ? SlotSplit.Port(drop.Inventory) : null;
            if (port != null)
                DropRefusals.Report(source, port, (item, slot) => SlotReason(session, item, slot, target),
                    slot => FaucetCore.Identifier + "." + slot.Key, "placed in the slot", LogName, Log, LogFault);
        }

        private static string SlotReason(FaucetSession session, GameItem item, SlotPort port, GameItem target)
        {
            if (target != null && FaucetCompactedMaterial.OtherAllows(item, target))
                return null;
            string reason = session.SlotReasons(item, port);
            if (!string.IsNullOrEmpty(reason))
                return reason;
            return HasRoom(port.Inventory, item) switch
            {
                Room.Available => null,
                Room.Full when port.Read() != null => "there is no room because the slot already holds an item",
                Room.Full => "there is no room for this item in the slot",
                _ when !GeneralHelper.MayOwnershipAcceptItem(item, port.Inventory) => "the faucet is not owned",
                _ => "the slot does not take this item"
            };
        }
    }
}

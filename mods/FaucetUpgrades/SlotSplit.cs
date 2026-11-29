using System;

namespace FaucetUpgrades
{
    // TryAcceptOnce splits before expelling a unit. Direct unchecked callers may already have expelled the stack.
    internal sealed class SlotSplit
    {
        internal static Func<GameItem, int, GameItem> Split = (item, count) => item.GetSplitItem(count);
        internal static Action<GameItem> Discard = item => item.Destroy();
        internal static Action<GameItem> Validate = item => item.Validate();
        private static readonly string[] wearTags =
        {
            "DURABILITY_TAG", "MAX_DURABILITY_TAG", "DEFAULT_DURABILITY_TAG", "DURABILITY_PRICING_MODE_TAG"
        };
        internal GameItem Source, Unit;
        internal int Count;
        internal GameInventory Home;

        internal static SlotPort Port(GameInventory inventory)
        {
            var session = SlotProtection.Session();
            if (session == null)
                return null;
            foreach (var port in session.Archive.Ports.Values)
                if (ReferenceEquals(port.Inventory, inventory))
                    return port;
            return null;
        }

        internal static SlotSplit Begin(GameItem source, Func<GameItem, bool> accepts)
        {
            if (source == null || source.unitCount <= 1 || !accepts(source))
                return null;
            var transaction = new SlotSplit
            {
                Source = source,
                Count = source.unitCount,
                Home = source.parentInventory
            };
            try
            {
                transaction.Unit = Split(source, 1);
                var unit = transaction.Unit;
                if (unit == null || ReferenceEquals(unit, source) || unit.parentInventory != null
                    || source.unitCount != transaction.Count - 1
                    || !ReferenceEquals(source.parentInventory, transaction.Home)
                    || unit.identifier != source.identifier || unit.unitCount != 1 || !accepts(unit))
                    throw new InvalidOperationException(
                        "Split did not preserve the slot's identity, ownership or unit counts.");
                // The split factory can reset wear. Refuse a refreshed filter if no stack-state adapter ran.
                foreach (string tag in wearTags)
                    if (GameAccess.Read(source, tag) != GameAccess.Read(unit, tag))
                        throw new InvalidOperationException("Split changed saved wear.");
                return transaction;
            }
            catch (Exception error)
            {
                transaction.Rollback();
                FaucetMod.Fault("splitting faucet slot item", error);
                return null;
            }
        }

        internal void Rollback()
        {
            try
            {
                // Never destroy a placed/foreign copy or restore the source while that would duplicate units.
                if (Unit != null && !ReferenceEquals(Unit, Source) && Unit.parentInventory != null)
                    throw new InvalidOperationException(
                        "Split item was placed elsewhere; leaving both objects intact.");
                Source.unitCount = Count;
                // A display fault must not prevent disposal of the spare copy.
                FaucetRuntime.Guard("refreshing restored faucet stack", Source, Validate);
                if (Unit != null && !ReferenceEquals(Unit, Source))
                {
                    Unit.unitCount = 0;
                    Discard(Unit);
                }
            }
            catch (Exception error)
            {
                FaucetMod.Fault("restoring faucet slot split", error);
            }
        }
    }

    internal sealed class SlotTransfer
    {
        internal LocalMods.Material.Frame Payment;
        internal SlotSplit Split;
        internal GameItem Original;
        internal int Amount;

        internal void Restore(SlotMarker marker)
        {
            marker.item = Original;
            marker.numTransfer = Amount;
        }
    }
}

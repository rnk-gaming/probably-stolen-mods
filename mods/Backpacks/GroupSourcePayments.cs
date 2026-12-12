using System;
using System.Collections.Generic;

namespace Backpacks
{
    internal static partial class Drops
    {
        // Called by Stacking after both mods have captured the same group drop.
        internal static bool KeepGroupAtSource(GameItem source, GameItem target, int held)
        {
            if (current == null || current.Finished || current.Target != target || current.SingleSource != null
                || source == null || source.parentInventory == null || held < 1 || source.unitCount < 1
                || Array.IndexOf(current.Items, source) < 0 || !Backpacks.CanApply(source, target))
                return false;
            if (current.GroupPayments == null)
                current.GroupPayments = new List<Drop>();
            if (!current.GroupPayments.Exists(payment => ReferenceEquals(payment.SingleSource, source)))
                current.GroupPayments.Add(new Drop
                {
                    Target = target,
                    SingleSource = source,
                    SourceHome = source.parentInventory,
                    SourceCount = source.unitCount,
                    SourceUnits = Math.Min(held, source.unitCount)
                });
            return true;
        }

        private static void PayGroupAtSource(Drop drop, Func<GameItem, bool> usable)
        {
            foreach (Drop payment in drop.GroupPayments)
                if (payment.GroupTargeted)
                    PayAtSource(payment, usable);
            // The ordinary group settlement still owns other items. It must not
            // borrow stored units of a protected ingredient after that ingredient stops.
            var items = new List<GameItem>();
            var ids = new List<string>();
            for (int i = 0; i < drop.Items.Length; i++)
                if (!drop.GroupPayments.Exists(payment => ReferenceEquals(payment.SingleSource, drop.Items[i])))
                {
                    items.Add(drop.Items[i]);
                    ids.Add(drop.Ids[i]);
                }
            drop.Items = items.ToArray();
            drop.Ids = ids.ToArray();
            drop.StackUnits = 0;
        }

        internal static void GroupTargeted(GameItem source, GameItem target)
        {
            try
            {
                if (current?.Target != target || current.GroupPayments == null)
                    return;
                foreach (Drop payment in current.GroupPayments)
                    if (ReferenceEquals(payment.SingleSource, source))
                        payment.GroupTargeted = true;
            }
            catch (Exception error) { LocalMods.Storage.Fault("recording a backpack group target", error); }
        }
    }
}

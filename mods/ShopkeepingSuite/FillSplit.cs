using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class FillSplit
    {
        // Keep the last reference if both inventories refuse a filled recovery.
        internal static readonly List<GameItem> Stranded = new List<GameItem>();
        private readonly GameItem source, target;
        private readonly int count;
        private readonly GameInventory home;
        private bool recovered;
        internal bool Kept { get; private set; }
        internal GameItem Unit;

        internal FillSplit(GameItem source, GameItem target)
        {
            this.source = source;
            this.target = target;
            count = FillCalls.Count(source);
            home = FillCalls.Home(source);
        }

        internal void Begin()
        {
            Unit = FillCalls.Split(source, 1);
            if (Unit == null || ReferenceEquals(Unit, source) || FillCalls.Count(Unit) != 1
                || FillCalls.Home(Unit) != null || FillCalls.Count(source) != count - 1
                || !ReferenceEquals(FillCalls.Home(source), home)
                || FillCalls.Identifier(Unit) != FillCalls.Identifier(source) || !FillCalls.Empty(Unit))
                throw new InvalidOperationException(
                    "Bottle split changed identity, location, emptiness or unit counts.");
        }

        internal bool Place()
        {
            if (home != null && Accept(home))
                return Kept = true;
            if (!Independent())
                return false;
            GraphNodeStorage main = FillCalls.Main();
            return Kept = main != null && !ReferenceEquals(main, home) && Accept(main);
        }

        private bool Accept(GraphNodeStorage inventory)
        {
            int remaining = FillCalls.Accept(inventory, Unit);
            // A consumed unit belongs to the accepting stack only if it did not return to the empty source.
            return remaining == 0 && FillCalls.Count(source) == count - 1 && !Independent();
        }

        private bool Independent() => FillCalls.Exists(Unit) && FillCalls.Count(Unit) > 0
            && FillCalls.Home(Unit) == null;

        internal void Rollback()
        {
            if (recovered)
                return;
            recovered = true;
            if (Unit != null && !ReferenceEquals(Unit, source))
            {
                // An accept callback can place or merge the bottle before throwing. Never undo that transfer.
                if (!Independent())
                {
                    Kept = FillCalls.Count(source) == count - 1;
                    return;
                }
                if (!FillCalls.Empty(Unit))
                    SuiteMod.Guard("pouring an unfinished bottle back", () => FillCalls.Pour(Unit, target));
                if (!FillCalls.Empty(Unit))
                {
                    KeepFilled();
                    return;
                }
                FillCalls.SetCount(Unit, 0);
                FillCalls.Destroy(Unit);
            }
            FillCalls.SetCount(source, count);
            SuiteMod.Guard("refreshing a restored bottle stack", () => FillCalls.Validate(source));
        }

        private void KeepFilled()
        {
            Kept = true;
            bool placed = home != null && RecoverAccept(home);
            if (!placed && Independent())
            {
                GraphNodeStorage main = null;
                SuiteMod.Guard("finding storage for a recovered bottle", () => main = FillCalls.Main());
                if (main != null && !ReferenceEquals(main, home))
                    placed = RecoverAccept(main);
            }
            if (placed || !Independent())
                return;
            Stranded.Add(Unit);
            SuiteMod.Fault("keeping an unplaced filled bottle", new InvalidOperationException(
                "Both inventories refused the filled bottle. It is retained in memory without a parent; "
                + "it is not in an inventory or guaranteed to survive saving. The empty stack stays reduced."));
        }

        private bool RecoverAccept(GraphNodeStorage inventory)
        {
            bool placed = false;
            // A faulty home must not prevent the main storage from keeping the liquid safe.
            SuiteMod.Guard("placing a recovered filled bottle", () => placed = Accept(inventory));
            return placed || !Independent();
        }
    }
}

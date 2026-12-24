using System;
using System.Collections.Generic;

namespace Stacking
{
    // The keeper set and the collector's closest-match search need a distinct identity for
    // each unit. A candidate is only a list entry. Pricing, processing and removal always
    // use the real source or one split from it. No candidate enters a grid or save.
    internal sealed class UnitCandidate : GameItem
    {
        internal readonly GameItem Source;
        internal readonly Batch Run;
        internal readonly GameInventory Home;
        internal bool Handled;
        internal GameItem Split;
        internal sealed class Batch { internal bool Stopped; }

        // A burglary needs only extra chances. Only butcher candidates share a stop flag.
        internal static List<GameItem> Expand(List<GameItem> items, bool distinct, Predicate<GameItem> stock = null)
        {
            var split = stock ?? IsStack;
            if (!items.Exists(split))
                return items;
            var run = stock == null ? null : new Batch();
            var expanded = new List<GameItem>(items.Count);
            foreach (var item in items)
                if (split(item))
                {
                    for (int n = 0; n < item.unitCount; n++)
                        expanded.Add(distinct ? new UnitCandidate(item, run) : item);
                }
                else
                    expanded.Add(item);
            return expanded;
        }

        internal static bool IsStack(GameItem item) => item != null && item.unitCount > 1;

        internal UnitCandidate(GameItem source, Batch run = null) : base(source.identifier)
        {
            Source = source;
            Run = run;
            Home = source.parentInventory;
            state = source.state;
            modifiedState = source.modifiedState;
            name = source.name;
        }

        public override void Validate() { }
        public override void Destroy() { }
    }
}

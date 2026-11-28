using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class FillRun
    {
        private readonly GameItem source, target;
        private readonly List<GameItem> filled = new List<GameItem>();
        private FillSplit pending;
        private bool changed, pendingPoured, pendingCompleted;

        internal FillRun(GameItem source, GameItem target)
        {
            this.source = source;
            this.target = target;
        }

        internal void Fill()
        {
            int count = FillCalls.Count(source);
            int held = FillCalls.Held(source);
            int limit = held < 0 ? 1 : held == 0 ? count : System.Math.Min(count, held);
            for (int i = 0; i < limit; i++)
            {
                FillAction action = FillRules.Next(FillCalls.Count(source), FillCalls.Empty(target));
                if (action == FillAction.Stop)
                    break;
                if (action == FillAction.FillInPlace)
                {
                    // Pour records the change itself, from what the bottle holds afterwards.
                    Pour(source);
                    break;
                }
                // Register recovery before entering game code; even a split can throw after reducing the count.
                pending = new FillSplit(source, target);
                pending.Begin();
                pendingPoured = !FillCalls.Empty(target);
                Pour(pending.Unit);
                pendingCompleted = true;
                if (FillCalls.Empty(pending.Unit) || !pending.Place())
                {
                    Recover();
                    break;
                }
                changed |= pendingPoured;
                pending = null;
                pendingPoured = false;
                pendingCompleted = false;
            }
        }

        private bool Pour(GameItem bottle)
        {
            bool hadLiquid = !FillCalls.Empty(target);
            // Register before the callback so a transfer followed by a fault still gets its sound update.
            filled.Add(bottle);
            try
            {
                FillCalls.Pour(target, bottle);
            }
            finally
            {
                if (ReferenceEquals(bottle, source))
                    SuiteMod.Guard("checking an in-place bottle pour", () =>
                        changed |= hadLiquid && !FillCalls.Empty(bottle));
            }
            return hadLiquid;
        }

        internal void Recover()
        {
            FillSplit split = pending;
            pending = null;
            if (split == null)
                return;
            SuiteMod.Guard("restoring an unfinished container fill", () =>
            {
                // A receiving filter may have absorbed everything; there is then nothing to pour back.
                bool absorbed = pendingPoured && pendingCompleted
                    && FillCalls.Exists(split.Unit) && FillCalls.Empty(split.Unit);
                split.Rollback();
                changed |= pendingPoured && (split.Kept || absorbed);
            });
            pendingPoured = false;
            pendingCompleted = false;
        }

        internal void Finish()
        {
            if (!changed)
                return;
            SuiteMod.Guard("playing the container pour sound", FillCalls.PourSound);
            SuiteMod.Guard("updating the supplying bottle sound", () => FillCalls.BottleSound(target));
            foreach (GameItem bottle in filled)
                SuiteMod.Guard("updating a filled bottle sound", () =>
                {
                    if (FillCalls.Exists(bottle) && FillCalls.Count(bottle) > 0 && !FillCalls.Empty(bottle))
                        FillCalls.BottleSound(bottle);
                });
            SuiteMod.Guard("refreshing filled bottles", FillCalls.Refresh);
        }
    }
}

using System;
using System.Collections.Generic;

namespace AutoBottler
{
    // Keep exceptions aggregated by game code intact when reporting our own recovery faults.
    internal sealed class BottlingFaults : AggregateException
    {
        internal BottlingFaults(IEnumerable<Exception> faults) : base(faults)
        {
        }
    }

    internal sealed partial class BottlingAttempt
    {
        private void FinishStarted(List<Exception> faults)
        {
            Recover(faults, () =>
            {
                if (!game.DiscardIfSpent(bottle) && game.Home(bottle) != game.Output
                    && !game.Move(game.Output, bottle))
                    throw new InvalidOperationException("The started bottle could not be placed in Output.");
            });
            Recover(faults, () =>
            {
                if (!game.DiscardIfSpent(bottle) && game.Home(bottle) == null)
                    game.Recover(bottle, game.Bottles);
            });
            usedYeast?.ReturnSurvivors(faults);
        }

        private void Settle(List<Exception> faults)
        {
            if (pendingPrint != null)
                Recover(faults, () =>
                {
                    if (game.Exists(pendingPrint))
                        game.Destroy(pendingPrint);
                });
            Recover(faults, () =>
            {
                if (mayHaveOpenedDialog && game.DialogOpen)
                    game.CloseDialog();
            });
            if (!Started && usedYeast != null)
                Recover(faults, () => Started = game.State(bottle) == 1);
            // Identify merges before cleaning up the spent yeast references.
            Dictionary<string, int> merged = null;
            Recover(faults, () => merged = usedYeast?.MergedCandidates());
            if (Started)
                FinishStarted(faults);
            else
                Restore(faults);
            if (merged != null)
                Recover(faults, () => usedYeast.ReturnMerged(merged));
        }

        private void Restore(List<Exception> faults)
        {
            // The normal add path can merge units. Return the live children as well as any loose split.
            var returns = new Dictionary<GameItem, GameInventory>();
            foreach (var entry in moved)
                returns[entry.Item] = entry.Grid;
            Recover(faults, () =>
            {
                if (contents == null)
                    return;
                foreach (var item in game.Items(contents))
                    if (game.Exists(item) && !returns.ContainsKey(item))
                        returns[item] = game.IsYeast(item) ? game.Yeast : game.Ingredients;
            });
            if (bottle != null)
                returns[bottle] = game.Bottles;
            RetryReturns(game, returns, faults);
        }

        internal static void RetryReturns(BottlerGame game, Dictionary<GameItem, GameInventory> returns,
            List<Exception> faults)
        {
            foreach (var entry in returns)
                Recover(faults, () =>
                {
                    if (!game.DiscardIfSpent(entry.Key) && game.Home(entry.Key) != entry.Value)
                        game.Recover(entry.Key, entry.Value);
                });
        }

        internal static void Recover(List<Exception> faults, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                faults.Add(error);
            }
        }
    }
}

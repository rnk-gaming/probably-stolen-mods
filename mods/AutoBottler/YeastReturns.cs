using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoBottler
{
    internal sealed class YeastReturns
    {
        private readonly BottlerGame game;
        private readonly (GameItem Item, string Id, int Units)[] loaded;
        private readonly (GameInventory Grid, Dictionary<GameItem, (string Id, int Units)> Stacks)[] destinations;

        internal YeastReturns(BottlerGame game, GameItem bottle, GameItem[] contents)
        {
            this.game = game;
            loaded = contents.Where(game.IsYeast).Select(item => (item, game.Id(item), game.Units(item))).ToArray();
            if (loaded.Length == 0)
            {
                destinations = Array.Empty<(GameInventory, Dictionary<GameItem, (string, int)>)>();
                return;
            }
            var ids = new HashSet<string>(loaded.Select(entry => entry.Id));
            destinations = new[] { game.Shop, game.Home(bottle) }.Where(grid => grid != null).Distinct()
                .Select(grid => (grid, game.Items(grid).Where(item => ids.Contains(game.Id(item)))
                    .ToDictionary(item => item, item => (game.Id(item), game.Units(item))))).ToArray();
        }

        internal void ReturnSurvivors(List<Exception> faults)
        {
            foreach (var entry in loaded)
                BottlingAttempt.Recover(faults, () =>
                {
                    if (game.DiscardIfSpent(entry.Item))
                        return;
                    var former = game.Home(entry.Item);
                    if (former == game.Yeast)
                        return;
                    int units = game.Units(entry.Item);
                    var item = units <= entry.Units ? entry.Item
                        : BottlingAttempt.Split(game, entry.Item, former, units, entry.Units);
                    if (item == null)
                        return;
                    BottlingAttempt.Recover(faults, () => Return(item, former));
                    if (item != entry.Item && former == null)
                        game.Recover(entry.Item, null);
                });
        }

        internal Dictionary<string, int> MergedCandidates() => loaded.Where(entry => WasMerged(entry.Item))
            .GroupBy(entry => entry.Id).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Units));

        private bool WasMerged(GameItem item) => !game.Exists(item) || game.Units(item) < 1 && game.Home(item) == null;

        internal void ReturnMerged(Dictionary<string, int> candidates)
        {
            foreach (var lost in candidates)
            {
                int remaining = lost.Value;
                foreach (var (grid, before) in destinations)
                {
                    ReturnIncrease(lost.Key, grid, before, ref remaining);
                    if (remaining == 0)
                        break;
                }
            }
        }

        private void ReturnIncrease(string id, GameInventory grid,
            Dictionary<GameItem, (string Id, int Units)> before, ref int remaining)
        {
            // Live references still in this grid were already offered to Yeast. Do not count them twice.
            var originals = new HashSet<GameItem>(loaded.Select(entry => entry.Item));
            var matches = game.Items(grid).Where(item => !originals.Contains(item) && game.Exists(item)
                && game.Id(item) == id).ToArray();
            var stacks = matches.Where(item => !game.DiscardIfSpent(item)).ToArray();
            int oldCount = before.Values.Where(entry => entry.Id == id).Sum(entry => entry.Units);
            int available = Math.Min(remaining, stacks.Sum(game.Units) - oldCount);

            foreach (var stack in stacks)
            {
                if (available <= 0)
                    return;
                int units = game.Units(stack);
                before.TryGetValue(stack, out var old);
                int count = Math.Min(available, units - old.Units);
                if (count <= 0)
                    continue;
                var item = count == units ? stack : BottlingAttempt.Split(game, stack, grid, units, count);
                if (item == null || !Return(item, grid))
                    return;
                remaining -= count;
                available -= count;
            }
        }

        private bool Return(GameItem item, GameInventory former)
        {
            var faults = new List<Exception>();
            bool placed = false;
            BottlingAttempt.Recover(faults, () => placed = game.Move(game.Yeast, item));
            BottlingAttempt.Recover(faults, () =>
            {
                if (!game.DiscardIfSpent(item) && game.Home(item) == null)
                    game.Recover(item, former);
            });
            if (faults.Count != 0)
                throw new BottlingFaults(faults);
            return placed;
        }
    }
}

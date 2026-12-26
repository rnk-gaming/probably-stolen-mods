using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoBottler
{
    internal readonly struct Portion
    {
        internal readonly GameItem Source;
        internal readonly GameInventory Grid;
        internal readonly int Count;
        internal readonly (string Id, bool Yeast) Key;

        internal Portion(GameItem source, GameInventory grid, int count, (string, bool) key)
        {
            Source = source;
            Grid = grid;
            Count = count;
            Key = key;
        }
    }

    internal static class BottlingStock
    {
        internal static bool Matches(BottlerGame game, List<Portion> portions, GameItem[] loaded)
        {
            var planned = portions.GroupBy(portion => portion.Key)
                .ToDictionary(group => group.Key, group => group.Sum(portion => (long)portion.Count));
            if (!loaded.Any(game.CanFerment) || loaded.Any(item => !game.Owned(item) || game.Units(item) <= 0))
                return false;
            var actual = loaded.GroupBy(item => Key(game, item)).ToArray();
            return actual.Length == planned.Count && actual.All(group => planned.TryGetValue(group.Key, out long count)
                && count == group.Sum(item => (long)game.Units(item)));
        }

        private static (string Id, bool Yeast) Key(BottlerGame game, GameItem item) =>
            (game.Id(item), game.IsYeast(item));

        private static (bool Unreadable, int X, int Y) YeastOrder(BottlerGame game, GameItem item)
        {
            try
            {
                var (x, y) = game.Position(item);
                return (false, x, y);
            }
            catch (Exception)
            {
                return (true, 0, 0);
            }
        }

        internal static Stop Plan(BottlerGame game, List<Portion> portions)
        {
            var yeast = game.Items(game.Yeast).Where(item => game.Owned(item) && game.IsYeast(item)
                && game.Units(item) > 0).OrderBy(item => YeastOrder(game, item)).FirstOrDefault();
            if (yeast == null)
                return Stop.NoYeast;

            var pattern = game.Items(game.Recipe).Where(item => game.Owned(item) && !game.IsYeast(item)
                && game.Units(item) > 0).ToArray();
            if (pattern.Length == 0 || (!pattern.Any(game.CanFerment) && !game.CanFerment(yeast)))
                return Stop.Refused;

            foreach (var entry in pattern.GroupBy(game.Id))
            {
                var grid = game.Ingredients;
                long needed = entry.Sum(item => (long)game.Units(item));
                var stock = game.Items(grid).Where(item => game.Owned(item) && game.Id(item) == entry.Key
                    && !game.IsYeast(item) && game.Units(item) > 0).OrderByDescending(game.Condition);
                foreach (var source in stock)
                {
                    int count = (int)Math.Min(needed, game.Units(source));
                    portions.Add(new Portion(source, grid, count, (entry.Key, false)));
                    needed -= count;
                    if (needed == 0)
                        break;
                }
                if (needed != 0)
                    return Stop.NoIngredients;
            }
            portions.Add(new Portion(yeast, game.Yeast, 1, Key(game, yeast)));
            return Stop.None;
        }
    }
}

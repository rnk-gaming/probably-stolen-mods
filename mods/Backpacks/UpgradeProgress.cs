using System;
using System.Collections.Generic;
using LocalMods;

namespace Backpacks
{
    internal static class UpgradeProgress
    {
        internal static int[] Read(GameItem item, string[] keys)
        {
            var values = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                values[i] = Storage.Read(item, keys[i]);
            return values;
        }

        // Callers first check the recipe and progress lengths for their own track.
        internal static int[] Advance(int[] recipe, int[] progress, string[] materials, string material)
        {
            for (int i = 0; i < progress.Length; i++)
                if (progress[i] < 0 || progress[i] > recipe[i])
                    return null;
            int index = Array.IndexOf(materials, material);
            if (index < 0 || progress[index] >= recipe[index])
                return null;
            int[] next = (int[])progress.Clone();
            next[index]++;
            return next;
        }

        internal static bool Complete(int[] recipe, int[] progress)
        {
            if (recipe == null || progress == null || progress.Length != recipe.Length)
                return false;
            for (int i = 0; i < recipe.Length; i++)
                if (progress[i] != recipe[i])
                    return false;
            return true;
        }

        internal static string Describe(string[] materials, int[] recipe, int[] progress)
        {
            if (recipe == null)
                return "";
            var needs = new List<string>(recipe.Length);
            for (int i = 0; i < recipe.Length; i++)
                if (recipe[i] > 0)
                    needs.Add(TextTable.Get(TextKeys.MaterialProgress,
                        BackpackItemNames.Name(materials[i]), progress[i], recipe[i]));
            return string.Join(", ", needs);
        }
    }
}

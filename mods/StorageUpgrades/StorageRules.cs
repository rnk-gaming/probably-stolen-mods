using System;
using System.Collections.Generic;

namespace LocalMods
{
    // Values only: no game objects, settings or Unity access.
    internal static partial class StorageRules
    {
        internal const string HypertechBay = "hypertech_bay";

        internal static readonly Dictionary<string, int[]> Bays = new Dictionary<string, int[]>
        {
            { "smuggler_bay_mini", new[] { 3, 3, 6, 6 } },
            { "smuggler_bay", new[] { 5, 5, 10, 10 } },
            { "smuggler_bay_mod", new[] { 8, 8, 16, 16 } },
            { "machine_bay", new[] { 6, 8, 12, 14 } },
            { "machine_bay_ext", new[] { 11, 14, 20, 20 } },
            { "storage_bay", new[] { 10, 10, 16, 16 } },
            { "storage_bay_large", new[] { 17, 10, 20, 20 } },
            { "storage_bay_gun", new[] { 17, 10, 20, 16 } },
            { "storage_bay_chem", new[] { 17, 10, 20, 16 } },
            { HypertechBay, new[] { 16, 30, 28, 30 } }
        };

        internal static int[] BaySize(int bw, int bh, int columns, int rows, int currentWidth, int currentHeight)
        {
            StorageSize size = BayDimensions(bw, bh, columns, rows, new StorageSize(currentWidth, currentHeight));
            return new[] { size.Width, size.Height };
        }

        internal static StorageSize BayDimensions(int bw, int bh, int columns, int rows, StorageSize current)
            => new StorageSize(Math.Max(current.Width, Add(bw, columns)), Math.Max(current.Height, Add(bh, rows)));

        private static int Add(int basis, int extra) => (int)Math.Min(int.MaxValue, (long)basis + Math.Max(0, extra));

        internal static int[] NextBay(int bw, int bh, int mw, int mh, int w, int h)
            => NextBayDimensions(bw, bh, mw, mh, new StorageSize(w, h)).ToArray();

        internal static StorageSize NextBayDimensions(int bw, int bh, int mw, int mh, StorageSize current)
        {
            int width = Math.Max(bw, current.Width), height = Math.Max(bh, current.Height);
            if (width >= mw && height >= mh)
                return default;
            bool column = ((long)width - bw + height - bh) % 2 == 0;
            if (width >= mw)
                column = false;
            else if (height >= mh)
                column = true;
            return new StorageSize(width + (column ? 1 : 0), height + (column ? 0 : 1));
        }

        // The vanilla sequence intentionally rounds x3 and x6 down by one square.
        private static readonly StorageSize[] Crates =
        {
            new StorageSize(7, 5), new StorageSize(10, 7), new StorageSize(13, 8),
            new StorageSize(14, 10), new StorageSize(16, 11), new StorageSize(19, 11)
        };

        // The rectangular second row appears only after three more cases have paid for it.
        private static readonly StorageSize[] Beer =
        {
            new StorageSize(8, 4), new StorageSize(16, 4), new StorageSize(24, 4),
            new StorageSize(24, 4), new StorageSize(24, 4), new StorageSize(24, 8)
        };

        // Factory base sizes are stable for a loaded assembly. Cache values, never game objects,
        // so tooltips and drag targeting do not repeat the bounded grid search.
        private static readonly Dictionary<(int, int, int), StorageSize> crateSizes =
            new Dictionary<(int, int, int), StorageSize>();

        internal static int[] CrateSize(int bw, int bh, int multiplier)
            => CrateDimensions(bw, bh, multiplier).ToArray();

        internal static StorageSize CrateDimensions(int bw, int bh, int multiplier)
        {
            if (bw <= 0 || bh <= 0 || multiplier < 1 || multiplier > 6)
                return default;
            if (bw == 7 && bh == 5)
                return Crates[multiplier - 1];
            // Fit rejects larger bases, so they need no cache entry.
            if (bw > 210 || bh > 210)
                return default;
            var key = (bw, bh, multiplier);
            if (!crateSizes.TryGetValue(key, out StorageSize size))
            {
                size = ChooseCrateSize(bw, bh, multiplier);
                crateSizes.Add(key, size);
            }
            return size;
        }

        private static StorageSize ChooseCrateSize(int bw, int bh, int multiplier)
        {
            StorageSize fit = Fit(bw, bh, multiplier);
            if (!fit.Exists)
                return default;
            // A last reachable multiplier takes the vanilla largest grid only if every
            // earlier size fits inside it: joined crates never lose a column or a row.
            StorageSize top = Crates[Crates.Length - 1];
            if (multiplier < 6 && Fit(bw, bh, multiplier + 1).Exists)
                return fit;
            if (bw > top.Width || bh > top.Height)
                return fit;
            for (int m = 1; m <= multiplier; m++)
            {
                StorageSize earlier = m == multiplier ? fit : Fit(bw, bh, m);
                if (!earlier.Exists || earlier.Width > top.Width || earlier.Height > top.Height)
                    return fit;
            }
            return top;
        }

        // Smallest sufficient area, squarest on a tie; the game permits at most 210 squares.
        private static StorageSize Fit(int bw, int bh, int multiplier)
        {
            if (bw > 210 || bh > 210)
                return default;
            long area = (long)bw * bh * multiplier;
            StorageSize best = default;
            for (int width = 3; width <= 21; width++)
                for (int height = 1; height <= 11 && height <= width - 2; height++)
                {
                    int squares = width * height;
                    if (squares < area || squares > 210)
                        continue;
                    if (!best.Exists || squares < best.Width * best.Height
                        || (squares == best.Width * best.Height && width - height < best.Width - best.Height))
                        best = new StorageSize(width, height);
                }
            return best;
        }

        internal static int MostCrates(int bw, int bh, int limit)
        {
            int most = 0;
            for (int m = 1; m <= Clamp(limit, 1, 6); m++)
                if (CrateDimensions(bw, bh, m).Exists)
                    most = m;
            return most;
        }

        internal static int[] BeerSize(int multiplier) => BeerDimensions(multiplier).ToArray();

        internal static int BeerPictureIndex(int count, int capacity)
        {
            if (count <= 0 || capacity <= 0)
                return 0;
            return (int)Math.Min(8, ((long)count * 8 + capacity - 1) / capacity);
        }

        internal static StorageSize BeerDimensions(int multiplier)
            => multiplier < 1 || multiplier > 6 ? default : Beer[multiplier - 1];

        internal static int Sum(int target, int donor, int limit)
        {
            long sum = (long)target + donor;
            return target < 1 || donor < 1 || sum > Clamp(limit, 1, 6) ? 0 : (int)sum;
        }
    }
}

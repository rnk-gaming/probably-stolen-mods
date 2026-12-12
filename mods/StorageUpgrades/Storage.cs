using System;

namespace LocalMods
{
    // Plans contain values only; targeting must not allocate an upgrade transaction.
    internal static partial class Storage
    {
        internal const string CratesTag = "MACHINE_UPGRADES_CRATES_INT";
        internal const string BaseColumnsTag = "MACHINE_UPGRADES_CRATE_BASE_COLUMNS_INT";
        internal const string BaseRowsTag = "MACHINE_UPGRADES_CRATE_BASE_ROWS_INT";

        // Ingots retain vanilla upgrade perks. A joined container is always used up.
        internal static Action<GameItem> Consume = item =>
        {
            if (item.identifier == "metal_ingot")
                Material.UseOne(item);
            else
                Material.UseUnit(item);
        };

        internal static bool IsCrate(string id) => id == "eng_box" || id == "med_box"
            || id == "sec_box" || id == "service_box" || id == "evidence_box";

        internal static bool Supported(string id) => id != null
            && (StorageRules.Bays.ContainsKey(id) || IsCrate(id) || id == "beerCase");

        internal static bool Pair(GameItem source, GameItem target) => source != null && target != null
            && source != target && Supported(target.identifier)
            && (StorageRules.Bays.ContainsKey(target.identifier)
                ? source.identifier == "metal_ingot" : source.identifier == target.identifier);

        private static bool On(string id) => Switch("storage_enabled")
            && (StorageRules.Bays.ContainsKey(id) || Switch(id == "beerCase" ? "beer_case_enabled" : "crates_enabled"));

        private static StorageSize Current(GameItem item) => Current(Sizes(item));

        private static StorageSize Current(int[][] pages)
        {
            if (pages == null || pages.Length == 0)
                return default;
            int width = 0, height = 0;
            foreach (int[] page in pages)
            {
                if (!StorageSize.Valid(page))
                    throw new InvalidOperationException("Invalid storage shape");
                width = Math.Max(width, page[0]);
                height = Math.Max(height, page[1]);
            }
            return new StorageSize(width, height);
        }

        private static int Multiplier(GameItem item)
        {
            int extra = Read(item, CratesTag);
            return extra < 0 || extra > 5 ? 0 : extra + 1;
        }

        private static StorageSize Basis(GameItem item, StorageSize current)
        {
            if (item.identifier == "beerCase")
                return new StorageSize(8, 4);
            int width = Read(item, BaseColumnsTag), height = Read(item, BaseRowsTag);
            if (width > 0 && height > 0)
                return new StorageSize(width, height);
            // The factory's original grid must not be inferred from an already enlarged save.
            return Multiplier(item) == 1 ? current : new StorageSize(7, 5);
        }

        private static StorageSize BaySize(GameItem item, int[] basis, StorageSize current)
            => StorageRules.BayDimensions(basis[0], basis[1], Read(item, ColumnsTag), Read(item, RowsTag), current);

        private static StorageSize NextBay(GameItem item, int[] basis, StorageSize current)
            => StorageRules.NextBayDimensions(basis[0], basis[1],
                StorageRules.Clamp(Setting(baySettingKeys[item.identifier].Columns, basis[2]), basis[0], basis[2]),
                StorageRules.Clamp(Setting(baySettingKeys[item.identifier].Rows, basis[3]), basis[1], basis[3]),
                current);

        private struct Plan
        {
            internal StorageSize Size, Base;
            internal int Multiplier;
            internal bool Bay;
        }

        private static Plan Prepare(GameItem source, GameItem target)
        {
            if (!Pair(source, target) || !On(target.identifier) || InCombat() || !Owned(source) || !Owned(target))
                return default;
            StorageSize current = Current(target);
            if (!current.Exists)
                return default;
            if (StorageRules.Bays.TryGetValue(target.identifier, out int[] bay))
                return new Plan
                {
                    Size = NextBay(target, bay, BaySize(target, bay, current)),
                    Base = new StorageSize(bay[0], bay[1]),
                    Bay = true
                };
            if ((source.unitCount > 1 && !Switch("stack_steps")) || Locked(source) || Locked(target) || !Empty(source))
                return default;
            int sum = StorageRules.Sum(Multiplier(target), Multiplier(source), Setting("crate_limit", 6));
            if (sum == 0)
                return default;
            StorageSize basis = Basis(target, current);
            StorageSize size = JoinedSize(target.identifier, basis, sum);
            if (!size.Exists)
                return default;
            return new Plan { Size = size.AtLeast(current), Base = basis, Multiplier = sum };
        }

        private static StorageSize JoinedSize(string id, StorageSize basis, int multiplier)
            => id == "beerCase" ? StorageRules.BeerDimensions(multiplier)
                : StorageRules.CrateDimensions(basis.Width, basis.Height, multiplier);

        internal static bool CanApply(GameItem source, GameItem target)
        {
            try
            { return Prepare(source, target).Size.Exists; }
            catch (Exception error)
            {
                Fault("storage targeting", error);
                return false;
            }
        }

        internal static bool Verdict(GameItem source, GameItem target, bool original)
        {
            // Only add a yes: the game may also allow storing a crate inside another crate.
            try
            { return original || (On(target.identifier) && Prepare(source, target).Size.Exists); }
            catch (Exception error)
            {
                Fault("storage targeting", error);
                return original;
            }
        }

        internal static bool Apply(GameItem source, GameItem target)
        {
            try
            {
                Plan plan = Prepare(source, target);
                if (!plan.Size.Exists)
                    return false;
                CommitSize(target, plan);
                try
                { Consume(source); }
                catch (Exception error) { Fault("using up the upgrade material", error); }
                return true;
            }
            catch (Exception error)
            {
                Fault("storage upgrade", error);
                return false;
            }
        }

        private static void CommitSize(GameItem target, Plan plan)
        {
            // Tags precede grids and payment. Once a grid grows the upgrade is committed,
            // even if validation fails, so the same donor cannot pay for another attempt.
            string[] keys = plan.Bay ? BayKeys : CrateKeys;
            int columns = plan.Size.Width - plan.Base.Width, rows = plan.Size.Height - plan.Base.Height;
            int[] values = plan.Bay ? new[] { columns, rows }
                : new[] { plan.Base.Width, plan.Base.Height, plan.Multiplier - 1, columns, rows };
            int[] before = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                before[i] = Read(target, keys[i]);
            int[][] gridsBefore = Array.ConvertAll(Sizes(target), page => (int[])page.Clone());
            try
            {
                for (int i = 0; i < keys.Length; i++)
                    Write(target, keys[i], values[i]);
                Resize(target, plan.Size.Width, plan.Size.Height);
            }
            catch (Exception error)
            {
                bool grew = false;
                try
                { grew = Material.Grew(gridsBefore, Sizes(target)); }
                catch (Exception checkError) { Fault("checking grown storage", checkError); }
                if (grew)
                    Fault("validating grown storage", error);
                else
                {
                    for (int i = 0; i < keys.Length; i++)
                    {
                        try
                        { Write(target, keys[i], before[i]); }
                        catch (Exception rollbackError) { Fault("putting storage tags back", rollbackError); }
                    }
                    throw;
                }
            }
        }

        internal static readonly string[] BayKeys = { ColumnsTag, RowsTag };
        private static readonly string[] CrateKeys =
            { BaseColumnsTag, BaseRowsTag, CratesTag, ColumnsTag, RowsTag };
    }
}

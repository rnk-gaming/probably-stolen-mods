using System;
using System.Collections.Generic;
using LocalMods;

namespace Backpacks
{
    // Values only, including the priority shared with the older backpack upgrades.
    internal static class PocketRules
    {
        internal static readonly string[] Materials = { "wire", "nuts_metal", "module_bay_expansion_kit", "metal_ingot",
            "scrap_metal" };
        private static readonly int[] Sewn = { 2, 1, 0, 0, 0 }, Kit = { 0, 0, 1, 0, 0 }, Tools = { 0, 0, 0, 1, 2 };
        private static readonly Dictionary<string, int[][]> Recipes = new Dictionary<string, int[][]>
        {
            { "kids_backpack", new[] { Sewn } }, { "kids_backpack_large", new[] { Sewn } },
            { "backpack_small", new[] { Sewn } },
            { "backpack_medium", new[] { Sewn, Kit } }, { OwnPacks.Medium, new[] { Sewn, Kit } },
            { "backpack_large", new[] { Kit, Kit } }, { OwnPacks.Large, new[] { Kit, Kit } }
        };

        internal static int Maximum(string id) => id != null && Recipes.TryGetValue(id,
            out int[][] recipes) ? recipes.Length : 0;
        internal static bool Toolbox(string id) => id == "backpack_medium" || id == "backpack_large"
            || OwnPacks.IsOwnPack(id);

        internal static bool UsesMaterial(string id, string material, bool toolbox)
        {
            int index = Array.IndexOf(Materials, material);
            if (index < 0)
                return false;
            if (toolbox)
                return Toolbox(id) && Tools[index] > 0;
            if (Recipes.TryGetValue(id, out int[][] recipes))
                foreach (int[] recipe in recipes)
                    if (recipe[index] > 0)
                        return true;
            return false;
        }

        // Every caller gets an independent recipe, including the mod and its tests.
        internal static int[] Recipe(string id, int level, bool toolbox)
        {
            if (toolbox)
                return Toolbox(id) && level == 0 ? (int[])Tools.Clone() : null;
            return level >= 0 && level < Maximum(id) ? (int[])Recipes[id][level].Clone() : null;
        }

        internal static int Choose(int earlier, bool pockets,
            bool toolbox) => earlier != 0 ? earlier : pockets ? 5 : toolbox ? 6 : 0;

        internal static int[] Drop(int[] recipe, int[] progress, string material)
        {
            if (recipe == null || progress == null || recipe.Length != Materials.Length
                || progress.Length != recipe.Length)
                return null;
            return UpgradeProgress.Advance(recipe, progress, Materials, material);
        }

        internal static bool Complete(int[] recipe, int[] progress) => UpgradeProgress.Complete(recipe, progress);

        // Whether `target` is met walking upward from `start`. A walk that is cut short
        // by the limit answers yes: when in doubt the bag is refused.
        internal static bool Above<T>(T start, T target, Func<T, IEnumerable<T>> parents, int limit) where T : class
        {
            var seen = new HashSet<T>();
            var queue = new Queue<T>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                T node = queue.Dequeue();
                if (node == null || !seen.Add(node))
                    continue;
                if (node == target)
                    return true;
                if (seen.Count >= limit)
                    return true;
                IEnumerable<T> up = parents(node);
                if (up != null)
                    foreach (T parent in up)
                        queue.Enqueue(parent);
            }
            return false;
        }

        internal static bool PocketItem(string id, bool owned, bool self) => owned && !self
            && (id == "fanny_pack" || id == "satchel" || id == "kids_backpack" || id == "kids_backpack_large"
                || id == "backpack_small");
        // The Hauler's Pack alone also takes the game's Backpack (Basic), id backpack_medium,
        // as a side bag, to distinguish the two packs of our own.
        internal const string LargeSideBagHost = OwnPacks.Large, LargeSideBag = "backpack_medium";
        internal static bool PocketItem(string hostId, string id, bool owned, bool self) =>
            PocketItem(id, owned, self) || (owned && !self && hostId == LargeSideBagHost
                && id == LargeSideBag);
        internal static bool ToolboxItem(bool tagged, bool owned, bool self) => tagged && owned && !self;

        internal static int NewLayout(int layout, int pockets, int toolbox) =>
            layout == 0 && pockets == 0 && toolbox == 0 ? 2 : layout;

        internal static bool CanMove(int layout, int pockets, int toolbox, bool empty) =>
            (layout == 0 || layout == 1) && (pockets > 0 || toolbox > 0) && empty;

        internal static bool SlotsEmpty(int expected, bool[] occupied)
        {
            if (occupied == null || occupied.Length != expected)
                return false;
            foreach (bool slot in occupied)
                if (slot)
                    return false;
            return true;
        }

        // Layout 2: cell numbers 0 to 3 are the side bags and 4 is the toolbox slot. The
        // bags lie two wide in a grid of their own: 0 and 1 on its first row, 2 and 3 on
        // its second. The toolbox slot lies under that grid (see NestedGrid).
        // Saves of the old layout lose side-bag and toolbox contents on load unless migrated.
        internal const int AttachedColumns = 2;
        internal static int CellColumn(int cell) => cell % AttachedColumns;
        internal static int CellRow(int cell) => cell / AttachedColumns;

        internal static int SlotRow(string id, int pockets, int entry) => entry == -1 ? Math.Max(Maximum(id),
            pockets) : entry;

        internal static int AttachedRows(string id, int pockets, int layout) => layout == 2 ? 5
            : Math.Max(Maximum(id), pockets) + (Toolbox(id) ? 1 : 0);

        internal static int ExpectedSlots(string id, int pockets, int toolbox,
            int layout) => StorageRules.Clamp(pockets, 0, 4)
            + (layout == 1 || layout == 2 ? (Toolbox(id) ? 1 : 0) : toolbox > 0 ? 1 : 0);

        // The callbacks differ deliberately: append uses minimum sizes in layout 1,
        // whereas cell always names a cell in layout 2. Share this choice with tests.
        internal static bool PlaceAttached(string id, int pockets, int entry, int layout,
            Func<int, bool> append, Func<int, bool> cell) => layout == 2 ? cell(entry == -1 ? 4 : entry)
                : append(SlotRow(id, pockets, entry));

        // -1 denotes the toolbox, reserved before purchase in layouts 1 and 2.
        internal static int[] AttachOrder(string id, int pockets, int toolbox, int layout)
        {
            var order = new List<int>();
            if (layout == 1 && Toolbox(id))
                order.Add(-1);
            for (int n = 0; n < StorageRules.Clamp(pockets, 0, 4); n++)
                order.Add(n);
            if ((layout == 0 && toolbox > 0) || (layout == 2 && Toolbox(id)))
                order.Add(-1);
            return order.ToArray();
        }

        internal static string Structure(int layout, int toolbox) => layout == 1 || layout == 2 ? "attached"
            : layout != 0 ? "unknown" : toolbox == 1 ? "legacy-wide" : toolbox >= 2 ? "legacy-narrow" : "legacy";

        // Keep panel mutations testable without constructing the game's windows.
        internal static Action ReplacePanels<T>(Func<IEnumerable<T>> panels, Func<T, string> role,
            Func<T, bool> detach, Action<T> add, T replacement)
        {
            var before = new List<T>(panels());
            bool SlotPanel(T panel) => role(panel) == Pockets.PocketRole || role(panel) == Pockets.ToolboxRole
                || role(panel) == Pockets.AttachedRole;
            before.RemoveAll(panel => !SlotPanel(panel));
            before.Sort((left, right) => string.CompareOrdinal(role(left), role(right)));
            Action rollback = () =>
            {
                if (new List<T>(panels()).Contains(replacement) && !detach(replacement))
                    throw new InvalidOperationException("Panel rollback detach failed");
                foreach (T panel in before)
                    if (!new List<T>(panels()).Contains(panel))
                        add(panel);
                var restored = new List<T>(panels());
                if (restored.Contains(replacement) || before.Exists(panel => !restored.Contains(panel)))
                    throw new InvalidOperationException("Panel rollback restore failed");
            };
            try
            {
                // Toolbox first leaves a prefix of the old order if a detach fails;
                // rollback can then append the missing panels without detaching storage.
                for (int i = before.Count - 1; i >= 0; i--)
                    if (!detach(before[i]))
                        throw new InvalidOperationException("Old panel detach failed");
                add(replacement);
                var after = new List<T>(panels());
                if (!after.Contains(replacement) || after.Exists(panel => SlotPanel(panel)
                    && !EqualityComparer<T>.Default.Equals(panel, replacement)))
                    throw new InvalidOperationException("Attached panel replacement failed");
                return rollback;
            }
            catch
            {
                try
                {
                    rollback();
                }
                catch (Exception error)
                {
                    Storage.Fault("putting backpack panels back", error);
                }
                throw;
            }
        }

        // The game search cannot stop at items when searching for grids. Breadth
        // first is also the game's save order; stop at both items and found grids.
        internal static List<T> Pages<T>(T root, Func<T, IEnumerable<T>> children, Func<T, bool> item, Func<T,
            bool> grid) where T : class
            => GridWalk.Pages(root, children, item, grid);
    }
}

using System;
using LocalMods;

namespace Backpacks
{
    internal static partial class Pockets
    {
        internal const string PocketsTag = "MACHINE_UPGRADES_POCKETS_INT", ToolboxTag = "MACHINE_UPGRADES_TOOLBOX_INT";
        internal const string PocketRole = "mu_pockets", ToolboxRole = "mu_toolbox";
        internal const string LayoutTag = "MACHINE_UPGRADES_LAYOUT_INT", AttachedRole = "mu_attached";
        internal static readonly string[] PocketProgressTags = ProgressTags("POCKETS"),
            ToolboxProgressTags = ProgressTags("TOOLBOX");
        private static string[] ProgressTags(string kind)
        {
            var tags = new string[PocketRules.Materials.Length];
            for (int i = 0; i < tags.Length; i++)
                tags[i] = "MACHINE_UPGRADES_" + kind + "_" + PocketRules.Materials[i].ToUpperInvariant() + "_INT";
            return tags;
        }

        internal sealed class Plan
        {
            internal string[] Keys;
            internal int[] Values;
            internal int Needed;
            internal bool Open, Complete;
        }

        internal static Plan Prepare(GameItem source, GameItem target, bool toolbox)
            => PrepareMaterial(source.identifier, target, toolbox);

        internal static Plan PrepareMaterial(string material, GameItem target, bool toolbox)
        {
            if (!Backpacks.Switch(toolbox ? "backpack_toolbox_enabled" : "backpack_pockets_enabled"))
                return null;
            string tag = toolbox ? ToolboxTag : PocketsTag;
            int count = Math.Max(0, Storage.Read(target, tag));
            int[] recipe = PocketRules.Recipe(target.identifier, count, toolbox);
            int ingredient = Array.IndexOf(PocketRules.Materials, material);
            if (recipe == null || ingredient < 0 || recipe[ingredient] == 0)
                return null;
            string[] progressTags = toolbox ? ToolboxProgressTags : PocketProgressTags;
            int[] progress = Progress(target, progressTags);
            // A saved progress outside the recipe (an edited save, a changed table) is
            // read as the nearest sound value.
            for (int i = 0; i < progress.Length; i++)
                progress[i] = StorageRules.Clamp(progress[i], 0, recipe[i]);
            int[] next = PocketRules.Drop(recipe, progress, material);
            if (next == null)
                return null;
            bool complete = PocketRules.Complete(recipe, next);
            bool first = complete && Storage.Read(target, PocketsTag) == 0 && Storage.Read(target, ToolboxTag) == 0;
            var keys = new string[progressTags.Length + 1 + (first ? 1 : 0)];
            var values = new int[keys.Length];
            keys[0] = tag;
            values[0] = complete ? (toolbox ? 2 : count + 1) : count;
            for (int i = 0; i < next.Length; i++)
            {
                keys[i + 1] = progressTags[i];
                values[i + 1] = complete ? 0 : next[i];
            }
            if (first)
            {
                keys[keys.Length - 1] = LayoutTag;
                values[keys.Length - 1] = PocketRules.NewLayout(Storage.Read(target, LayoutTag), 0, 0);
            }
            return new Plan
            {
                Complete = complete,
                Needed = recipe[ingredient] - progress[ingredient],
                Open = !complete && PocketRules.Drop(recipe, next, material) != null,
                Keys = keys,
                Values = values
            };
        }

        private static int[] Progress(GameItem item, string[] keys) => UpgradeProgress.Read(item, keys);

        internal static void Ensure(GameItem item, int pockets, int toolbox)
        {
            pockets = StorageRules.Clamp(pockets, 0, 4);
            toolbox = StorageRules.Clamp(toolbox, 0, 2);
            string structure = PocketRules.Structure(Storage.Read(item, LayoutTag), toolbox);
            if (structure == "unknown")
            {
                Storage.Fault("unknown backpack slot layout",
                    new InvalidOperationException("Unknown backpack slot layout"));
                return;
            }
            if (pockets == 0 && toolbox == 0)
                return;
            int[] layout = Layout(item);
            int[] before = (int[])layout.Clone();
            if (layout[0] == 0)
            {
                if (!Backpacks.TabsAvailable())
                    throw new InvalidOperationException("Storage tab method differs");
                Backpacks.ExpandTabs(item, 0);
                if (Layout(item)[0] == 0)
                    throw new InvalidOperationException("Backpack did not become a panel row");
            }
            if (structure == "attached")
                EnsureAttached(item, pockets, toolbox, before);
            else
                EnsureLegacy(item, pockets, toolbox, structure, before);
        }

        private static void EnsureAttached(GameItem item, int pockets, int toolbox, int[] before)
        {
            int[] layout;
            if (Layout(item)[1] == 0)
                AddAttachedPanel(item, pockets, toolbox);
            for (int n = Layout(item)[2]; n < pockets; n++)
            {
                AddAttachedSlot(item, n);
                if (Layout(item)[2] <= n)
                    throw new InvalidOperationException("Side bag slots did not grow");
            }
            if (Layout(item)[2] < pockets || (PocketRules.Toolbox(item.identifier) && Layout(item)[4] == 0))
                throw new InvalidOperationException("Attached slots did not grow");
            bool changed = false;
            layout = Layout(item);
            for (int i = 0; i < layout.Length; i++)
                changed |= layout[i] > before[i];
            if (changed)
                Validate(item);
            Storage.Guard("naming reserved toolbox slot", () => UpdateToolbox(item));
        }

        private static void EnsureLegacy(GameItem item, int pockets, int toolbox, string structure, int[] before)
        {
            int[] layout;
            if (Layout(item)[1] == 0)
            {
                // Reserve this position even for toolbox first. Appending pockets
                // after the toolbox would give different saved inventory numbers.
                if (Layout(item)[3] != 0)
                    throw new InvalidOperationException("Backpack panel order differs");
                AddPocketPanel(item);
            }
            for (int n = Layout(item)[2]; n < pockets; n++)
            {
                AddPocketSlot(item, n);
                if (Layout(item)[2] <= n)
                    throw new InvalidOperationException("Pocket slots did not grow");
            }
            if (toolbox > 0 && Layout(item)[4] == 0)
            {
                if (structure == "legacy-narrow")
                    AddToolboxPanelNarrow(item);
                else
                    AddToolboxPanel(item);
            }
            layout = Layout(item);
            if (layout[2] < pockets || layout[4] < Math.Min(1, toolbox))
                throw new InvalidOperationException("Backpack slots did not grow");
            for (int i = 0; i < layout.Length; i++)
                if (layout[i] > before[i])
                {
                    Validate(item);
                    break;
                }
        }

        internal static bool Changed(GameItem item, int[] before)
        {
            try
            {
                int[] after = Layout(item);
                for (int i = 0; i < after.Length; i++)
                    if (after[i] > before[i])
                        return true;
            }
            catch (Exception error)
            {
                Storage.Fault("checking backpack panels after a fault", error);
            }
            return false;
        }

        internal static void Restore(GameItem item) => Ensure(item, Storage.Read(item, PocketsTag), Storage.Read(item,
            ToolboxTag));
    }
}

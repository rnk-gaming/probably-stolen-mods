using System;
using System.Collections.Generic;
using LocalMods;

namespace Backpacks
{
    // Plain values in and out. Track numbers match Backpacks' apply plans.
    internal static class UpgradeViewRules
    {
        internal sealed class Block
        {
            internal int Kind, Step;
            internal string Heading, Next, After, Contents, Note;
            internal bool Button;
            internal readonly Dictionary<string, int> Needs = new Dictionary<string, int>();
        }

        internal static string Help => TextTable.Get(TextKeys.ViewHelp);

        internal static string Name(string id) => BackpackItemNames.Name(id);

        private static string LaterSteps(List<string> steps)
        {
            string text = steps[0];
            for (int i = 1; i < steps.Count; i++)
                text = TextTable.Get(TextKeys.ViewThen, text, steps[i]);
            return text;
        }
        internal static List<Block> Build(string id, Dictionary<string, int> tags, Dictionary<string, int> contents,
            Dictionary<string, bool> switches, int[] current)
        {
            var blocks = new List<Block>();
            if (id == null || !BackpackRules.Bags.TryGetValue(id, out int[] bag))
                return blocks;
            var builder = new Builder(id, bag, tags, contents, switches, current, blocks);
            builder.Dimension(true);
            builder.Dimension(false);
            builder.Compartments();
            builder.Stack();
            builder.Slots(false);
            builder.Slots(true);
            return blocks;
        }

        private sealed class Builder
        {
            private readonly string id;
            private readonly int[] bag, current;
            private readonly Dictionary<string, int> tags, contents;
            private readonly Dictionary<string, bool> switches;
            private readonly List<Block> blocks;
            private readonly bool enabled;

            internal Builder(string id, int[] bag, Dictionary<string, int> tags, Dictionary<string, int> contents,
                Dictionary<string, bool> switches, int[] current, List<Block> blocks)
            {
                this.id = id;
                this.bag = bag;
                this.tags = tags;
                this.contents = contents;
                this.switches = switches;
                this.current = current;
                this.blocks = blocks;
                enabled = On("backpacks_enabled") && On("backpack_view_enabled")
                    && (!OwnPacks.IsOwnPack(id) || On("own_backpacks_enabled"));
            }

            private int Tag(string key) => tags != null && tags.TryGetValue(key, out int value) ? Math.Max(0,
                value) : 0;
            private bool On(string key) => switches == null || !switches.TryGetValue(key, out bool value) || value;


            private void Add(int kind, int step, string heading, string key, string[] materials, int[] recipe,
                int[] paid, List<string> later, bool donor = false)
            {
                var block = new Block
                {
                    Kind = kind,
                    Step = step,
                    Heading = heading,
                    Next = TextTable.Get(TextKeys.ViewLimit)
                };
                bool active = enabled && On(key);
                if (!active)
                    block.Note = TextTable.Get(TextKeys.ViewDisabled);
                if (recipe != null)
                {
                    var progress = new List<string>();
                    var held = new List<string>();
                    for (int i = 0; i < recipe.Length; i++)
                    {
                        if (recipe[i] <= 0)
                            continue;
                        int p = StorageRules.Clamp(paid[i], 0, recipe[i]);
                        progress.Add(donor ? Name(materials[i]) : TextTable.Get(TextKeys.MaterialProgress,
                            Name(materials[i]), p, recipe[i]));
                        int need = recipe[i] - p;
                        if (need <= 0)
                            continue;
                        block.Needs[materials[i]] = need;
                        int count = contents != null && contents.TryGetValue(materials[i], out int n) ? Math.Max(0,
                            n) : 0;
                        if (count > 0)
                            held.Add(TextTable.Get(TextKeys.MaterialCount, Name(materials[i]), count));
                    }
                    block.Next = TextTable.Get(TextKeys.ViewNext, string.Join(", ", progress));
                    if (donor)
                        block.Note = TextTable.Get(active ? TextKeys.ViewDropBag : TextKeys.ViewDropBagDisabled);
                    else
                    {
                        if (held.Count > 0)
                            block.Contents = TextTable.Get(TextKeys.ViewContents, string.Join(", ", held));
                        block.Button = kind != 2 && active && held.Count > 0;
                        if (kind != 2 && held.Count == 0)
                            block.Note = TextTable.Get(active ? TextKeys.ViewNoMaterial
                                : TextKeys.ViewNoMaterialDisabled);
                    }
                    if (kind == 2 && !donor)
                        block.Note = TextTable.Get(active ? TextKeys.ViewDropKit : TextKeys.ViewDropKitDisabled);
                }
                if (later.Count > 0)
                    block.After = TextTable.Get(TextKeys.ViewAfter, LaterSteps(later));
                blocks.Add(block);
            }


            internal void Dimension(bool row)
            {
                int basis = row ? bag[1] : bag[0], maximum = row ? bag[2] : BackpackRules.Widths[id];
                int extra = Tag(row ? Storage.RowsTag : Storage.ColumnsTag);
                int size = Math.Max(basis + StorageRules.Clamp(extra, 0, StorageRules.Sane - basis),
                    current != null && current.Length >= 2 ? current[row ? 1 : 0] : basis);
                int step = row ? size - basis + 1 : StorageRules.Clamp(extra, 0, StorageRules.Sane) + 1;
                (string Material, int Units) Cost(int n) => row ? ("kotton_fabric", n) : BackpackRules.ColumnCost(id,
                    n);
                var cost = Cost(step);
                var later = new List<string>();
                if (size < maximum)
                    for (int n = step + 1; n <= maximum - basis; n++)
                    {
                        var after = Cost(n);
                        later.Add(n == step + 1 ? TextTable.Get(TextKeys.MaterialUnits, after.Units,
                            Name(after.Material))
                            : after.Material != Cost(n - 1).Material ? TextTable.Get(TextKeys.MaterialCount,
                                Name(after.Material), after.Units) : after.Units.ToString());
                    }
                Add(row ? 1 : 4, size, TextTable.Get(row ? TextKeys.ViewRows : TextKeys.ViewColumns, size,
                    Math.Max(size, maximum)),
                    row ? "backpack_rows_enabled" : "backpack_width_enabled", new[] { cost.Material },
                    size >= maximum ? null : new[] { cost.Units },
                    new[] { StorageRules.Clamp(Tag(row ? Backpacks.RowProgressTag : Backpacks.ColumnProgressTag), 0,
                        Math.Max(0, cost.Units - 1)) }, later);
            }

            internal void Compartments()
            {
                int tabs = Math.Max(Tag(Backpacks.TabsTag), current != null && current.Length > 2 ? current[2] - 1 : 0);
                int maxTabs = BackpackRules.MaxTabs(id);
                if (maxTabs > 0)
                {
                    string next = BackpackRules.NextTab(id, tabs);
                    var later = new List<string>();
                    for (int n = 0; n < maxTabs; n++)
                        if (n > tabs)
                            later.Add(Name(BackpackRules.NextTab(id, n)));
                    Add(2, tabs, TextTable.Get(TextKeys.ViewCompartments, (long)tabs + 1, maxTabs + 1),
                        "backpack_tabs_enabled",
                        new[] { next }, next == null ? null : new[] { 1 }, new[] { 0 }, later,
                            Backpacks.Supported(next));
                }
            }


            private static string Cost(string[] materials, int[] recipe)
            {
                var words = new List<string>();
                for (int i = 0; i < recipe.Length; i++)
                    if (recipe[i] > 0)
                        words.Add(recipe[i] == 1 ? Name(materials[i]) : TextTable.Get(TextKeys.MaterialUnits, recipe[i],
                            Name(materials[i])));
                return string.Join(", ", words);
            }

            internal void Stack()
            {
                int level = StorageRules.Clamp(Tag(Backpacks.StackTag), 0, BackpackRules.StackSteps);
                bool stacking = On("backpack_stacking_enabled");
                if (!BackpackRules.ShowStackSize(level, stacking))
                    return;
                var stackLater = new List<string>();
                for (int n = level + 1; n < BackpackRules.StackSteps; n++)
                    stackLater.Add(Cost(BackpackRules.Materials, BackpackRules.Ingredients(n)));
                var stackPaid = new int[Backpacks.ProgressTags.Length];
                for (int i = 0; i < stackPaid.Length; i++)
                    stackPaid[i] = Tag(Backpacks.ProgressTags[i]);
                string heading;
                if (stacking)
                {
                    int maximum = Backpacks.FullStackSize;
                    heading = TextTable.Get(TextKeys.ViewStack, BackpackRules.StackSize(level, maximum), maximum);
                }
                else
                    heading = TextTable.Get(TextKeys.StackLimitDisabled);
                Add(3, level, heading, "backpack_stacking_enabled",
                    BackpackRules.Materials, BackpackRules.Ingredients(level), stackPaid, stackLater);
            }


            internal void Slots(bool toolbox)
            {
                int maximum = toolbox ? (PocketRules.Toolbox(id) ? 1 : 0) : PocketRules.Maximum(id);
                if (maximum == 0)
                    return;
                int count = Tag(toolbox ? Pockets.ToolboxTag : Pockets.PocketsTag);
                string[] keys = toolbox ? Pockets.ToolboxProgressTags : Pockets.PocketProgressTags;
                var paid = new int[keys.Length];
                for (int i = 0; i < paid.Length; i++)
                    paid[i] = Tag(keys[i]);
                var later = new List<string>();
                for (int n = 0; n < maximum; n++)
                    if (n > count)
                        later.Add(Cost(PocketRules.Materials, PocketRules.Recipe(id, n, toolbox)));
                Add(toolbox ? 6 : 5, count,
                    toolbox ? TextTable.Get(count > 0 ? TextKeys.ViewToolboxYes : TextKeys.ViewToolboxNo)
                    : TextTable.Get(TextKeys.ViewSideBags, count, maximum),
                    toolbox ? "backpack_toolbox_enabled" : "backpack_pockets_enabled", PocketRules.Materials,
                    PocketRules.Recipe(id, count, toolbox), paid, later);
            }
        }
    }
}

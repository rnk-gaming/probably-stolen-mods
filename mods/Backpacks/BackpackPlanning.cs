using System;
using System.Linq;
using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        private static string[] compactedProgressTags;

        // Completing a recipe clears its ingredient tags and raises its upgrade tag.
        internal static int[] CompactedProgress(GameItem target)
        {
            compactedProgressTags ??= new[]
            {
                Storage.RowsTag, Storage.ColumnsTag, TabsTag, StackTag, Pockets.PocketsTag, Pockets.ToolboxTag,
                RowProgressTag, ColumnProgressTag
            }.Concat(ProgressTags).Concat(Pockets.PocketProgressTags).Concat(Pockets.ToolboxProgressTags).ToArray();
            return UpgradeProgress.Read(target, compactedProgressTags);
        }

        private sealed class Plan
        {
            internal Pockets.Plan Slots;
            internal int Kind, Width, Height, Tabs, Needed;
            internal bool Open;
            internal string[] Keys;
            internal int[] Values;
        }

        private struct UpgradeState
        {
            internal int[] Current, Bag, Progress;
            internal int Rows, Tabs, Level, Columns, NextRow, NextColumn, RowProgress, ColumnProgress;
            internal (string Material, int Units) ColumnCost;
            internal string NextTab;
        }

        private static UpgradeState ReadUpgradeState(string material, GameItem target, int[] current)
        {
            var state = new UpgradeState { Current = current };
            state.Bag = BackpackRules.Bags[target.identifier];
            state.Rows = Storage.Read(target, Storage.RowsTag);
            state.Tabs = Storage.Read(target, TabsTag);
            state.Level = Storage.Read(target, StackTag);
            state.NextRow = BackpackRules.NextRow(target.identifier, state.Rows, current[1]);
            state.Columns = Storage.Read(target, Storage.ColumnsTag);
            state.NextColumn = BackpackRules.NextColumn(target.identifier, state.Columns, current[0]);
            state.ColumnCost = BackpackRules.ColumnCost(target.identifier,
                StorageRules.Clamp(state.Columns, 0, StorageRules.Sane) + 1);
            // Edited saves and changed recipes keep the nearest sound part payment.
            state.RowProgress = StorageRules.Clamp(Storage.Read(target, RowProgressTag), 0,
                Math.Max(0, state.NextRow - state.Bag[1] - 1));
            state.ColumnProgress = StorageRules.Clamp(Storage.Read(target, ColumnProgressTag), 0,
                Math.Max(0, state.ColumnCost.Units - 1));
            state.NextTab = BackpackRules.NextTab(target.identifier, Math.Max(state.Tabs, current[2] - 1));
            state.Progress = BackpackRules.Drop(state.Level, Progress(target), material);
            return state;
        }

        private static Plan Prepare(GameItem source, GameItem target) => PrepareFor(source, target, 0);

        // Zero preserves drop priority; a view payment may only select its own track.
        private static Plan PrepareFor(GameItem source, GameItem target, int selected)
            => PrepareMaterial(source, target, selected, source?.identifier);

        private static Plan PrepareMaterial(GameItem source, GameItem target, int selected, string material)
        {
            if (!BackpacksMod.Running || !Pair(source, target) || Material.Spent(source) || source.unitCount < 1
                || !Switch("backpacks_enabled") || Storage.InCombat()
                || (OwnPacks.IsOwnPack(target.identifier) && !OwnPacks.Enabled())
                || !Storage.Owned(source) || !Storage.Owned(target))
                return null;
            int[] current = Current(target);
            if (current == null)
                return null;
            UpgradeState state = ReadUpgradeState(material, target, current);
            Plan plan = SelectPlan(source, target, selected, state, material);
            if (ChangesWindow(plan) && !ShownContent.CanUpgrade(target))
                return null;
            return plan;
        }

        private static bool ChangesWindow(Plan plan) =>
            plan != null && (plan.Kind == 2 || plan.Slots?.Complete == true);

        private static int ChooseTrack(string material, int selected, UpgradeState state)
        {
            // Full ingredients fall through to later tracks, even in an incomplete recipe.
            bool Selected(int track) => selected == 0 || selected == track;
            return BackpackRules.Choose(
                Selected(1) && Switch("backpack_rows_enabled") && material == "kotton_fabric"
                    && state.NextRow > 0 && state.RowProgress >= 0
                    && state.RowProgress < state.NextRow - state.Bag[1],
                Selected(4) && Switch("backpack_width_enabled") && material == state.ColumnCost.Material
                    && state.NextColumn > 0 && state.ColumnProgress < state.ColumnCost.Units,
                Selected(2) && Switch("backpack_tabs_enabled") && state.NextTab != null
                    && material == state.NextTab,
                Selected(3) && Switch("backpack_stacking_enabled") && state.Progress != null);
        }

        private static Plan SelectPlan(GameItem source, GameItem target, int selected, UpgradeState state,
            string material, bool hypothetical = false)
        {
            int kind = ChooseTrack(material, selected, state);
            Pockets.Plan pockets = null, toolbox = null;
            if (kind == 0)
            {
                pockets = selected == 0 || selected == 5 ? Pockets.PrepareMaterial(material, target, false) : null;
                toolbox = selected == 0 || selected == 6 ? Pockets.PrepareMaterial(material, target, true) : null;
                kind = PocketRules.Choose(kind, pockets != null, toolbox != null);
            }
            if (kind == 0)
                return null;
            var plan = new Plan
            {
                Kind = kind,
                Width = Math.Max(state.Current[0], state.Bag[0]
                    + StorageRules.Clamp(state.Columns, 0, StorageRules.Sane - state.Bag[0])),
                Height = Math.Max(state.Current[1], state.Bag[1]
                    + StorageRules.Clamp(state.Rows, 0, StorageRules.Sane - state.Bag[1]))
            };
            if (kind == 5 || kind == 6)
            {
                plan.Slots = kind == 5 ? pockets : toolbox;
                plan.Needed = plan.Slots.Needed;
                plan.Keys = plan.Slots.Keys;
                plan.Values = plan.Slots.Values;
                plan.Open = plan.Slots.Open;
            }
            else if (kind == 1 || kind == 4)
                PlanDimension(plan, state);
            else if (kind == 2)
            {
                // Kits pay one material unit; a donor bag must be single and empty.
                if (!hypothetical && Supported(source.identifier) && (source.unitCount != 1 || !Storage.Empty(source)))
                    return null;
                if (!TabsAvailable())
                    return null;
                plan.Tabs = Math.Max(state.Tabs, state.Current[2] - 1) + 1;
                plan.Needed = 1;
                plan.Keys = new[] { TabsTag };
                plan.Values = new[] { plan.Tabs };
            }
            else
                PlanStack(plan, material, state);
            return plan;
        }

        private static void PlanDimension(Plan plan, UpgradeState state)
        {
            bool row = plan.Kind == 1;
            int next = row ? state.NextRow : state.NextColumn, basis = row ? state.Bag[1] : state.Bag[0];
            int cost = row ? next - basis : state.ColumnCost.Units;
            int paid = (row ? state.RowProgress : state.ColumnProgress) + 1;
            plan.Needed = cost - paid + 1;
            bool complete = paid == cost;
            if (complete)
            {
                if (row)
                    plan.Height = next;
                else
                    plan.Width = next;
            }
            plan.Keys = new[] { row ? Storage.RowsTag : Storage.ColumnsTag, row ? RowProgressTag : ColumnProgressTag };
            plan.Values = new[] { complete ? next - basis : row ? state.Rows : state.Columns, complete ? 0 : paid };
            plan.Open = !complete;
        }

        private static void PlanStack(Plan plan, string material, UpgradeState state)
        {
            bool complete = BackpackRules.Complete(state.Level, state.Progress);
            int ingredient = Array.IndexOf(BackpackRules.Materials, material);
            plan.Needed = BackpackRules.Ingredients(state.Level)[ingredient] - state.Progress[ingredient] + 1;
            // One-step drops stop at this ingredient; whole stacks may reach the next track.
            plan.Open = !complete && BackpackRules.Drop(state.Level, state.Progress, material) != null;
            plan.Keys = new[] { StackTag, ProgressTags[0], ProgressTags[1], ProgressTags[2] };
            plan.Values = new[] { complete ? state.Level + 1 : state.Level, complete ? 0 : state.Progress[0],
                complete ? 0 : state.Progress[1], complete ? 0 : state.Progress[2] };
        }

        internal static bool CanApply(GameItem source, GameItem target)
        {
            try
            {
                return Prepare(source, target) != null;
            }
            catch (Exception error)
            {
                Storage.Fault("backpack targeting", error);
                return false;
            }
        }

        // Targeting and payment use the same priority and cost table.
        internal static bool CanApplyCompacted(GameItem source, GameItem target) =>
            PrepareMaterial(source, target, 0, CompactedMaterial.Kind(source)) != null;

        internal static int Needed(GameItem source, GameItem target) => Prepare(source, target)?.Needed ?? 0;
        internal static bool Verdict(GameItem source, GameItem target, bool original) => original || CanApply(source,
            target);
    }
}

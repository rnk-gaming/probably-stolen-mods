using System;

using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        private static bool Grew(GameItem item, int[] before)
        {
            try
            {
                int[] after = Current(item);
                return after != null && (after[0] > before[0] || after[1] > before[1] || after[2] > before[2]);
            }
            catch (Exception error)
            {
                Storage.Fault("checking backpack window after a fault", error);
                return false;
            }
        }

        private static void CheckSize(GameItem item, int width, int height)
        {
            int[][] pages = Storage.Sizes(item);
            if (pages == null || pages.Length == 0)
                throw new InvalidOperationException("Missing backpack grids");
            foreach (int[] page in pages)
                if (page == null || page.Length != 2 || page[0] < width || page[1] < height)
                    throw new InvalidOperationException("Backpack grid did not grow");
        }

        // The chosen step may take more of this ingredient, never another step.
        internal static bool StepOpen;

        internal static bool Apply(GameItem source, GameItem target) => ApplyFor(source, target, 0);

        internal static bool Dropped(GameItem source, GameItem target)
        {
            bool previous = StepOpen;
            try
            {
                return Material.Dropped(source, target, Apply, () => StepOpen, true, Switch("stack_steps"), CanApply);
            }
            catch (Exception error)
            {
                Storage.Fault("backpack drop", error);
                return false;
            }
            finally
            {
                StepOpen = previous;
            }
        }

        internal static bool ApplyFor(GameItem source, GameItem target, int selected)
        {
            StepOpen = false;
            try
            {
                Plan plan = PrepareFor(source, target, selected);
                if (plan == null)
                    return false;
                if (plan.Slots != null && plan.Slots.Complete)
                    Pockets.TryMove(target);
                CommitPlan(target, plan);
                // A committed window/progress change counts even if consuming fails.
                if (plan.Kind == 2)
                    try
                    {
                        NamePages(target, plan.Tabs + 1);
                    }
                    catch (Exception error)
                    {
                        Storage.Fault("naming backpack compartments", error);
                    }
                try
                {
                    Consume(source);
                }
                catch (Exception error)
                {
                    Storage.Fault("using up backpack material", error);
                }
                StepOpen = plan.Open;
                ShownContent.Committed(target);
                return true;
            }
            catch (Exception error)
            {
                Storage.FaultWithStack("backpack upgrade", error);
                return false;
            }
        }

        private static void CommitPlan(GameItem target, Plan plan)
        {
            int[] windowBefore = Current(target);
            int[] panelsBefore = plan.Slots != null && plan.Slots.Complete ? Pockets.Layout(target) : null;
            bool windowChanged = false;
            int[] before = new int[plan.Keys.Length];
            for (int i = 0; i < before.Length; i++)
                before[i] = Storage.Read(target, plan.Keys[i]);
            try
            {
                for (int i = 0; i < before.Length; i++)
                    Storage.Write(target, plan.Keys[i], plan.Values[i]);
                if (plan.Kind == 2)
                {
                    EnsureTabs(target, plan.Tabs);
                    windowChanged = true;
                }
                if (plan.Slots != null && plan.Slots.Complete)
                {
                    Pockets.Restore(target);
                    windowChanged = true;
                }
                if (plan.Kind != 3 && plan.Slots == null)
                {
                    Storage.Resize(target, plan.Width, plan.Height);
                    CheckSize(target, plan.Width, plan.Height);
                }
            }
            catch (Exception error)
            {
                // Validation may throw after AddTabs/SetShape has already grown
                // the window. Keep the saved capacity and count that drop.
                if (windowChanged || (panelsBefore != null ? Pockets.Changed(target,
                    panelsBefore) : plan.Slots == null && plan.Kind != 3 && Grew(target, windowBefore)))
                {
                    BackpackWindowLayout.Track(target.contentWindow?.child as MachineryPanelRow);
                    Storage.FaultWithStack("validating a grown backpack window", error);
                }
                else
                {
                    RestoreTags(target, plan.Keys, before);
                    throw;
                }
            }
        }

        private static void RestoreTags(GameItem target, string[] keys, int[] before)
        {
            for (int i = 0; i < before.Length; i++)
                try
                {
                    Storage.Write(target, keys[i], before[i]);
                }
                catch (Exception rollbackError)
                {
                    Storage.Fault("putting backpack tags back", rollbackError);
                }
            // A page that exists must be in the tag, or it would not be put
            // back on the next load.
            try
            {
                int[] now = Current(target);
                if (now != null && now[2] - 1 > Storage.Read(target, TabsTag))
                    Storage.Write(target, TabsTag, now[2] - 1);
            }
            catch (Exception tagError)
            {
                Storage.Fault("recording the pages of a backpack", tagError);
            }
        }
    }
}

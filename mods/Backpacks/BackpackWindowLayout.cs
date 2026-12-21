using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace Backpacks
{
    [HarmonyPatch]
    internal static class BackpackWindowLayout
    {
        private sealed class RowState
        {
            internal int? ValidatingFrame;
        }

        private static readonly ConditionalWeakTable<MachineryPanelRow, RowState> backpacks = new();
        private static MethodInfo target;
        internal static bool resetFaultReported;
        private static readonly Action<string, Exception> writeStack = WriteStack;
        internal static Func<int> FrameNumber = () => Time.frameCount;
        internal static Action<MachineryPanel, int, int> ResizePanel = (panel, width, height) =>
            panel.ResizePixels(width, height);
        internal static Action<MachineryTabs, int, int> ResizeTabs = (tabs, width, height) =>
            tabs.ResizePixels(width, height);
        internal static Action<PixelElement, int, int> TryResize = (element, width, height) =>
            MachineryContainerUtils.TryResize(element, width, height);

        internal static void Track(MachineryPanelRow row)
        {
            if (row is not null)
                backpacks.GetValue(row, _ => new RowState());
        }

        internal static bool Prepare()
        {
            try
            {
                target = GameShape.WindowLayoutTarget();
                if (target != null)
                    return true;
                throw new InvalidOperationException("Game layout method or panel shape differs. "
                    + "Backpack shrinking is disabled.");
            }
            catch (Exception error)
            {
                target = null;
                Storage.Fault("backpack window layout shape", error);
                return false;
            }
        }

        internal static MethodBase TargetMethod() => target;

        internal static void Prefix(MachineryPanelRow __instance, out object __state)
        {
            __state = null;
            if (!BackpacksMod.Running || __instance is null
                || !backpacks.TryGetValue(__instance, out RowState state))
                return;
            try
            {
                // The game's layout can validate the row again through its parent.
                // If the original throws, the postfix is skipped and the stamp expires next frame.
                int frame = FrameNumber();
                if (state.ValidatingFrame == frame)
                    return;
                state.ValidatingFrame = frame;
                __state = state;
                ResetSizes(__instance);
            }
            catch (Exception error)
            {
                ReportWithStack(error);
            }
        }

        private static void ReportWithStack(Exception error)
        {
            // The reset runs game code, so the log also gets the whole error with its stack, once.
            Storage.Fault("resetting backpack window sizes", error);
            FaultGuard.Report(ref resetFaultReported, "resetting backpack window sizes", writeStack, error);
        }

        private static void WriteStack(string where, Exception error) =>
            Storage.Log?.Invoke(Storage.Prefix + " the whole error in " + where + ": " + error);

        internal static void Postfix(object __state)
        {
            if (__state is RowState state)
                state.ValidatingFrame = null;
        }

        private static void ResetSizes(MachineryPanelRow row)
        {
            // Panels measure their content before passing on a resize.
            IReadOnlyList<MachineryPanel> panels = row.Panels;
            for (int i = 0; i < panels.Count; i++)
            {
                PixelElement content = panels[i]?.content;
                if (content is MachineryTabs tabs)
                    ResetTabs(tabs);
                else if (content is not null)
                    TryResize(content, 0, 0);
            }
            for (int i = 0; i < panels.Count; i++)
            {
                MachineryPanel panel = panels[i];
                if (panel is not null)
                    ResizePanel(panel, 0, 0);
            }
        }

        private static void ResetTabs(MachineryTabs tabs)
        {
            // Pages retain the height the strip last gave them and report it back when it measures them.
            for (int i = 0; i < tabs.count; i++)
            {
                PixelElement page = tabs.GetPage(i);
                if (page is not null)
                    TryResize(page, 0, 0);
            }
            ResizeTabs(tabs, 0, 0);
        }
    }
}

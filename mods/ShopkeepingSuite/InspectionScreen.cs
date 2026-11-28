using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class InspectionState
    {
        internal object Manager, Item;
        internal bool PanelActive, CheckActive;
    }

    internal static class InspectionScreen
    {
        // The controller calls no engine method; every native boundary is replaceable.
        internal static Func<InspectionState> Read = InspectionVisual.Read;
        internal static Func<object, List<string>> ReadIssues = InspectionVisual.ReadIssues;
        internal static Action<object, string, bool> Draw = InspectionVisual.Draw;
        internal static Action Hide = InspectionVisual.Hide;
        internal static Action Clear = InspectionVisual.Clear;
        internal static object Item;
        internal static List<string> Issues;
        private static object manager, cachedItem;
        private static string line;
        private static bool visual, failed;
        internal static void Tick()
        {
            try
            {
                if (failed)
                    return;
                if (!Settings.On("enabled") || !Settings.On("counterfeit_check") || !SuiteRuntime.HasRun())
                {
                    Reset();
                    return;
                }

                InspectionState state = Read();
                if (state?.Manager == null)
                {
                    Reset();
                    return;
                }

                if (!ReferenceEquals(manager, state.Manager))
                {
                    Reset();
                    manager = state.Manager;
                }

                if (!state.PanelActive || state.Item == null)
                {
                    Item = cachedItem = null;
                    Issues = null;
                    line = null;
                    if (visual)
                        Hide();
                    return;
                }

                ReadItem(state);
                // A null list means another item kind; an empty list means no faults.
                Item = Issues == null ? null : state.Item;
                if (!Rules.CounterfeitVisible(true, true, state.PanelActive, state.Item != null, Issues,
                    state.CheckActive))
                {
                    if (visual)
                        Hide();
                    return;
                }

                visual = true; // Clear owns a partial creation too if Draw throws.
                Draw(manager, line, Issues.Count > 0);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        internal static void SettingsChanged()
        {
            try
            {
                if (!Settings.On("enabled") || !Settings.On("counterfeit_check"))
                {
                    Counterfeit.Reset();
                    Reset();
                }
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        internal static void Reset()
        {
            Item = cachedItem = manager = null;
            Issues = null;
            line = null;
            try
            {
                if (visual)
                {
                    visual = false;
                    Clear();
                }
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        private static void Fail(Exception error)
        {
            failed = true;
            Item = cachedItem = manager = null;
            Issues = null;
            line = null;
            try
            {
                Clear();
            }
            catch (Exception)
            {
            }

            visual = false;
            SuiteMod.Fault("magnifier answer", error);
        }

        private static void ReadItem(InspectionState state)
        {
            if (!ReferenceEquals(cachedItem, state.Item))
            {
                cachedItem = state.Item;
                Issues = ReadIssues(state.Item);
                line = Rules.CounterfeitLine(Issues);
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    // The controller has no engine calls. Tests replace all four visual boundaries.
    internal static class TabletScreen
    {
        internal static readonly TabletQueue Pages = new TabletQueue();
        internal static Func<bool> Find = TabletVisual.Find;
        internal static Func<bool> Alive = TabletVisual.Alive;
        internal static Func<string, bool> Draw = TabletVisual.Draw;
        internal static Action Clear = TabletVisual.Clear;
        internal static Func<string, double> Measure = text => text.Length;
        private static bool bound, failed, visualTouched;
        private static float nextFind = float.NegativeInfinity;
        private static float missingSince = float.NaN;
        private static int attempts;
        private static bool abandoned;
        private static void RestartSearch()
        {
            nextFind = float.NegativeInfinity;
            missingSince = float.NaN;
            attempts = 0;
            abandoned = false;
        }

        internal static void Enqueue(string id, string faction, double amount, IEnumerable<string> crossed)
        {
            try
            {
                if (failed || !Settings.On("enabled") || !Settings.On("tablet_feed"))
                    return;
                if (!Pages.HasPages || abandoned)
                    RestartSearch();
                if (!bound && float.IsNaN(missingSince))
                    missingSince = SuiteRuntime.Clock();
                // Conservative character widths; TMP additionally shrinks every page to the actual screen.
                foreach (TabletPage page in TabletRules.Pages(id, faction, amount, crossed, Measure, 18))
                    Pages.Add(page);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        internal static void Tick()
        {
            try
            {
                if (failed)
                    return;
                if (!Settings.On("enabled") || !Settings.On("tablet_feed") || !SuiteRuntime.HasRun())
                {
                    Reset();
                    return;
                }

                float now = SuiteRuntime.Clock();
                if (abandoned)
                    return;
                object item = Settings.On("counterfeit_check") ? InspectionScreen.Item : null;
                if (!ReferenceEquals(Pages.HeldItem, item))
                    Pages.Hold(item, item == null ? null : TabletRules.InspectionPages(InspectionScreen.Issues,
                    Measure, 18), now);
                if (!Pages.HasPages)
                {
                    Release();
                    return;
                }

                if (bound && !Alive())
                {
                    Reset();
                    return;
                }

                if (!FindScreen(now))
                    return;
                TabletPage page = Pages.Step(now);
                if (page == null)
                {
                    Release();
                    return;
                }

                Pages.Shown(now, Draw(page.Text));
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
                if (!Settings.On("enabled") || !Settings.On("tablet_feed"))
                    Reset();
                else if (!Settings.On("counterfeit_check") && Pages.HeldItem != null)
                    Pages.Hold(null, null, SuiteRuntime.Clock());
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        internal static void Reset()
        {
            Pages.Reset();
            RestartSearch();
            try
            {
                Release();
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        private static void Release()
        {
            if (!bound && !visualTouched)
                return;
            bound = visualTouched = false;
            Clear();
        }

        private static void Fail(Exception error)
        {
            failed = true;
            Pages.Reset();
            // Clear even a partially built visual; its method owns every allocation from creation.
            try
            {
                Clear();
            }
            catch (Exception)
            {
            }

            bound = visualTouched = false;
            SuiteMod.Fault("tablet screen", error);
        }

        private static bool FindScreen(float now)
        {
            if (!bound)
            {
                Pages.Shown(now, false);
                if (float.IsNaN(missingSince))
                    missingSince = now;
                if (now - missingSince > 60)
                {
                    Pages.Reset();
                    Release();
                    abandoned = true;
                    return false;
                }

                if (now < nextFind)
                    return false;
                visualTouched = true;
                bound = Find();
                if (!bound)
                {
                    attempts++;
                    nextFind = now + (attempts < 5 ? 1 : 10);
                    return false;
                }

                RestartSearch();
            }

            return true;
        }
    }
}

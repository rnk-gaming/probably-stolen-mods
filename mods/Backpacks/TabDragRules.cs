using System;

namespace Backpacks
{
    internal static class TabDragRules
    {
        internal static bool ClearSingle(bool cancelled, bool enabled, bool hasItem, bool tab) => !cancelled
            && enabled && !hasItem && tab;
        internal static bool MoveItem(Func<bool> alive, Func<bool> parent, Func<bool> removable,
            Func<bool> units, Func<bool> insert, Func<bool> same) =>
            alive() && parent() && removable() && units() && insert() && !same();
        internal static bool RunGroup(Func<object[]> snapshot, Func<object, bool> eligible,
            Action<object> move, Action close, Action<Exception> report)
        {
            bool handled = false;
            try
            {
                foreach (object item in snapshot())
                {
                    if (!eligible(item))
                        continue;
                    // The call can mutate an item and then throw. Never replay it.
                    handled = true;
                    move(item);
                }
            }
            catch (Exception error)
            {
                Report(report, error);
            }
            finally
            {
                if (handled)
                    try
                    {
                        close();
                    }
                    catch (Exception error)
                    {
                        Report(report, error);
                    }
            }
            return !handled;
        }
        internal static void Report(Action<Exception> report, Exception error)
        {
            try
            {
                report(error);
            }
            catch
            { /* Logging cannot escape into a game drag. */
            }
        }
    }
}

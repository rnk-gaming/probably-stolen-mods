using System;
using System.Globalization;
using LocalMods;

namespace Stacking
{
    internal static class EconomyStackingNote
    {
        // Session news must not use the shared per-save/day delivery record.
        // These flags survive disabling the mod and Bridge.Reset in the same process.
        private static bool active, announced, pending, attempted;

        internal static void Enable()
        {
            try
            {
                active = true;
                ModHook.OnShutterOpenedLate -= Opened;
                ModHook.OnShutterOpenedLate += Opened;
            }
            catch (Exception error) { Bridge.Fault("subscribing the stacking note", error); }
        }

        internal static void Disable()
        {
            active = false;
            try
            { ModHook.OnShutterOpenedLate -= Opened; }
            catch (Exception error) { Bridge.Fault("unsubscribing the stacking note", error); }
        }

        internal static void Observe()
        {
            if (!announced)
            {
                announced = true;
                string body;
                try
                { body = Body(); }
                catch (Exception error)
                {
                    // Faulty text must not be rebuilt on every switch question or at the counter.
                    attempted = true;
                    pending = false;
                    try
                    {
                        Bridge.Report("economy stacking enabled", "Station Economy's own item stacking switch "
                            + "is switched off; Off the Books: Stacking keeps stacking on.");
                    }
                    finally { Bridge.Fault("preparing the stacking note", error); }
                    return;
                }
                Bridge.Report("economy stacking enabled", body);
            }
            pending = !attempted;
        }

        internal static void Cancel() { pending = false; }

        internal static string Title() => Notes.Word(TextKeys.EconomyStackingNoteTitle);
        internal static string Body() => string.Format(CultureInfo.InvariantCulture,
            Notes.Word(TextKeys.EconomyStackingNoteBody), Notes.Word(TextKeys.OptionEconomyStacking));

        private static void Opened()
        {
            try
            {
                if (!active || !pending || attempted || !EconomySwitchGuard.Installed || !Bridge.Active
                    || Runtime.Mode != StackMode.Economy || !Bridge.Switch("enabled")
                    || !Bridge.Switch("economy_stacking") || !Notes.CounterReady())
                    return;
                // Refresh the original switch through our getter postfix: a player
                // may have turned Economy's own switch on while this page waited.
                if (!Bridge.EconomyOn() || !pending)
                    return;
                // Consume before placement: a failed or re-entrant delivery cannot repeat a page.
                attempted = true;
                if (!NoteBuilder.Deliver(Title(), Body(),
                    Notes.Word(NoteTextKeys.NoteSignature)))
                    throw new InvalidOperationException("The counter refused the stacking note.");
            }
            catch (Exception error)
            {
                attempted = true;
                Bridge.Fault("delivering the stacking note", error);
            }
        }
    }
}

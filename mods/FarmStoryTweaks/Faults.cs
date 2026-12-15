using System;
using System.Collections.Generic;
using LocalMods;

namespace FarmStoryTweaks
{
    internal static class Faults
    {
        internal static Action<string> Log = message => UnityEngine.Debug.LogWarning(message);
        private static readonly HashSet<string> reported = new HashSet<string>();

        private static readonly Action<string, Exception> write = (where, error) => Write(where, error, false);
        private static readonly Action<string, Exception> writeWithStack = (where, error) => Write(where, error, true);
        private static readonly Action<string, Exception> fault = Report;

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);

        internal static void Report(string where, Exception error) => FaultGuard.Report(reported, where, write, error);

        internal static void ReportWithStack(string where, Exception error) =>
            FaultGuard.Report(reported, where, writeWithStack, error);

        private static void Write(string where, Exception error, bool includeStack)
        {
            try
            {
                string text;
                try
                {
                    text = includeStack ? error.ToString() : error.GetType().Name + ": " + error.Message;
                }
                catch
                {
                    text = "an error that cannot be shown";
                }
                string message = "[Farm Story Tweaks] a fault in " + where + ". " + text;
                Log(includeStack ? message : message.Replace('\r', ' ').Replace('\n', ' '));
            }
            catch
            {
                // Reporting a patch fault must not throw into the game, even if its logger fails.
            }
        }
    }
}

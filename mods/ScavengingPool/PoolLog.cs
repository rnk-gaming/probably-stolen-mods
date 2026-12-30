using System;
using System.Collections.Generic;
using UnityEngine;
using LocalMods;

namespace ScavengingPool
{
    internal static partial class Pool
    {
        internal static Action<string> Log = message => Debug.LogWarning(message);
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Action<string, Exception> fault = Fault;

        internal static void Report(string key, string message)
        {
            ReportNotes.Refused(message);
            FaultGuard.Report(reported, key, message, Log, "[Scavenging Pool] ");
        }

        internal static void Fault(string where, Exception error)
        {
            string key = "fault " + where;
            FaultGuard.Count(key, error);
            string text;
            try
            {
                text = error.GetType().Name + ": " + error.Message;
            }
            catch
            {
                text = "an error that cannot be shown";
            }
            FaultGuard.Report(reported, key, "a fault in " + where + "; the game's own rule is used there. " + text,
                Log, "[Scavenging Pool] ");
        }

        // Callers cache callbacks; the guard adds no closure to repeated game callbacks.
        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);
    }
}

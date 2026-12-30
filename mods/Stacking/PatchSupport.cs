using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Keep this mod's prefix and patch-removal policy at its call sites.
    internal static class PatchSupport
    {
        internal static bool MethodFits(MethodInfo method, Type result, bool isStatic, bool requirePublic,
            params Type[] arguments) => MemberShape.Method(method, result, isStatic, requirePublic, arguments);

        internal static void Report(HashSet<string> reported, string key, string message, Action<string> log,
            string prefix = "[Stacking] ") => FaultGuard.Report(reported, key, message, log, prefix);

        internal static void Reject(HashSet<string> reported, string key, string message, Action<string> log)
        {
            ReportNotes.Refused(message);
            Report(reported, key, message, log);
        }

        internal static void Remove(Harmony harmony, MethodInfo target, MethodInfo patch,
            string where, Action<string, Exception> fault)
        {
            try
            {
                if (harmony != null && target != null && patch != null)
                    harmony.Unpatch(target, patch);
            }
            catch (Exception error)
            {
                fault(where, error);
            }
        }
    }
}

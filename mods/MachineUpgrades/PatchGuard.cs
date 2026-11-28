using System;
using LocalMods;

namespace MachineUpgrades
{
    // Pass game objects as arguments so hot patches do not allocate captured actions.
    // Shared Storage.Fault still owns the report-once set and gameplay fault counter.
    internal static class PatchGuard
    {
        private static readonly Action<string, Exception> fault = Storage.Fault;

        internal static void Run<T>(string where, T value, Action<T> action) =>
            FaultGuard.Run(where, value, action, fault);

        internal static void Run<TFirst, TSecond>(string where, TFirst first, TSecond second,
            Action<TFirst, TSecond> action) => FaultGuard.Run(where, first, second, action, fault);
    }
}

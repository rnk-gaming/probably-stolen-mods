using System;
using System.Collections.Generic;

namespace Stacking
{
    internal static class StackRefusals
    {
        private const int Limit = 200;
        private static readonly HashSet<(int, int)> reportedPairs = new HashSet<(int, int)>();
        private static readonly Queue<(int, int)> quietPairs = new Queue<(int, int)>();
        private static readonly HashSet<(string Identifier, string Difference)> reportedLines =
            new HashSet<(string, string)>();
        private static readonly HashSet<string> reportedNoRoom = new HashSet<string>();
        private static bool limitReported;

        internal static void Reset()
        {
            lock (reportedPairs)
            {
                reportedPairs.Clear();
                quietPairs.Clear();
                reportedLines.Clear();
                reportedNoRoom.Clear();
                limitReported = false;
            }
        }

        internal static void NoRoom(GameItem item)
        {
            lock (reportedPairs)
                if (!reportedNoRoom.Contains(item.identifier))
                    PatchSupport.Report(reportedNoRoom, item.identifier, StackRefusalDetail.Escape(item.identifier)
                        + ": split the stack or make room for the unused items first.", Bridge.Log);
        }

        internal static void Full(GameItem item)
        {
            const string reason = "the stack is full";
            lock (reportedPairs)
                if (!limitReported)
                    Report(item.identifier, (reason, reason));
        }

        internal static void Observe(GameItem a, GameItem b)
        {
            try
            {
                if (!Bridge.Active || string.IsNullOrEmpty(a?.identifier) || a.identifier != b?.identifier
                    || a.uniqueId == b.uniqueId || Runtime.Mode is StackMode.Pending or StackMode.Blocked)
                    return;

                var pair = (Math.Min(a.uniqueId, b.uniqueId), Math.Max(a.uniqueId, b.uniqueId));
                lock (reportedPairs)
                {
                    if (limitReported || reportedPairs.Contains(pair) || !Bridge.Switch("enabled")
                        || Skip(a, b))
                        return;

                    // Reserve the pair before reading its details so a failed read is not retried on every drag frame.
                    reportedPairs.Add(pair);
                    bool wroteLine = false;
                    try
                    { wroteLine = Report(a.identifier, StackRefusalDetail.Describe(a, b)); }
                    finally
                    {
                        if (!wroteLine)
                        {
                            quietPairs.Enqueue(pair);
                            if (quietPairs.Count > Limit)
                                reportedPairs.Remove(quietPairs.Dequeue());
                        }
                    }
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("reporting a stack refusal", error);
            }
        }

        private static bool Report(string id, (string Text, string Key) reason)
        {
            if (!reportedLines.Add((id, reason.Key)))
                return false;
            if (reportedLines.Count <= Limit)
            {
                string identifier = StackRefusalDetail.Escape(id);
                Bridge.Log($"[Stacking] {identifier} does not stack with {identifier}: " + reason.Text);
            }
            else
            {
                limitReported = true;
                Bridge.Log("[Stacking] No more stack refusals will be logged this session.");
            }
            return true;
        }

        private static bool Skip(GameItem a, GameItem b)
        {
            if (PackedMaterials.Changing(a) || PackedMaterials.Changing(b))
                return true;
            if (Runtime.Own)
                return EngineRules.Changing(a) || EngineRules.Changing(b)
                    || !WeaponStacks.IsWeapon(a) && EngineRules.RefusesKind(a)
                    || !WeaponStacks.IsWeapon(b) && EngineRules.RefusesKind(b)
                    || !PackedMaterials.CanStack(a) || !PackedMaterials.CanStack(b);
            if (Bridge.EconomyOn?.Invoke() == false || Bridge.EconomyChanging(a, b) || Bridge.EconomySkipsPair(a, b))
                return true;
            return StackRefusalDetail.RuleReason(a, b) == null
                && (Bridge.EconomyRefusesKind(a) || Bridge.EconomyRefusesKind(b));
        }
    }
}

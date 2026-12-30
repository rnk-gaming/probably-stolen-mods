using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;

namespace LocalMods
{
    // Linked into each provider. Only the delegate crosses the assembly boundary.
    internal static partial class ReportNotes
    {
        private const int Limit = 20000;
        private const int ReasonLimit = 100;
        private static readonly object gate = new object();
        private static readonly Refusals refusals = new Refusals();
        private static readonly Dictionary<string, Failure> faults = new Dictionary<string, Failure>();
        private static readonly Dictionary<string, long> drops = new Dictionary<string, long>();
        private static long otherDrops, otherFaults;

        internal static void Register(ModManifest manifest, Func<IEnumerable<string>> unavailable = null,
            Action<Action<string, int>> records = null)
        {
            try
            {
                if (string.IsNullOrEmpty(manifest?.ID))
                    return;
                string id = manifest.ID, version = manifest.ModVersion;
                Expose(id, () => Read(id, version, unavailable, records));
            }
            catch (Exception)
            {
                // An optional service must never prevent the mod from starting.
            }
        }

        // Resolve the optional game method only after entering Register's guard.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Expose(string id, Func<string> read) => ModHelper.Expose(id, "report-notes", read);

        private sealed class Refusals
        {
            internal readonly HashSet<string> Reasons = new HashSet<string>();
            internal long Other;

            internal void Add(string reason)
            {
                if (string.IsNullOrEmpty(reason))
                    return;
                reason = Cut(reason, 512);
                if (Reasons.Count < ReasonLimit)
                    Reasons.Add(reason);
                else if (!Reasons.Contains(reason))
                    Other++;
            }
        }

        internal static void Refused(string reason)
        {
            try
            {
                lock (gate)
                    refusals.Add(reason);
            }
            catch (Exception) { }
        }

        // Keep the existing exception and log wording when the shape check already gives a reason.
        internal static InvalidOperationException Mismatch(string reason)
        {
            Refused(reason);
            return new InvalidOperationException(reason);
        }

        internal static bool Fits(bool matches, string reason)
        {
            if (!matches)
                Refused(reason);
            return matches;
        }

        internal static void Drop(string reason)
        {
            try
            {
                reason = Cut(reason, 512);
                lock (gate)
                {
                    if (drops.TryGetValue(reason, out long count))
                        drops[reason] = count + 1;
                    else if (drops.Count < ReasonLimit)
                        drops.Add(reason, 1);
                    else
                        otherDrops++;
                }
            }
            catch (Exception) { }
        }

        private sealed class Failure
        {
            internal long Count = 1;
            internal string Label, Type, Stack;
        }

        internal static void Fault(string key, Exception error, bool byType = false)
        {
            try
            {
                string label = Cut(key, 512);
                key = byType ? label + ":" + error.GetType().Name : label;
                lock (gate)
                {
                    if (faults.TryGetValue(key, out var first))
                    {
                        first.Count++;
                        return;
                    }
                    if (faults.Count == 50)
                    {
                        otherFaults++;
                        return;
                    }
                    first = new Failure { Label = label, Type = error.GetType().Name };
                    faults.Add(key, first);
                    first.Stack = Cut(error.StackTrace, 4000);
                }
            }
            catch (Exception) { }
        }

        private static string Cut(string value, int limit) =>
            value != null && value.Length > limit ? value.Substring(0, limit) : value;

        private static string Read(string id, string version, Func<IEnumerable<string>> unavailable,
            Action<Action<string, int>> records)
        {
            try
            {
                var text = new StringBuilder();
                void Line(string line) => Append(text, line);
                void Collect(string part, Action read)
                {
                    int start = text.Length;
                    try
                    { read(); }
                    catch (Exception)
                    {
                        text.Length = start;
                        Line(part + " could not be read.");
                    }
                }

                Line(id + " " + version);
                Refusals live = null;
                if (unavailable != null)
                    Collect("Unavailable patches", () => live = LiveRefusals(unavailable()));
                Failure[] failures = Summaries(live ?? new Refusals(), Line);
                // The game's data accessors create a store or dictionary when one is absent.
                Collect("Saved records", () =>
                {
                    if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null
                        || PlayerStore.Instance.modData == null)
                        return;
                    void Add(string kind, int count)
                    {
                        if (count > 0)
                            Line($"Saved {kind} ({count})");
                    }
                    Collect("Counter notes", () => CountNotes(id, Add));
                    if (records != null)
                        Collect("Saved records", () => records(Add));
                });
                Collect("Applied patches", () =>
                {
                    foreach (string method in Patched(id))
                        Line("Patched " + method);
                });
                foreach (var first in failures)
                    if (!string.IsNullOrEmpty(first.Stack))
                    {
                        Line($"Stack {first.Label} {first.Type}");
                        Line(first.Stack);
                    }
                return Finish(text);
            }
            catch (Exception)
            {
                return "Report notes could not be made.";
            }
        }

        // Publish the list only if the entire enumeration succeeds.
        private static Refusals LiveRefusals(IEnumerable<string> reasons)
        {
            var live = new Refusals();
            foreach (string reason in reasons)
                live.Add(reason);
            return live;
        }

        // Take the stack references with their summaries. Never run a mod callback under the lock.
        private static Failure[] Summaries(Refusals live, Action<string> line)
        {
            lock (gate)
            {
                foreach (string reason in refusals.Reasons)
                    live.Add(reason);
                foreach (string reason in live.Reasons)
                    line("Refused " + reason);
                long other = live.Other + refusals.Other;
                if (other != 0)
                    line($"Other refusals ({other})");
                foreach (var first in faults.Values)
                    line($"Fault {first.Label} ({first.Count}) {first.Type}");
                if (otherFaults != 0)
                    line($"Other faults ({otherFaults})");
                foreach (var pair in drops)
                    line($"Drop refused {pair.Key} ({pair.Value})");
                if (otherDrops != 0)
                    line($"Drop refused other reasons ({otherDrops})");
                return faults.Values.ToArray();
            }
        }

        static partial void CountNotes(string id, Action<string, int> add);

        internal static void Records(string id, Action<string, int> add, params string[] keys)
        {
            foreach (string key in keys)
                if (!string.IsNullOrEmpty(ModHelper.GetModData(id, key)))
                    add(key, 1);
        }

        private static IEnumerable<string> Patched(string id)
        {
            string owner = "mod." + id, child = owner + ".", direct = id + ".";
            foreach (var method in Harmony.GetAllPatchedMethods())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info != null && info.Owners.Any(name => name == owner
                    || name.StartsWith(child, StringComparison.Ordinal)
                    || name.StartsWith(direct, StringComparison.Ordinal)))
                    yield return method.DeclaringType?.FullName + "." + method.Name;
            }
        }

        private static void Append(StringBuilder text, string line)
        {
            if (text.Length > Limit)
                return;
            foreach (string part in line.Split('\n'))
            {
                string safe = Clean(part);
                text.Append(safe, 0, Math.Min(safe.Length, Limit - text.Length));
                text.Append('\n');
                if (text.Length > Limit)
                    return;
            }
        }

        // One extra newline distinguishes a cut from an exact fit.
        private static string Finish(StringBuilder text)
        {
            if (text.Length > Limit)
            {
                const string marker = "\n[cut]\n";
                text.Length = Limit - marker.Length;
                if (char.IsHighSurrogate(text[text.Length - 1]))
                    text.Length--;
                text.Append(marker);
            }
            return text.ToString();
        }

        // Debug runtimes can add source paths to frames. Never read the account or the machine name.
        private static string Clean(string line)
        {
            int source = line.IndexOf(" in ", StringComparison.Ordinal);
            if (source > 0 && (line.Contains('\\') || line.Contains('/')))
                line = line.Substring(0, source);
            int digits = 0;
            foreach (char c in line)
            {
                digits = char.IsDigit(c) ? digits + 1 : 0;
                if (digits >= 17 || c == '\\' || c == '/')
                    return "[omitted]";
            }
            return line;
        }
    }
}

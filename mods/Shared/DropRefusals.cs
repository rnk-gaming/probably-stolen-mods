using System;
using System.Collections.Generic;
using System.Globalization;

namespace LocalMods
{
    // Linked into each mod. The bounded store lasts for the process, including across save loads.
    internal static class DropRefusals
    {
        private const int Limit = 100;
        private static readonly HashSet<(string Source, string Target, string Reason)> reported = new();
        private static volatile bool closed;
        private static bool faultReported;
        internal static bool Closed => closed;

        internal static void Report<T>(GameItem source, T target, Func<GameItem, T, string> describe,
            Func<T, string> targetId, string action, string prefix, Action<string> log,
            Action<string, Exception> fault = null)
        {
            bool countingOnly = closed;
            try
            {
                if (string.IsNullOrEmpty(source?.identifier))
                    return;
                lock (reported)
                {
                    string reason = describe(source, target);
                    if (string.IsNullOrEmpty(reason))
                        return;
                    string id = targetId == null ? (target as GameItem)?.identifier : targetId(target);
                    if (string.IsNullOrEmpty(id))
                        return;
                    ReportNotes.Drop(reason);
                    if (closed || !reported.Add((source.identifier, id, reason)))
                        return;
                    if (reported.Count <= Limit)
                        log?.Invoke($"{prefix} {OneLine(source.identifier)} on {OneLine(id)}: "
                            + $"not {action}, because {OneLine(reason)}.");
                    else
                    {
                        closed = true;
                        log?.Invoke(prefix + " No more drop refusals will be logged this session.");
                    }
                }
            }
            catch (Exception error)
            {
                ReportFault(prefix, log, error, fault, countingOnly);
            }
        }

        internal static void ReportFault(string prefix, Action<string> log, Exception error,
            Action<string, Exception> fault, bool countingOnly)
        {
            const string key = "reporting a drop refusal";
            if (countingOnly)
            {
                FaultGuard.Count(key, error);
                return;
            }
            lock (reported)
                FaultGuard.Report(ref faultReported, key, fault ?? ((where, failure) =>
                    log?.Invoke($"{prefix} a fault in {where}; leaving the game's own behaviour. "
                        + $"{failure.GetType().Name}: {failure.Message}")), error);
        }

        internal static string NearMiss(string source, string material, string name) =>
            ContainsMaterial(source, material) ? $"{source} is another item than {name}" : null;

        internal static bool ContainsMaterial(string source, string material)
        {
            if (source == material || string.IsNullOrEmpty(source) || string.IsNullOrEmpty(material))
                return false;
            for (int start = 0; start <= source.Length - material.Length;)
            {
                int index = source.IndexOf(material, start, StringComparison.Ordinal);
                if (index < 0)
                    break;
                int end = index + material.Length;
                if ((index == 0 || source[index - 1] == '_') && (end == source.Length || source[end] == '_'))
                    return true;
                start = index + 1;
            }
            return false;
        }

        internal static string Off(string setting) => $"the setting {setting} is switched off";

        internal static void AddSwitch(List<string> reasons, Func<string, bool> enabled, string key, string title)
        {
            if (!enabled(key))
                reasons.Add(Off(title));
        }

        internal static string ItemName(string id) => id switch
        {
            "common_electronic" => "Electronic Parts (Common)",
            "printer_plastic" => "3D Printing Filament",
            "nuts_metal" => "Metal Screws",
            _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_', ' '))
        };

        internal static string Join(List<string> reasons) => string.Join("; ", reasons);

        private static string OneLine(string text) => text.Replace("\r", "\\r").Replace("\n", "\\n");
    }
}

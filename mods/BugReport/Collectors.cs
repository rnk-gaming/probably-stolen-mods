using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using LocalMods;
using UnityEngine;
using static BugReport.ReportText;

namespace BugReport
{
    // Take the game snapshot on the main thread. Only strings and plain data reach the worker.
    internal sealed class Collectors
    {
        private readonly ReportData data;
        private readonly Part selected;
        private readonly string path;
        private readonly string repeated = Get(TextKeys.Repeated);
        private readonly string cut = Get(TextKeys.Cut);
        private readonly string missingLog = Missing(TextKeys.LogName);
        private readonly string missingPrevious = Missing(TextKeys.PreviousName);

        internal Collectors(Draft draft, bool hasNotes)
        {
            selected = draft.Selected;
            data = new ReportData
            {
                Kind = draft.Request ? "feature-request" : "bug-report",
                Title = Get(draft.Request ? TextKeys.Request : TextKeys.Bug),
                Text = draft.Text,
                GameLine = Get(TextKeys.GameLine),
                MenuLine = Get(TextKeys.MenuLine),
                RowLine = Get(TextKeys.ModLine),
                Workshop = Get(TextKeys.Workshop),
                Local = Get(TextKeys.Local),
                Omitted = Get(TextKeys.Omitted),
                CopyLogCut = Get(TextKeys.CopyLogCut),
                CopyPartCut = Get(TextKeys.CopyPartCut),
                Running = Get(TextKeys.Running),
                Stopped = Get(TextKeys.Stopped),
                Notes = hasNotes && selected.HasFlag(Part.Notes) ? ReadNotes() : null,
                Version = Read(TextKeys.Version, ModHelper.GetGameVersion),
                Build = Read(TextKeys.Build, () => Application.version),
                Day = -1
            };
            Required(TextKeys.Day, () =>
            {
                if (PlayerStore.HasInstance && EmporiumEntry.Instance != null)
                    data.Day = StoreStation.GetDayCounter();
            });
            Required(TextKeys.Mods, () => Mods(data, ModLoader.Mods));
            if (selected.HasFlag(Part.Settings))
                data.Settings = Read(TextKeys.SettingsName,
                    () => Settings(ModLoader.Mods, id => ModConfig.Find(id)?.Entries));
            if ((selected & (Part.Log | Part.PreviousLog)) != 0)
                path = FaultGuard.Run("log path", () => Application.consoleLogPath, null, ReportMod.Fault);
        }

        private void Required(string part, Action collect)
        {
            try
            { collect(); }
            catch (Exception error)
            {
                ReportMod.Fault(part, error);
                data.Mods.Add(new ModRow { Error = Missing(part) });
            }
        }

        private static string Missing(string key) => Get(TextKeys.Missing, Get(key));

        private static string Read(string part, Func<string> collect) =>
            FaultGuard.Run(part, collect, Missing(part), ReportMod.Fault);

        internal static void Mods(ReportData data, IEnumerable<LoadedMod> mods)
        {
            foreach (LoadedMod mod in mods)
            {
                if (mod?.Manifest == null)
                {
                    data.Mods.Add(new ModRow { Error = Missing(TextKeys.Mods) });
                    continue;
                }
                data.Mods.Add(new ModRow
                {
                    Id = mod.Manifest.ID,
                    Name = mod.Manifest.Name,
                    Version = mod.Manifest.ModVersion,
                    Workshop = mod.Source == ModSource.Workshop,
                    Running = mod.IsEnabled,
                    Error = mod.LoadError
                });
            }
        }

        internal static string ReadNotes() => Read(TextKeys.NotesName,
            () => Notes(ModLoader.Mods, id => ModHelper.Lookup<Func<string>>(id, "report-notes")));

        internal static string Notes(IEnumerable<LoadedMod> mods, Func<string, Func<string>> lookup)
        {
            var result = new StringBuilder();
            string missing = Missing(TextKeys.NotesName);
            foreach (LoadedMod mod in mods)
            {
                if (mod?.IsEnabled != true || mod.Manifest == null)
                    continue;
                string id = mod.Manifest.ID;
                string text = FaultGuard.Run("reading notes from " + id, () => lookup(id)?.Invoke(),
                    missing, ReportMod.Fault);
                if (!string.IsNullOrWhiteSpace(text))
                    result.AppendLine(id).AppendLine(text);
            }
            return result.Length > 0 ? result.ToString() : null;
        }

        internal static string Settings(IEnumerable<LoadedMod> mods, Func<string, IReadOnlyList<ConfigEntry>> entries)
        {
            var result = new StringBuilder();
            string format = Get(TextKeys.Setting), changed = Get(TextKeys.Changed), normal = Get(TextKeys.Default);
            foreach (LoadedMod mod in mods)
            {
                if (mod?.IsEnabled != true || mod.Manifest == null)
                    continue;
                string id = mod.Manifest.ID;
                try
                {
                    var config = entries(id);
                    if (config == null || config.Count == 0)
                        continue;
                    result.AppendLine(id);
                    foreach (ConfigEntry entry in config)
                    {
                        string state = Equals(entry.BoxedValue, entry.BoxedDefault) ? normal : changed;
                        result.AppendFormat(CultureInfo.InvariantCulture, format, entry.Key, entry.Serialize(), state)
                            .AppendLine();
                    }
                }
                catch (Exception error)
                {
                    ReportMod.Fault("reading settings", error);
                    result.AppendLine(id).AppendLine(Missing(TextKeys.SettingsName));
                }
            }
            return result.ToString();
        }

        private static string Owners(IEnumerable<Patch> patches) => string.Join(", ", patches.Select(p => p.owner));

        internal IEnumerator CollectPatches() => Patches(data,
            FaultGuard.Run("listing patches", () => Harmony.GetAllPatchedMethods().ToArray(), null, ReportMod.Fault));

        internal static IEnumerator Patches(ReportData target, IEnumerable<MethodBase> methods)
        {
            if (methods == null)
            {
                target.Patches = Missing(TextKeys.PatchesName);
                yield break;
            }
            var result = new StringBuilder();
            // The game's text lookup copies the mod list. Resolve the format once for the whole list.
            string format = Get(TextKeys.Patch);
            int batch = 0;
            foreach (MethodBase method in methods)
            {
                try
                {
                    var info = Harmony.GetPatchInfo(method);
                    if (info != null)
                        result.AppendFormat(CultureInfo.InvariantCulture, format, method.DeclaringType?.FullName
                            + "." + method, Owners(info.Prefixes), Owners(info.Postfixes), Owners(info.Transpilers))
                            .AppendLine();
                }
                catch (Exception error)
                {
                    ReportMod.Fault("reading patches", error);
                    result.AppendLine(Missing(TextKeys.PatchesName));
                }
                if (++batch == 16)
                {
                    batch = 0;
                    yield return null;
                }
            }
            target.Patches = result.ToString();
        }

        internal Report Prepare(Cleaner cleaner)
        {
            using var log = selected.HasFlag(Part.Log) ? Log(path, false, missingLog, repeated) : null;
            using var previous = selected.HasFlag(Part.PreviousLog) ? Log(path, true, missingPrevious, repeated) : null;
            data.Log = log;
            data.PreviousLog = previous;
            return Report.Create(data, cleaner, cut);
        }

        internal static LogSource Log(string path, bool previous, string missing, string repeated)
        {
            FileStream stream = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(path))
                {
                    string file = previous ? Path.Combine(Path.GetDirectoryName(path), "Player-prev.log") : path;
                    stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    return new LogSource(stream, previous, repeated);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException
                || error is ArgumentException || error is NotSupportedException)
            {
                stream?.Dispose();
            }
            return new LogSource(new MemoryStream(Encoding.UTF8.GetBytes(missing)), false, repeated);
        }
    }
}

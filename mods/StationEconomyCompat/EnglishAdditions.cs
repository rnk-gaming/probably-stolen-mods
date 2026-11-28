using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static class EnglishAdditions
    {
        internal const string ModId = "rnk.station-economy-compat", TableName = "station_economy_additions";
        internal const string DataType = "StationEconomy.LocData", LocType = "StationEconomy.Loc";
        internal const string PartsName = "Parts", LoadName = "Load", LoadedName = "loaded", CacheName = "cache";
        internal static bool Active;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.English == null || StationEconomyCompatMod.English.Value;
        internal static Func<IDictionary<string, string>> Rows = ReadRows;
        internal static Func<List<LoadedMod>> Mods = () => ModLoader.Mods;
        internal static Func<FieldInfo> FindParts = () =>
            AccessTools.Field(AccessTools.TypeByName(DataType), PartsName);
        internal static Func<FieldInfo> FindLoaded = () =>
            AccessTools.Field(AccessTools.TypeByName(LocType), LoadedName);
        internal static Func<FieldInfo> FindCache = () => AccessTools.Field(AccessTools.TypeByName(LocType), CacheName);
        internal static Func<MethodInfo> FindLoad = () =>
            AccessTools.Method(AccessTools.TypeByName(LocType), LoadName, Type.EmptyTypes);
        private static bool installed, shapeSaid;
        private static string[] installedParts;
        private static int lastIndex;
        private static string original, addition;
        private static FieldInfo loadedField;
        private static Dictionary<string, string> translatorCache;

        internal static IDictionary<string, string> ReadRows()
        {
            foreach (LoadedMod mod in Mods())
                if (mod?.Manifest?.ID == ModId && mod.Localization != null
                    && mod.Localization.TryGetValue(TableName, out var rows))
                    return rows;
            return null;
        }

        // Metadata only: the offline real-DLL check must not initialise either type.
        internal static bool Fits(FieldInfo parts, MethodInfo load, FieldInfo loaded, FieldInfo cache) =>
            parts != null && parts.IsStatic && parts.FieldType == typeof(string[])
            && load != null && load.IsStatic && !load.ContainsGenericParameters
            && load.ReturnType == typeof(bool) && load.GetParameters().Length == 0
            && loaded != null && loaded.IsStatic && !loaded.IsInitOnly && !loaded.IsLiteral
            && loaded.FieldType == typeof(bool)
            && cache != null && cache.IsStatic && cache.FieldType == typeof(Dictionary<string, string>);

        private static void SayShape() => Bridge.SayShape(ref shapeSaid,
            "[Station Economy Compat] Station Economy's English table has changed shape; it is left as it is.");

        internal static void SettingChanged(bool value) => TryInstall();

        internal static void TryInstall()
        {
            try
            {
                if (!Active || !On())
                {
                    Restore();
                    return;
                }
                if (installed)
                    return;
                IDictionary<string, string> rows = Rows();
                if (rows == null || rows.Count == 0)
                    return;
                string block = EnglishTable.Build(rows, out int count);
                if (count == 0)
                    return;
                FieldInfo parts = FindParts(), loaded = FindLoaded(), cache = FindCache();
                MethodInfo load = FindLoad();
                if (parts == null && load == null && loaded == null && cache == null)
                    return; // Not loaded yet.
                if (!Fits(parts, load, loaded, cache))
                {
                    SayShape();
                    return;
                }
                var values = (string[])parts.GetValue(null);
                var answers = (Dictionary<string, string>)cache.GetValue(null);
                if (values == null || values.Length == 0 || answers == null)
                {
                    SayShape();
                    return;
                }
                bool wasLoaded = (bool)loaded.GetValue(null);
                // Remember everything needed to undo before the first write. Load is never called.
                installedParts = values;
                lastIndex = values.Length - 1;
                original = values[lastIndex];
                addition = original + "\n" + block;
                loadedField = loaded;
                translatorCache = answers;
                installed = true;
                values[lastIndex] = addition;
                if (wasLoaded)
                    Invalidate();
                Bridge.Log("[Station Economy Compat] added " + count + " English lines to Station Economy's table.");
            }
            catch (Exception error)
            {
                Bridge.Guard("restoring the English table", Restore);
                Bridge.Fault("adding English", error);
            }
        }

        private static void Invalidate()
        {
            loadedField.SetValue(null, false);
            translatorCache.Clear();
        }

        private static void Restore()
        {
            if (!installed)
                return;
            // Another writer owns its replacement, even if it has the same text.
            if (ReferenceEquals(installedParts[lastIndex], addition))
                installedParts[lastIndex] = original;
            try
            { Invalidate(); }
            finally
            {
                installed = false;
                installedParts = null;
                loadedField = null;
                translatorCache = null;
                original = null;
                addition = null;
            }
        }

        internal static void Disable()
        {
            Active = false;
            Bridge.Guard("restoring the English table", Restore);
        }
    }
}

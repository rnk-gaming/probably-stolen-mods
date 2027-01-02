using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class EnglishAdditions
    {
        internal const string ModId = "rnk.station-economy-compat", TableName = "station_economy_additions";
        internal const string OverrideTableName = "station_economy_overrides";
        internal const string FarmModId = "agri_expansion", FarmTableName = "farm_story_additions";
        internal const string DataType = "StationEconomy.LocData", LocType = "StationEconomy.Loc";
        internal const string TextName = "Text", LoadName = "Load", LoadedName = "loaded", CacheName = "cache";
        internal static bool Active;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.English == null || StationEconomyCompatMod.English.Value;
        internal static Func<IDictionary<string, string>> Rows = ReadRows;
        internal static Func<IDictionary<string, string>> OverrideRows = () => ReadTable(OverrideTableName);
        internal static Func<IDictionary<string, string>> FarmRows = () => ReadTable(FarmTableName);
        internal static Func<List<LoadedMod>> Mods = () => ModLoader.Mods;
        internal static Func<MethodInfo> FindText = () =>
            AccessTools.Method(AccessTools.TypeByName(DataType), TextName, Type.EmptyTypes);
        internal static Func<FieldInfo> FindLoaded = () =>
            AccessTools.Field(AccessTools.TypeByName(LocType), LoadedName);
        internal static Func<FieldInfo> FindCache = () => AccessTools.Field(AccessTools.TypeByName(LocType), CacheName);
        internal static Func<MethodInfo> FindLoad = () =>
            AccessTools.Method(AccessTools.TypeByName(LocType), LoadName, Type.EmptyTypes);
        private static bool installed, enabled, wired, shapeSaid;
        private static string addition, overrides;
        private static IDictionary<string, string> firstRows;
        private static bool farmAdded;
        private static MethodInfo textMethod, loadMethod;
        private static Func<string> originalText;
        private static FieldInfo loadedField;
        private static Dictionary<string, string> translatorCache;

        internal static IDictionary<string, string> ReadRows() => ReadTable(TableName);

        private static IDictionary<string, string> ReadTable(string name)
        {
            foreach (LoadedMod mod in Mods())
                if (mod?.Manifest?.ID == ModId && mod.Localization != null
                    && mod.Localization.TryGetValue(name, out var rows))
                    return rows;
            return null;
        }

        // Metadata only: the offline real-DLL check must not initialise either type.
        internal static bool Fits(MethodInfo text, MethodInfo load, FieldInfo loaded, FieldInfo cache) =>
            text != null && text.IsStatic && !text.ContainsGenericParameters
            && text.ReturnType == typeof(string) && text.GetParameters().Length == 0
            && load != null && load.IsStatic && !load.ContainsGenericParameters
            && load.ReturnType == typeof(bool) && load.GetParameters().Length == 0
            && loaded != null && loaded.IsStatic && !loaded.IsInitOnly && !loaded.IsLiteral
            && loaded.FieldType == typeof(bool)
            && CacheFits(cache);

        internal static bool CacheFits(FieldInfo cache) =>
            MemberShape.Field(cache, typeof(Dictionary<string, string>), true);

        private static void SayShape() => Bridge.SayShape(ref shapeSaid,
            "[Station Economy Compat] Station Economy's English table has changed shape; it is left as it is.");

        internal static void SettingChanged(bool value)
        {
            Bridge.Guard("restoring the English table", Invalidate);
            TryInstall();
        }

        internal static void TryInstall()
        {
            try
            {
                if (!Active || !On())
                    return;
                if (ResumePatch())
                {
                    AddFarmRows();
                    return;
                }
                IDictionary<string, string> rows = Rows();
                string block = EnglishTable.Build(rows, out int count);
                string priority = EnglishTable.BuildOverrides(OverrideRows(), out int priorityCount);
                if (count + priorityCount == 0)
                    return;
                InstallTable(rows, count == 0 ? null : "\n" + block,
                    priorityCount == 0 ? null : priority + "\n", count + priorityCount);
                if (installed)
                    AddFarmRows();
            }
            catch (Exception error)
            {
                Bridge.Guard("removing the English table patch", RemovePatch);
                Bridge.Fault("adding English", error);
            }
        }

        private static void InstallTable(IDictionary<string, string> rows, string after, string before, int count)
        {
            FieldInfo loaded = FindLoaded(), cache = FindCache();
            MethodInfo text = FindText(), load = FindLoad();
            if (text == null && load == null && loaded == null && cache == null)
                return; // Not loaded yet.
            if (!Fits(text, load, loaded, cache))
            {
                SayShape();
                return;
            }
            var answers = (Dictionary<string, string>)cache.GetValue(null);
            if (answers == null)
            {
                SayShape();
                return;
            }
            // Patch Load, since the small Text method may already have been inlined into it.
            originalText = (Func<string>)text.CreateDelegate(typeof(Func<string>));
            textMethod = text;
            loadMethod = load;
            addition = after;
            overrides = before;
            loadedField = loaded;
            translatorCache = answers;
            firstRows = rows;
            InstallPatch(count);
        }

        private static void AddFarmRows()
        {
            // OnEnable can precede Farm Story; later asset/game hooks retry without repatching Load.
            if (farmAdded)
                return;
            try
            {
                bool present = false;
                foreach (LoadedMod mod in Mods())
                    if (mod?.Manifest?.ID == FarmModId && mod.IsEnabled) // Registered but switched off does not count.
                        present = true;
                if (!present)
                    return;
                IDictionary<string, string> rows = FarmRows();
                if (rows == null || rows.Count == 0)
                    return;
                string block = EnglishTable.BuildAdditional(rows, firstRows, out int count);
                if (count == 0)
                    return;
                string previous = addition;
                addition += block;
                try
                {
                    Invalidate();
                }
                catch
                {
                    addition = previous;
                    throw;
                }
                farmAdded = true;
                Bridge.Log("[Station Economy Compat] Farm Story English: " + count + " lines.");
            }
            catch (Exception error) { Bridge.Fault("adding Farm Story English", error); }
        }

        private static void Invalidate()
        {
            if (loadedField == null || !(bool)loadedField.GetValue(null))
                return;
            loadedField.SetValue(null, false);
            translatorCache.Clear();
        }

        private static bool PatchPresent()
        {
            Patches patches = Harmony.GetPatchInfo(loadMethod);
            if (patches != null)
                foreach (Patch patch in patches.Transpilers)
                    if (patch.owner == Bridge.HarmonyId
                        && patch.PatchMethod == AccessTools.Method(typeof(EnglishAdditions), nameof(Transpiler)))
                        return true;
            return false;
        }

        private static bool ResumePatch()
        {
            if (!installed)
                return false;
            if (!PatchPresent())
            {
                RemovePatch();
                return false;
            }
            if (!enabled)
            {
                Invalidate();
                enabled = true;
            }
            return true;
        }

        private static void InstallPatch(int count)
        {
            wired = false;
            new Harmony(Bridge.HarmonyId).Patch(loadMethod,
                transpiler: new HarmonyMethod(typeof(EnglishAdditions), nameof(Transpiler)));
            if (!wired)
            {
                RemovePatch();
                SayShape();
                return;
            }
            installed = true;
            enabled = true;
            Invalidate();
            Bridge.Log("[Station Economy Compat] added " + count + " English lines to Station Economy's table.");
        }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            wired = false;
            try
            {
                if (textMethod == null || originalText == null)
                    return instructions;
                var code = new List<CodeInstruction>(instructions);
                int index = -1, count = 0;
                for (int i = 0; i < code.Count; i++)
                    if (code[i].Calls(textMethod))
                    {
                        index = i;
                        count++;
                    }
                if (count != 1)
                {
                    if (installed)
                        SayShape();
                    return code;
                }
                code[index] = new CodeInstruction(code[index])
                {
                    opcode = OpCodes.Call,
                    operand = AccessTools.Method(typeof(EnglishAdditions), nameof(Text))
                };
                wired = true;
                return code;
            }
            catch (Exception error)
            {
                Bridge.Fault("patching the English table", error);
                return instructions;
            }
        }

        internal static string Text()
        {
            // The other mod's own exception must propagate with its identity and stack intact.
            string original = originalText();
            try
            {
                if (installed && wired && Active && On())
                    return overrides + original + addition;
            }
            catch (Exception error) { Bridge.Fault("adding English", error); }
            return original;
        }

        private static void RemovePatch()
        {
            installed = false;
            enabled = false;
            wired = false;
            Bridge.RemovePatch(loadMethod, AccessTools.Method(typeof(EnglishAdditions), nameof(Transpiler)));
            loadedField = null;
            translatorCache = null;
            // A live wrapper or a later Harmony rebuild still needs the original binding if unpatching fails.
            addition = null;
            overrides = null;
            firstRows = null;
            farmAdded = false;
        }

        internal static void Disable()
        {
            Active = false;
            enabled = false;
            Bridge.Guard("restoring the English table", Invalidate);
        }
    }
}

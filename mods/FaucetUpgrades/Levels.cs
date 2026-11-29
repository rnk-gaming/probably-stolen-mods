using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal sealed class Level
    {
        internal readonly int Number, FilterSlots;
        internal readonly string NameKey, AddsKey;
        internal readonly bool UV, Softener, Dosing;
        internal readonly decimal ChemicalShare;
        // Null means the design has no price: buying is unavailable, never free.
        internal readonly Dictionary<string, int> Materials;
        internal readonly string ResearchId, ResearchNameKey;
        internal readonly int ResearchPrice;
        internal readonly HashSet<string> UnusedMaterials = new HashSet<string>(StringComparer.Ordinal);

        internal Level(int number, string nameKey, string addsKey, int slots, bool uv, bool softener, bool dosing,
            decimal chemicalShare, Dictionary<string, int> materials)
        {
            Number = number;
            FilterSlots = slots;
            UV = uv;
            Softener = softener;
            Dosing = dosing;
            ChemicalShare = chemicalShare;
            Materials = materials;
            NameKey = nameKey;
            AddsKey = addsKey;
            ResearchNameKey = nameKey;
            ResearchId = number == 1 ? null : FaucetMod.Id + ".level"
                + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ResearchPrice = number == 1 ? 0 : Levels.ResearchPrices[number - 2];
            if (number == 7)
                UnusedMaterials.Add("portable_water_purifier");
        }
    }

    internal static class Levels
    {
        internal const int Maximum = 10;
        internal const int HighestBuilt = 4;
        internal static readonly int[] ResearchPrices = { 150, 450, 1000, 1500, 2200, 3000, 3500, 4200, 5000 };
        internal static readonly Level[] All =
        {
            new Level(1, TextKeys.Level1Name, TextKeys.Level1Adds, 0, false, false, false, .8m,
                new Dictionary<string, int>()),
            new Level(2, TextKeys.Level2Name, TextKeys.Level2Adds, 2, false, false, false, .8m,
                new Dictionary<string, int> { ["scrap_metal"] = 4, ["wire"] = 2 }),
            new Level(3, TextKeys.Level3Name, TextKeys.Level3Adds, 2, true, false, false, .8m,
                new Dictionary<string, int> { ["common_electronic"] = 2, ["wire"] = 2 }),
            new Level(4, TextKeys.Level4Name, TextKeys.Level4Adds, 4, true, false, false, .8m,
                new Dictionary<string, int> { ["scrap_metal"] = 4, ["metal_ingot"] = 2, ["water_filter"] = 2 }),
            new Level(5, TextKeys.Level5Name, TextKeys.Level5Adds, 4, true, true, false, .8m,
                new Dictionary<string, int> { ["metal_ingot"] = 3, ["water_filter"] = 2 }),
            new Level(6, TextKeys.Level6Name, TextKeys.Level6Adds, 4, true, true, true, .8m,
                new Dictionary<string, int>
                { ["common_electronic"] = 3, ["metal_ingot"] = 2, ["printer_plastic"] = 4 }),
            new Level(7, TextKeys.Level7Name, TextKeys.Level7Adds, 4, true, true, true, .9m,
                new Dictionary<string, int>
                { ["portable_water_purifier"] = 1, ["common_electronic"] = 2, ["metal_ingot"] = 3 }),
            new Level(8, TextKeys.Level8Name, TextKeys.Level8Adds, 4, true, true, true, .9m,
                new Dictionary<string, int> { ["wire"] = 10, ["common_electronic"] = 3, ["metal_ingot"] = 1 }),
            new Level(9, TextKeys.Level9Name, TextKeys.Level9Adds, 4, true, true, true, .9m,
                new Dictionary<string, int> { ["common_electronic"] = 3, ["wire"] = 4, ["metal_ingot"] = 3 }),
            new Level(10, TextKeys.Level10Name, TextKeys.Level10Adds, 4, true, true, true, .9m,
                new Dictionary<string, int> { ["uv_filter"] = 1, ["kotton_fabric"] = 2, ["rare_electronic"] = 1 }),
        };

        internal static bool MayBuild(int next, bool registered, Func<string, bool> unlocked) =>
            next >= 2 && next <= HighestBuilt && (!registered || unlocked(All[next - 1].ResearchId));

        internal static bool AcceptsMaterial(int level, string id, bool unused) =>
            level >= 2 && level <= Maximum && id != null && At(level).Materials?.ContainsKey(id) == true
            && (!At(level).UnusedMaterials.Contains(id) || unused);

        internal static Level At(int level)
        {
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level));
            return All[Math.Min(level, Maximum) - 1];
        }
    }
}

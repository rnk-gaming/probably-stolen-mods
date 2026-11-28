using System.Collections.Generic;
using LocalMods;

namespace Backpacks
{
    // Material names use our table; ordinary bags prefer the game's current translation.
    internal static class BackpackItemNames
    {
        private static readonly Dictionary<string, string> keys = new Dictionary<string, string>
        {
            { "kotton_fabric", TextKeys.ItemKottonFabric },
            { "printer_plastic", TextKeys.ItemPrinterPlastic },
            { "wire", TextKeys.ItemWire },
            { "nuts_metal", TextKeys.ItemNutsMetal },
            { "metal_ingot", TextKeys.ItemMetalIngot },
            { "scrap_metal", TextKeys.ItemScrapMetal },
            { "fanny_pack", TextKeys.ItemFannyPack },
            { "satchel", TextKeys.ItemSatchel },
            { "backpack_small", TextKeys.ItemBackpackSmall },
            { "backpack_medium", TextKeys.ItemBackpackMedium },
            { "backpack_large", TextKeys.ItemBackpackLarge },
            { "kids_backpack", TextKeys.ItemKidsBackpack },
            { "kids_backpack_large", TextKeys.ItemKidsBackpackLarge },
            { "storage_bay_expansion_kit", TextKeys.ItemStorageBayExpansionKit }
        };

        internal static string Name(string id)
        {
            id = OwnPacks.Canonical(id);
            if (id == OwnPacks.Medium)
                return TextTable.Get(TextKeys.ScavengersPackName);
            if (id == OwnPacks.Large)
                return TextTable.Get(TextKeys.HaulersPackName);
            string key = id != null && keys.TryGetValue(id, out string value)
                ? value : TextKeys.ItemModuleBayExpansionKit;
            string fallback = TextTable.Get(key);
            return Backpacks.Supported(id) && !OwnPacks.IsOwnPack(id) ? Texts.ItemName(id, fallback) : fallback;
        }
    }
}

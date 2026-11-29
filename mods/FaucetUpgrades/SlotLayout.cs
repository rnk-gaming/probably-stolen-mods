using System;

namespace FaucetUpgrades
{
    internal sealed class FaucetSlot
    {
        internal readonly string Key, Picture, Name;
        internal readonly int Level, Width, Height;

        internal FaucetSlot(string key, int level, int width, int height, string picture, string name)
        {
            Key = key;
            Level = level;
            Width = width;
            Height = height;
            Picture = picture;
            Name = name;
        }
    }

    internal static class SlotLayout
    {
        internal static readonly FaucetSlot[] All =
        {
            new FaucetSlot("prefilter", 1, 3, 1, "kotton_fabric", TextKeys.StagePrefilter),
            new FaucetSlot("sludge_container", 1, 3, 4, "bottled_water", TextKeys.WasteSludge),
            new FaucetSlot("container", 1, 3, 4, "bottled_water", TextKeys.SlotContainer),
            new FaucetSlot("filter_1", 2, 3, 3, "water_filter", TextKeys.SlotFilter),
            new FaucetSlot("filter_2", 2, 3, 3, "water_filter", TextKeys.SlotFilter),
            new FaucetSlot("mineral_container", 2, 3, 4, "bottled_water", TextKeys.WasteMinerals),
            new FaucetSlot("scanner", 2, 2, 3, "aquascan", TextKeys.SlotScanner),
            new FaucetSlot("uv", 3, 5, 1, "uv_filter", TextKeys.StageUv),
            new FaucetSlot("filter_3", 4, 3, 3, "water_filter", TextKeys.SlotFilter),
            new FaucetSlot("filter_4", 4, 3, 3, "water_filter", TextKeys.SlotFilter)
        };

        internal static bool IsFilter(string key) =>
            key == "filter_1" || key == "filter_2" || key == "filter_3" || key == "filter_4";

        internal static bool Open(string key, int level)
        {
            foreach (var slot in All)
                if (slot.Key == key)
                    return level >= slot.Level;
            return false;
        }
    }
}

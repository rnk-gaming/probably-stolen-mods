using System;
using LocalMods;

namespace Backpacks
{
    internal static class OwnPackItems
    {
        // EquippableBack is private and non-static in the installed game. Reuse only
        // a released ordinary backpack, including its equipment and audio behaviour.
        internal static Func<string, GameItem> Create = id => DirectoryMaster.Item(id);
        internal static Action<ModItemDirectory, string, Func<GameItem>> Add = (directory, id,
            factory) => directory.Add(id, factory);
        internal static Action<GameItem, int, int> Resize = (item, width, height) =>
        {
            var grids = Storage.OwnGrids(item.contentWindow);
            if (grids.Count != 1 || grids[0].childItems.Count != 0)
                throw new InvalidOperationException("Ordinary backpack factory shape differs");
            grids[0].SetShape(width, height);
            item.contentWindow.Validate();
        };

        internal static void Register(ModItemDirectory directory)
        {
            Storage.Guard("Scavenger's Pack registration", () => Add(directory, OwnPacks.Medium,
                () => Make(OwnPacks.Medium)));
            Storage.Guard("Hauler's Pack registration", () => Add(directory, OwnPacks.Large,
                () => Make(OwnPacks.Large)));
            Storage.Guard("legacy Scavenger's Pack registration", () => Add(directory, OwnPacks.LegacyMedium,
                () => Make(OwnPacks.LegacyMedium)));
            Storage.Guard("legacy Hauler's Pack registration", () => Add(directory, OwnPacks.LegacyLarge,
                () => Make(OwnPacks.LegacyLarge)));
        }

        internal static GameItem Make(string id)
        {
            id = OwnPacks.Canonical(id);
            GameItem item = null;
            try
            {
                if (!OwnPacks.IsOwnPack(id))
                    return null;
                bool medium = id == OwnPacks.Medium;
                item = Create(medium ? "backpack_medium" : "backpack_large");
                if (item == null)
                    throw new InvalidOperationException("Ordinary backpack factory returned nothing");
                Resize(item, medium ? 6 : 7, medium ? 9 : 11);
                item.name = TextTable.Get(medium ? TextKeys.ScavengersPackName : TextKeys.HaulersPackName);
                item.shortDescription = TextTable.Get(medium ? TextKeys.ScavengersPackDescription
                    : TextKeys.HaulersPackDescription);
                item.unitValue = medium ? 700 : 1000;
                OwnPacks.Dress(item, id);
                // Inner creation supplies a unique id; outer creation keeps it.
                return item;
            }
            catch (Exception error)
            {
                if (item != null)
                    Storage.Guard("discarding an unfinished own pack", () => Material.Destroy(item));
                Storage.Fault("own pack item factory", error);
                return null;
            }
        }
    }
}

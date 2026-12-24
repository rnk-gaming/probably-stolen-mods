using System;
using System.Collections.Generic;
using System.Reflection;
using LocalMods;

namespace FarmStoryTweaks
{
    internal static class MachineStock
    {
        // Machine id -> research upgrade that must be unlocked (null = none).
        private static readonly Dictionary<string, string> JacksonMachines = new Dictionary<string, string>
        {
            { "agri_food_packer", null },
            { "agri_fiber_processor", null },
            { "agri_cooking_machine", "agri_expansion.COOKING" },
            { "agri_takeaway_terminal", "agri_expansion.COOKING" },
            { "agri_scent_dryer", "agri_expansion.PERFUMERY" },
            { "agri_scent_softener", "agri_expansion.PERFUMERY" },
            { "agri_scent_extractor", "agri_expansion.PERFUMERY" },
            { "agri_scent_blender", "agri_expansion.PERFUMERY" },
        };

        // Sold by the Hypertech Smuggler; Probably a Farm Story adds it on every visit.
        private const string SmugglerMachine = "agri_super_hydroponic";
        private static readonly Lazy<Func<List<GameItem>>> parkedItems = new Lazy<Func<List<GameItem>>>(() =>
            BindParkedItems(typeof(HiddenStashHelper).GetMethod("GetParkedItems", Type.EmptyTypes)));

        // Set while this mod places an owned-machine offer, so the gate lets it through.
        internal static bool Placing;

        internal static bool IsManaged(string id) => id == SmugglerMachine || JacksonMachines.ContainsKey(id);

        // The game also counts goods parked in the hidden stash between outings.
        // Read live: purchases and sales can change ownership without another save load.
        internal static bool PlayerOwns(string id)
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || EmporiumEntry.Instance == null)
                return false;
            if (Owns(store.FindAllItem(true), id))
                return true;
            try
            {
                return Owns(parkedItems.Value?.Invoke(), id);
            }
            catch (Exception error)
            {
                Faults.Report("reading parked machines", error);
                return false;
            }
        }

        internal static Func<List<GameItem>> BindParkedItems(MethodInfo method)
        {
            if (MemberShape.DeclaredMethod(method, typeof(HiddenStashHelper), "GetParkedItems", true,
                typeof(List<GameItem>)))
                return (Func<List<GameItem>>)method.CreateDelegate(typeof(Func<List<GameItem>>));
            Faults.Report("reading parked machines",
                new InvalidOperationException("Game shape differs; using shop stock."));
            return null;
        }

        private static bool Owns(List<GameItem> items, string id)
        {
            if (items != null)
                foreach (GameItem item in items)
                    if (item != null && item.identifier == id && GeneralHelper.IsItemEffectivelyOwned(item))
                        return true;
            return false;
        }

        internal static bool Roll(bool owns)
        {
            return StockRules.Offered(owns,
                StockOddsMod.UnownedChance == null
                    ? StockRules.DefaultUnownedChance : StockOddsMod.UnownedChance.Value,
                StockOddsMod.OwnedChance == null
                    ? StockRules.DefaultOwnedChance : StockOddsMod.OwnedChance.Value, RNG.Roll);
        }

        // The hook supplies owned items, but the stock rule uses the store's effective-ownership test.
        // A placement fault stops the rest of this visit's loop, as a fault in the hook body does.
        internal static void OfferOwnedMachines(List<GameItem> ownedItems) =>
            Faults.Guard("offering owned machines", OfferOwnedMachinesCore);

        // Probably a Farm Story skips owned machines. Its unowned offers still pass through our gate.
        private static void OfferOwnedMachinesCore()
        {
            if (!PlayerStore.HasInstance)
                return;
            foreach (KeyValuePair<string, string> machine in JacksonMachines)
            {
                if (machine.Value != null && !NetworkUpgrade.IsUnlocked(machine.Value))
                    continue;
                if (!PlayerOwns(machine.Key))
                    continue;
                if (!Roll(true))
                    continue;
                Placing = true;
                try
                {
                    PlayerStore.Instance.TryAddDirectSellingItemToTable(machine.Key, false, false, false, 0);
                }
                finally
                {
                    Placing = false;
                }
            }
        }
    }
}

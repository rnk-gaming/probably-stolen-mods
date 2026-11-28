using System;

namespace Perks
{
    internal static partial class Runtime
    {
        // An unavailable drawback must not hand out points for doing nothing.
        internal static Func<string, bool> Offered = slug =>
            !PerkMod.Offers.TryGetValue(slug, out var option) || option.Value;
        internal static int Registrations;
        internal static void Register(Definition entry)
        {
            if (!Master() || !Offered(entry.Slug) || Unavailable.ContainsKey(entry.Slug))
                return;
            Add(entry);
        }

        // The game reads loaded perk names from the registry. Register even an unoffered
        // perk when a loaded run has it; an idle perk grants neither points nor slots.
        // These registrations stay on the new-game screen until the next game restart.
        internal static void Loaded()
        {
            Guard("resetting for a loaded run", Reset);
            Guard("naming a loaded run's perks", () =>
            {
                foreach (Definition entry in Catalogue.All)
                    if (Selected(entry.Id))
                        Add(entry);
            });
        }

        // Without an icon key the game's default glyph covers neighbouring perks.
        internal static string Icon(string slug) => PerkMod.Id + ":rnk_perks_" + slug;
        private static void Add(Definition entry)
        {
            if (Registered.Contains(entry.Id))
                return;
            bool broken = Unavailable.ContainsKey(entry.Slug), idle = broken || !Master();
            ModHelper.AddStartingPerk(PerkMod.Id, entry.Id, idle ? 0 : entry.Cost,
                idle ? StartingPerk.StartingPerkType.NEUTRAL : entry.Type, () => entry.Name(),
                () => entry.Description(broken), Icon(entry.Slug), entry.Incompatible, idle ? 0 : entry.Slots, false);
            Registrations++;
            Registered.Add(entry.Id);
        }

        internal static void Summary() =>
            Say(Registered.Count + " perks registered; " + Unavailable.Count + " not working.");
    }
}

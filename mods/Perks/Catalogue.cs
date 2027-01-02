using System;
using LocalMods;

namespace Perks
{
    internal sealed class Definition
    {
        internal readonly string Slug, Id, NameKey, DescriptionKey;
        internal readonly int Cost, Slots;
        internal readonly StartingPerk.StartingPerkType Type;
        internal readonly string[] Incompatible;

        internal Definition(string slug, string nameKey, int cost, StartingPerk.StartingPerkType type,
            string descriptionKey, string[] incompatible = null, int slots = 0)
        {
            Slug = slug;
            Id = "rnk.perks." + slug;
            NameKey = nameKey;
            Cost = cost;
            Type = type;
            DescriptionKey = descriptionKey;
            Incompatible = incompatible ?? Array.Empty<string>();
            Slots = slots;
        }

        internal string Name() => TextTable.Get(NameKey);
        internal string Description(bool broken) => broken
            ? TextTable.Get(TextKeys.BrokenDescription, TextTable.Get(DescriptionKey))
            : TextTable.Get(DescriptionKey);
    }

    internal static class Catalogue
    {
        private const StartingPerk.StartingPerkType P = StartingPerk.StartingPerkType.POSITIVE;
        private const StartingPerk.StartingPerkType N = StartingPerk.StartingPerkType.NEGATIVE;
        private const StartingPerk.StartingPerkType Z = StartingPerk.StartingPerkType.NEUTRAL;
        internal static readonly Definition[] All =
        {
            new Definition("master_valuer", TextKeys.MasterValuerName, 2, P, TextKeys.MasterValuerDescription),
            new Definition("appraisal_advert", TextKeys.AppraisalAdvertName, 1, P, TextKeys.AppraisalAdvertDescription),
            new Definition("cooling_off_deal", TextKeys.CoolingOffDealName, 1, P, TextKeys.CoolingOffDealDescription,
                new[] { "rnk.perks.marked_shop" }),
            new Definition("lights_out_premium", TextKeys.LightsOutPremiumName, 1, P,
                TextKeys.LightsOutPremiumDescription),
            new Definition("private_viewing", TextKeys.PrivateViewingName, 2, P, TextKeys.PrivateViewingDescription),
            new Definition("trusted_wholesaler", TextKeys.TrustedWholesalerName, 2, P,
                TextKeys.TrustedWholesalerDescription,
                new[] { "rnk.perks.greedy_wholesaler", "rnk.perks.premium_retailer" }),
            new Definition("good_name", TextKeys.GoodNameName, 1, P, TextKeys.GoodNameDescription),
            new Definition("hard_bargainer", TextKeys.HardBargainerName, 2, P, TextKeys.HardBargainerDescription,
                new[] { "awful_negotiator" }),
            new Definition("night_owl", TextKeys.NightOwlName, 3, P, TextKeys.NightOwlDescription,
                new[] { "short_sleeper" }),
            new Definition("window_dresser", TextKeys.WindowDresserName, 2, P, TextKeys.WindowDresserDescription,
                new[] { "rnk.perks.shabby_front" }),
            new Definition("thorough_search", TextKeys.ThoroughSearchName, 2, P, TextKeys.ThoroughSearchDescription),
            new Definition("friend_on_the_force", TextKeys.FriendOnTheForceName, 3, P,
                TextKeys.FriendOnTheForceDescription, new[] { "rnk.perks.marked_shop" }),
            new Definition("wealthy_visitors", TextKeys.WealthyVisitorsName, 3, P, TextKeys.WealthyVisitorsDescription,
                new[] { "rnk.perks.tight_regulars" }),
            new Definition("brisk_trade", TextKeys.BriskTradeName, 3, P, TextKeys.BriskTradeDescription),
            new Definition("jack_of_all_trades", TextKeys.JackOfAllTradesName, 3, P,
                TextKeys.JackOfAllTradesDescription, slots: Rules.ExtraSlots),
            new Definition("head_start", TextKeys.HeadStartName, -12, Z, TextKeys.HeadStartDescription),
            new Definition("tech_dealer", TextKeys.TechDealerName, 1, P, TextKeys.TechDealerDescription,
                new[] { "rnk.perks.bargain_bin", "rnk.perks.bulky_goods" }),
            new Definition("bargain_bin", TextKeys.BargainBinName, 1, P, TextKeys.BargainBinDescription,
                new[] { "rnk.perks.tech_dealer", "rnk.perks.bulky_goods" }),
            new Definition("bulky_goods", TextKeys.BulkyGoodsName, 1, P, TextKeys.BulkyGoodsDescription,
                new[] { "rnk.perks.tech_dealer", "rnk.perks.bargain_bin" }),
            new Definition("premium_retailer", TextKeys.PremiumRetailerName, 0, Z, TextKeys.PremiumRetailerDescription,
                new[] { "rnk.perks.trusted_wholesaler", "rnk.perks.greedy_wholesaler" }),
            new Definition("marked_shop", TextKeys.MarkedShopName, -2, N, TextKeys.MarkedShopDescription,
                new[] { "rnk.perks.friend_on_the_force", "rnk.perks.cooling_off_deal" }),
            new Definition("shabby_front", TextKeys.ShabbyFrontName, -2, N, TextKeys.ShabbyFrontDescription,
                new[] { "rnk.perks.window_dresser" }),
            new Definition("tight_regulars", TextKeys.TightRegularsName, -1, N, TextKeys.TightRegularsDescription,
                new[] { "rnk.perks.wealthy_visitors" }),
            new Definition("careless_digger", TextKeys.CarelessDiggerName, -1, N,
                TextKeys.CarelessDiggerDescription, new[] { "careful_scavenger" }),
            // An extra Aug pays for itself with its bounty, so the perk gives no points back.
            new Definition("aug_bounty", TextKeys.AugBountyName, 0, Z, TextKeys.AugBountyDescription),
            new Definition("steep_overheads", TextKeys.SteepOverheadsName, -1, N, TextKeys.SteepOverheadsDescription),
            new Definition("lean_suppliers", TextKeys.LeanSuppliersName, -2, N, TextKeys.LeanSuppliersDescription),
            new Definition("skimmed_till", TextKeys.SkimmedTillName, -1, N, TextKeys.SkimmedTillDescription),
            new Definition("greedy_wholesaler", TextKeys.GreedyWholesalerName, -2, N,
                TextKeys.GreedyWholesalerDescription,
                new[] { "rnk.perks.trusted_wholesaler", "rnk.perks.premium_retailer" })
        };
    }
}

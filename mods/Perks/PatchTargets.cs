using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Perks
{
    internal sealed class Target
    {
        internal Type Type, Result, Patch;
        internal string Name, Prefix, Postfix, Finalizer;
        internal string[] Perks;
        internal Type[] Args;
        internal bool Static;
        internal MethodInfo Method => Bindings.LookupMethod(Type, Name, Args);
    }

    internal static partial class Bindings
    {
        private static readonly string[] Sales =
        {
            "lights_out_premium", "private_viewing", "trusted_wholesaler", "greedy_wholesaler",
            "tech_dealer", "bargain_bin", "bulky_goods", "premium_retailer"
        };

        private static Target T(Type type, string name, Type result, bool isStatic, Type patch,
            string pre, string post, string final, string[] perks, params Type[] args) => new Target
            {
                Type = type,
                Name = name,
                Result = result,
                Static = isStatic,
                Patch = patch,
                Prefix = pre,
                Postfix = post,
                Finalizer = final,
                Perks = perks,
                Args = args
            };

        internal static readonly Target[] Targets =
        {
            T(typeof(GameItem), "GetNegociatedValue", typeof(long), false, typeof(PricePatch),
                null, "Postfix", null, Sales),
            T(typeof(PlayerStore), "SellItem", typeof(void), false, typeof(SalePatch),
                "Prefix", null, "Finalizer", Sales.Concat(new[] { "brisk_trade", "skimmed_till" }).ToArray(),
                typeof(GameItem)),
            T(typeof(PlayerStore), "BuyItem", typeof(void), false, typeof(BuyPatch),
                "Prefix", null, "Finalizer", Sales, typeof(GameItem)),
            T(typeof(NegociationUIManager), "SellMultiple", typeof(void), false, typeof(BulkSalePatch),
                "Prefix", null, "Finalizer", new[] { "brisk_trade", "skimmed_till" },
                typeof(List<GameItem>), typeof(bool)),
            T(typeof(StoreClientManager), "TrackClient", typeof(void), false, typeof(BudgetPatch),
                "Prefix", null, null, new[] { "wealthy_visitors", "tight_regulars" }, typeof(StoreClient)),
            T(typeof(AppraisalServiceHelper), "GiveAppraisalFee", typeof(void), true, typeof(AppraisalPatch),
                "Prefix", "Postfix", null, new[] { "master_valuer" }, typeof(int), typeof(int), typeof(int)),
            T(typeof(PlayerStore), "OnItemBought", typeof(void), false, typeof(CoolingPatch),
                null, "Postfix", null, new[] { "cooling_off_deal" }, typeof(GameItem), typeof(int)),
            T(typeof(StoreReputation), "OnItemTraded", typeof(void), true, typeof(ReputationPatch),
                "Prefix", "Postfix", null, new[] { "good_name" }, typeof(string), typeof(int), typeof(int),
                typeof(StoreClient), typeof(bool), typeof(GameItem)),
            T(typeof(BargainUIManager), "GetBargainSuccessChance", typeof(int), false, typeof(BargainPatch),
                null, "Postfix", null, new[] { "hard_bargainer" }, typeof(BargainType), typeof(int)),
            T(typeof(StartingPerk), "IsShortSleeper", typeof(bool), true, typeof(SleeperPatch),
                null, "Postfix", null, new[] { "night_owl" }),
            T(typeof(PlayerStore), "GetCurrentStoreAttractiveness", typeof(int), false, typeof(AttractivenessPatch),
                null, "Postfix", null, new[] { "shabby_front", "window_dresser" }),
            T(typeof(NetworkUpgrade), "GetCost", typeof(int), false, typeof(RenovationPatch),
                null, "Postfix", null, new[] { "shabby_front" }),
            T(typeof(ScavHelper), "GetRandomScavengedItem", typeof(List<GameItem>), true, typeof(SearchPatch),
                null, "Postfix", null, new[] { "thorough_search" }, typeof(GameItem).MakeByRefType()),
            T(typeof(StolenHelper), "InitStolenItem", typeof(void), true, typeof(StolenPatch),
                "Prefix", "Postfix", null, new[] { "marked_shop" }, typeof(GameItem), typeof(int)),
            T(typeof(StoreClientManager), "ComputeInspectionCooldownRange", typeof(void), false, typeof(CooldownPatch),
                null, "Postfix", null, new[] { "friend_on_the_force", "marked_shop" },
                typeof(int).MakeByRefType(), typeof(int).MakeByRefType()),
            T(typeof(ScavHelper), "GetMinorWoundChance", typeof(float), true, typeof(WoundPatch),
                null, "Postfix", null, new[] { "careless_digger" }),
            T(typeof(ScavHelper), "GetMajorWoundChance", typeof(float), true, typeof(WoundPatch),
                null, "Postfix", null, new[] { "careless_digger" }),
            T(typeof(PlayerStore), "TryAddDirectSellingItemToTable", typeof(bool), false, typeof(LeanPatch),
                "Prefix", null, null, new[] { "lean_suppliers" }, typeof(GameItem), typeof(bool),
                typeof(bool), typeof(bool), typeof(int)),
        };
    }
}

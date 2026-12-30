using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using LocalMods;

namespace Perks
{
    internal static partial class Bindings
    {
        private sealed class ShapeDifference : InvalidOperationException
        {
            internal ShapeDifference(string message) : base(message) { }
        }

        private static void RequireMethod(Type type, string name, Type result, bool stat, params Type[] args)
        {
            var method = LookupMethod(type, name, args);
            if (!MemberShape.Method(method, result, stat) || !Accept(method))
                throw new ShapeDifference(type.Name + "." + name + " method differs");
            // Keep the checked private method for generation; never look it up from that callback.
            if (type == typeof(StoreClientManager) && name == "AddAugClient")
                AugBounty.AddAugMethod = method;
        }

        private static void RequireField(Type type, string name, Type result)
        {
            var field = LookupField(type, name);
            if (!MemberShape.Field(field, result) || !Accept(field))
                throw new ShapeDifference(type.Name + "." + name + " field differs");
        }

        private static void RequireProperty(Type type, string name, Type result)
        {
            var property = LookupProperty(type, name);
            if (!MemberShape.Property(property, result) || !Accept(property))
                throw new ShapeDifference(type.Name + "." + name + " property differs");
        }

        private static void Client()
        {
            foreach (string name in new[] { "CanReturn", "isSecurity", "isWanted" })
                RequireField(typeof(StoreClient), name, typeof(bool));
            foreach (string name in new[] { "identifier", "eventSourceId" })
                RequireField(typeof(StoreClient), name, typeof(string));
            RequireField(typeof(StoreClient), "clientIntent", typeof(StoreClient.ClientIntent));
        }

        private static void Budget()
        {
            RequireMethod(typeof(StoreClient), "GetBudget", typeof(int), false);
            RequireMethod(typeof(StoreClient), "OverrideBudget", typeof(void), false, typeof(int));
            RequireMethod(typeof(StoreClient), "IsTag", typeof(bool), false, typeof(string));
            RequireMethod(typeof(StoreClient), "AddTag", typeof(void), false, typeof(string));
        }

        private static void Clock()
        {
            RequireMethod(typeof(StoreStation), "GetDayCounter", typeof(int), true);
            RequireField(typeof(PlayerStore), "startingDay", typeof(int));
            RequireMethod(typeof(ModHelper), "GetModData", typeof(string), true,
                typeof(string), typeof(string), typeof(string));
            RequireMethod(typeof(ModHelper), "SetModData", typeof(void), true,
                typeof(string), typeof(string), typeof(string));
        }

        private static void Counter()
        {
            RequireField(typeof(PlayerStore), "currentClientInstance", typeof(StoreClientInstance));
            RequireMethod(typeof(StoreClientInstance), "GetClientBlueprint", typeof(StoreClient), false);
        }

        private static void Cash() => RequireField(typeof(PlayerStore), "playerCash", typeof(int));
        private static void Queue() =>
            RequireField(typeof(StoreClientManager), "clientStack", typeof(List<StoreClient>));
        private static void Stolen()
        {
            RequireMethod(typeof(StolenHelper), "IsStolenItem", typeof(bool), true, typeof(GameItem));
            RequireMethod(typeof(StolenHelper), "SetHeat", typeof(void), true, typeof(GameItem), typeof(int));
            RequireMethod(typeof(GameItem), "GetTagReadonly", typeof(TagState), false, typeof(string));
            RequireMethod(typeof(TagState), "GetInt", typeof(int), false);
            RequireMethod(typeof(GameItem), "IsTag", typeof(bool), false, typeof(string));
            RequireMethod(typeof(GameItem), "EnableTag", typeof(bool), false, typeof(string), typeof(bool));
        }

        internal static Exception Check(string slug)
        {
            try
            {
                RequireMethod(typeof(ModHelper), "AddStartingPerk", typeof(void), true, typeof(string), typeof(string),
                    typeof(int), typeof(StartingPerk.StartingPerkType), typeof(Func<string>), typeof(Func<string>),
                    typeof(string), typeof(string[]), typeof(int), typeof(bool));
                RequireMethod(typeof(ModHelper), "RemoveStartingPerks", typeof(int), true, typeof(string));
                RequireMethod(typeof(ModHelper), "IsStartingPerkActive", typeof(bool), true, typeof(string));
                foreach (Target target in Targets.Where(target => target.Perks.Contains(slug)))
                    RequireMethod(target.Type, target.Name, target.Result, target.Static, target.Args);
                CheckSharedDependencies(slug);
                CheckTradeEffects(slug);
                CheckStoreEffects(slug);
                CheckGenerationEffects(slug);
                return null;
            }
            catch (Exception error) { return error; }
        }

        private static void CheckSharedDependencies(string slug)
        {
            // Only the perks that use a dependency need its shape to match.
            if (new[] { "brisk_trade", "skimmed_till", "lean_suppliers", "appraisal_advert",
                "private_viewing", "aug_bounty" }.Contains(slug))
                Clock();
            if (Sales.Contains(slug) || new[] { "brisk_trade", "skimmed_till", "good_name", "wealthy_visitors",
                "tight_regulars", "lean_suppliers", "appraisal_advert" }.Contains(slug))
                Client();
            if (Sales.Contains(slug) || new[] { "brisk_trade", "skimmed_till", "lean_suppliers" }.Contains(slug))
                Counter();
            if (Sales.Contains(slug) || slug == "brisk_trade" || slug == "skimmed_till")
            {
                RequireProperty(typeof(MapUIManager), "isOutside", typeof(bool));
                RequireField(typeof(NegociationUIManager), "uiObject", typeof(GameObject));
                RequireMethod(typeof(GeneralHelper), "IsItemOwned", typeof(bool), true, typeof(GameItem));
                RequireProperty(typeof(GameItem), "identifier", typeof(string));
                RequireProperty(typeof(GameItem), "shape", typeof(GridShape));
                RequireProperty(typeof(GameItem), "unitValue", typeof(long));
                RequireProperty(typeof(GridShape), "width", typeof(int));
                RequireProperty(typeof(GridShape), "height", typeof(int));
                RequireMethod(typeof(GameItem), "IsGameItemType", typeof(bool), false, typeof(string));
                // The node graph is traversed without crossing engine objects.
                RequireProperty(typeof(GraphNodeStorage), "children", typeof(List<GraphNodeStorage>));
            }
        }

        private static void CheckTradeEffects(string slug)
        {
            if (slug == "lights_out_premium")
            {
                RequireField(typeof(StoreStation), "storeEventManager", typeof(StoreEventManager));
                RequireMethod(typeof(StoreEventManager), "IsBlackoutEventActive", typeof(bool), false);
            }
            if (slug == "master_valuer" || slug == "brisk_trade" || slug == "skimmed_till" || slug == "steep_overheads")
                Cash();
            if (slug == "master_valuer")
                RequireMethod(typeof(PlayerStore), "ModCash", typeof(void), false, typeof(int), typeof(bool));
            if (slug == "wealthy_visitors" || slug == "tight_regulars" || slug == "private_viewing")
                Budget();
            if (slug == "cooling_off_deal" || slug == "marked_shop")
                Stolen();
            if (slug == "tight_regulars")
                RequireMethod(typeof(StoreClientManager), "GetCustomerTotalVisitedCount", typeof(int), true,
                    typeof(string));
            if (slug == "good_name")
            {
                RequireMethod(typeof(StoreReputation), "GetStoreReputation", typeof(StoreReputation), true,
                    typeof(string));
                RequireMethod(typeof(StoreReputation), "GetReputationExact", typeof(double), false);
                RequireMethod(typeof(StoreReputation), "ModReputation", typeof(void), false, typeof(double));
            }
        }

        private static void CheckStoreEffects(string slug)
        {
            if (slug == "night_owl")
            {
                RequireField(typeof(PlayerStore), "visitLeftTonight", typeof(int));
                RequireField(typeof(ModHook), "OnShutterClosedLate", typeof(Action));
            }
            if (slug == "window_dresser")
                RequireMethod(typeof(ShowcaseHelper), "HasMerchandise", typeof(bool), true);
            if (slug == "shabby_front")
                RequireField(typeof(NetworkUpgrade), "id", typeof(string));
            if (new[] { "appraisal_advert", "thorough_search", "aug_bounty" }.Contains(slug))
                RequireMethod(typeof(RNG), "Roll", typeof(bool), true, typeof(int));
            if (slug == "thorough_search")
                RequireMethod(typeof(ScavHelper), "SpawnDumpingGroundLoot", typeof(GameItem), true);
            if (slug == "private_viewing" || slug == "aug_bounty")
                Queue();
            if (slug == "steep_overheads")
                RequireMethod(typeof(PlayerStore), "AddNightLog", typeof(void), false, typeof(string));
        }

        private static void CheckGenerationEffects(string slug)
        {
            if (slug == "private_viewing" || slug == "appraisal_advert")
            {
                RequireMethod(typeof(StoreClientManager), "TryAddClient", typeof(void), false,
                    typeof(StoreClient), typeof(bool));
                CustomerHook();
            }
            if (slug == "private_viewing")
            {
                RequireField(typeof(PlayerStore), "runID", typeof(string));
                RequireField(typeof(StoreClient), "CanReturnAsBuyer", typeof(bool));
                RequireMethod(typeof(StoreClientList), "CreateUpperLowerVisitorLuxury", typeof(StoreClient), true);
            }
            if (slug == "appraisal_advert")
            {
                RequireField(typeof(PlayerStore), "isAppraisalIntroduced", typeof(bool));
                RequireMethod(typeof(AppraisalRankHelper), "GetDisplayedCertificate", typeof(GameItem), true);
                RequireMethod(typeof(StoreClientListAppraisal), "CreateAppraisalRandom", typeof(StoreClient), true);
            }
            if (slug == "steep_overheads")
            {
                RequireField(typeof(ModHook), "OnHandlingNightlyServicesEarly", typeof(Action));
                RequireField(typeof(PlayerStore), "storeService", typeof(List<StoreService>));
                RequireField(typeof(StoreService), "id", typeof(string));
                RequireField(typeof(StoreService), "cost", typeof(int));
                RequireField(typeof(StoreService), "unlocked", typeof(bool));
                RequireField(typeof(StoreService), "isUsing", typeof(bool));
            }
            if (slug == "lean_suppliers")
                RequireMethod(typeof(GraphUtils), "DestroyIfUnplaced", typeof(bool), true,
                    typeof(GameItem), typeof(string));
            if (slug == "aug_bounty")
            {
                CustomerHook();
                foreach (string name in new[] { "isAugIntroduced", "isAugEnded" })
                    RequireField(typeof(PlayerStore), name, typeof(bool));
                RequireField(typeof(StoreClient), "isAug", typeof(bool));
                RequireMethod(typeof(StoreClientManager), "AddAugClient", typeof(void), false);
            }
        }

        private static void CustomerHook() =>
            RequireField(typeof(ModHook), "OnGenerateCustomerLate", typeof(Action<StoreClientManager>));
    }
}

using System;
using System.Reflection;
using HarmonyLib;

namespace Perks
{
    internal static partial class Bindings
    {
        internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Static | BindingFlags.Instance;
        internal static Func<MemberInfo, bool> Accept = member => true;
        internal static Func<MethodInfo> FindPrice = () =>
            typeof(GameItem).GetMethod("GetNegociatedValue", Any, null, Type.EmptyTypes, null);

        // Literal types at every reflection call are required by the game's scanner.
        // This dispatch has one job; splitting its branches obscures that restriction.
        internal static MethodInfo LookupMethod(Type type, string name, Type[] args)
        {
            if (type == typeof(AppraisalPatch))
                return AccessTools.Method(typeof(AppraisalPatch), name, args);
            if (type == typeof(AppraisalRankHelper))
                return AccessTools.Method(typeof(AppraisalRankHelper), name, args);
            if (type == typeof(AppraisalServiceHelper))
                return AccessTools.Method(typeof(AppraisalServiceHelper), name, args);
            if (type == typeof(AttractivenessPatch))
                return AccessTools.Method(typeof(AttractivenessPatch), name, args);
            if (type == typeof(BargainPatch))
                return AccessTools.Method(typeof(BargainPatch), name, args);
            if (type == typeof(BargainUIManager))
                return AccessTools.Method(typeof(BargainUIManager), name, args);
            if (type == typeof(BudgetPatch))
                return AccessTools.Method(typeof(BudgetPatch), name, args);
            if (type == typeof(BulkSalePatch))
                return AccessTools.Method(typeof(BulkSalePatch), name, args);
            if (type == typeof(BuyPatch))
                return AccessTools.Method(typeof(BuyPatch), name, args);
            if (type == typeof(CooldownPatch))
                return AccessTools.Method(typeof(CooldownPatch), name, args);
            if (type == typeof(CoolingPatch))
                return AccessTools.Method(typeof(CoolingPatch), name, args);
            if (type == typeof(GameItem))
                return AccessTools.Method(typeof(GameItem), name, args);
            if (type == typeof(GeneralHelper))
                return AccessTools.Method(typeof(GeneralHelper), name, args);
            if (type == typeof(GraphUtils))
                return AccessTools.Method(typeof(GraphUtils), name, args);
            if (type == typeof(LeanPatch))
                return AccessTools.Method(typeof(LeanPatch), name, args);
            if (type == typeof(ModHelper))
                return AccessTools.Method(typeof(ModHelper), name, args);
            if (type == typeof(NegociationUIManager))
                return AccessTools.Method(typeof(NegociationUIManager), name, args);
            if (type == typeof(NetworkUpgrade))
                return AccessTools.Method(typeof(NetworkUpgrade), name, args);
            if (type == typeof(PlayerStore))
                return AccessTools.Method(typeof(PlayerStore), name, args);
            if (type == typeof(PricePatch))
                return AccessTools.Method(typeof(PricePatch), name, args);
            if (type == typeof(RNG))
                return AccessTools.Method(typeof(RNG), name, args);
            if (type == typeof(RenovationPatch))
                return AccessTools.Method(typeof(RenovationPatch), name, args);
            if (type == typeof(ReputationPatch))
                return AccessTools.Method(typeof(ReputationPatch), name, args);
            if (type == typeof(SalePatch))
                return AccessTools.Method(typeof(SalePatch), name, args);
            if (type == typeof(ScavHelper))
                return AccessTools.Method(typeof(ScavHelper), name, args);
            if (type == typeof(SearchPatch))
                return AccessTools.Method(typeof(SearchPatch), name, args);
            if (type == typeof(ShowcaseHelper))
                return AccessTools.Method(typeof(ShowcaseHelper), name, args);
            if (type == typeof(SleeperPatch))
                return AccessTools.Method(typeof(SleeperPatch), name, args);
            if (type == typeof(StartingPerk))
                return AccessTools.Method(typeof(StartingPerk), name, args);
            if (type == typeof(StolenHelper))
                return AccessTools.Method(typeof(StolenHelper), name, args);
            if (type == typeof(StolenPatch))
                return AccessTools.Method(typeof(StolenPatch), name, args);
            if (type == typeof(StoreClient))
                return AccessTools.Method(typeof(StoreClient), name, args);
            if (type == typeof(StoreClientInstance))
                return AccessTools.Method(typeof(StoreClientInstance), name, args);
            if (type == typeof(StoreClientList))
                return AccessTools.Method(typeof(StoreClientList), name, args);
            if (type == typeof(StoreClientListAppraisal))
                return AccessTools.Method(typeof(StoreClientListAppraisal), name, args);
            if (type == typeof(StoreClientManager))
                return AccessTools.Method(typeof(StoreClientManager), name, args);
            if (type == typeof(StoreEventManager))
                return AccessTools.Method(typeof(StoreEventManager), name, args);
            if (type == typeof(StoreReputation))
                return AccessTools.Method(typeof(StoreReputation), name, args);
            if (type == typeof(StoreStation))
                return AccessTools.Method(typeof(StoreStation), name, args);
            if (type == typeof(TagState))
                return AccessTools.Method(typeof(TagState), name, args);
            if (type == typeof(WoundPatch))
                return AccessTools.Method(typeof(WoundPatch), name, args);
            return null;
        }

        internal static FieldInfo LookupField(Type type, string name)
        {
            if (type == typeof(StoreStation))
                return AccessTools.Field(typeof(StoreStation), name);
            if (type == typeof(ModHook))
                return AccessTools.Field(typeof(ModHook), name);
            if (type == typeof(NegociationUIManager))
                return AccessTools.Field(typeof(NegociationUIManager), name);
            if (type == typeof(NetworkUpgrade))
                return AccessTools.Field(typeof(NetworkUpgrade), name);
            if (type == typeof(PlayerStore))
                return AccessTools.Field(typeof(PlayerStore), name);
            if (type == typeof(StoreClient))
                return AccessTools.Field(typeof(StoreClient), name);
            if (type == typeof(StoreClientManager))
                return AccessTools.Field(typeof(StoreClientManager), name);
            if (type == typeof(StoreService))
                return AccessTools.Field(typeof(StoreService), name);
            return null;
        }

        internal static PropertyInfo LookupProperty(Type type, string name)
        {
            if (type == typeof(GameItem))
                return AccessTools.Property(typeof(GameItem), name);
            if (type == typeof(GraphNodeStorage))
                return AccessTools.Property(typeof(GraphNodeStorage), name);
            if (type == typeof(GridShape))
                return AccessTools.Property(typeof(GridShape), name);
            if (type == typeof(MapUIManager))
                return AccessTools.Property(typeof(MapUIManager), name);
            return null;
        }
    }
}

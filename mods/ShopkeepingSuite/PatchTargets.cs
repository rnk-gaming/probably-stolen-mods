using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        internal static List<Target> Targets() => new[]
        {
            M("certificate_first", "ShowcaseHelper.GetDisplayCasePrediction",
            AccessTools.Method(typeof(ShowcaseHelper), "GetDisplayCasePrediction", Type.EmptyTypes),
                typeof(List<ValueTuple<string, int, string>>), true, typeof(CertificateFirst).GetMethod("Postfix",
                Any)),
            new Target
            {
                Feature = "appraisal_fill",
                Name = "InspectionUIManager.UpdateAppraisalPanel",
                Method = AccessTools.Method(typeof(InspectionUIManager), "UpdateAppraisalPanel", Type.EmptyTypes),
                Returns = typeof(void),
                Static = false,
                Prefix = true,
                Arguments = Type.EmptyTypes,
                Patch = typeof(AppraisalFill).GetMethod("Prefix", Any)
            },
            M("counterfeit_check", "InspectionUIManager.OpenInjectorConfrontPanel",
                AccessTools.Method(typeof(InspectionUIManager), "OpenInjectorConfrontPanel", new[] {
                typeof(GameItem) }), typeof(void), false, typeof(Counterfeit).GetMethod("Postfix", Any),
                    typeof(GameItem)),
            M("counterfeit_check", "InspectionUIManager.OpenCigaretteConfrontPanel",
                AccessTools.Method(typeof(InspectionUIManager), "OpenCigaretteConfrontPanel", new[] {
                typeof(GameItem) }), typeof(void), false, typeof(Counterfeit).GetMethod("Postfix", Any),
                    typeof(GameItem)),
            M("counterfeit_check", "InspectionUIManager.OpenStampConfrontPanel",
                AccessTools.Method(typeof(InspectionUIManager), "OpenStampConfrontPanel", new[] {
                typeof(GameItem) }), typeof(void), false, typeof(Counterfeit).GetMethod("Postfix", Any),
                    typeof(GameItem)),
            M("marks_data", "AnimalMarkHelper.GetMarkColor", AccessTools.Method(typeof(AnimalMarkHelper),
                "GetMarkColor", new[] { typeof(GameItem) }), typeof(Color? ), true,
                typeof(Marks).GetMethod("ColourPostfix", Any), typeof(GameItem)),
            M("marks_data", "GameItemElement.ValidateSelect", AccessTools.Method(typeof(GameItemElement),
                "ValidateSelect", new[] { typeof(bool) }), typeof(void), false, typeof(Marks).GetMethod("Paint",
                Any), typeof(bool)),
            M("mark_same_kind", "ItemMouseDragHandler.StartDrag", AccessTools.Method(typeof(ItemMouseDragHandler),
                "StartDrag", Type.EmptyTypes), typeof(void), false, typeof(ShopEventPatches).GetMethod("DragStart",
                Any)),
            M("mark_same_kind", "ItemMouseDragHandler.EndDrag", AccessTools.Method(typeof(ItemMouseDragHandler),
                "EndDrag", new[] { typeof(bool) }), typeof(void), false,
                typeof(ShopEventPatches).GetMethod("DragEnd", Any), typeof(bool)),
            M("mark_same_kind", "ItemMouseDragHandler.AbortDrag", AccessTools.Method(typeof(ItemMouseDragHandler),
                "AbortDrag", Type.EmptyTypes), typeof(void), false, typeof(ShopEventPatches).GetMethod("DragEnd", Any)),
            M("counter_patch", "StoreClientInstance.CreateClientInstance",
                AccessTools.Method(typeof(StoreClientInstance), "CreateClientInstance", new[] {
                typeof(StoreClient) }), typeof(StoreClientInstance), true,
                    typeof(ShopEventPatches).GetMethod("Arrived", Any), typeof(StoreClient)),
            M("wanted_data", "PlayerStore.SellItem", AccessTools.Method(typeof(PlayerStore), "SellItem", new[] {
                typeof(GameItem) }), typeof(void), false, typeof(ShopEventPatches).GetMethod("Sale", Any),
                typeof(GameItem)),
            M("wanted_data", "PlayerStore.BuyItem", AccessTools.Method(typeof(PlayerStore), "BuyItem", new[] {
                typeof(GameItem) }), typeof(void), false, typeof(ShopEventPatches).GetMethod("Sale", Any),
                typeof(GameItem))
        }.Concat(LedgerTargets()).Concat(CashTargets()).ToList();

        private static readonly MethodInfo beginPayment = typeof(DirectPayments).GetMethod("Begin", Any);
        private static readonly MethodInfo endPayment = typeof(DirectPayments).GetMethod("End", Any);

        private static IEnumerable<Target> LedgerTargets() => new[]
        {
            Payment("Dialogue.ExecuteEndAction", AccessTools.Method(typeof(Dialogue), "ExecuteEndAction",
                Type.EmptyTypes), beginPayment, endPayment),
            Payment("PlayerStore.BuyItem", AccessTools.Method(typeof(PlayerStore), "BuyItem",
                new[] { typeof(GameItem) }), beginPayment, endPayment, typeof(GameItem)),
            Payment("NegociationUIManager.OnWholesaleClick", AccessTools.Method(typeof(NegociationUIManager),
                "OnWholesaleClick", Type.EmptyTypes), beginPayment, endPayment),
            Payment("PlayerStore.PayMoney", AccessTools.Method(typeof(PlayerStore), "PayMoney",
                new[] { typeof(int), typeof(bool) }), typeof(DirectPayments).GetMethod("Before", Any),
                typeof(DirectPayments).GetMethod("After", Any), typeof(int), typeof(bool)),
            Payment("PlayerStore.ModCash", AccessTools.Method(typeof(PlayerStore), "ModCash",
                new[] { typeof(int), typeof(bool) }), typeof(ModCashPayments).GetMethod("Before", Any),
                typeof(ModCashPayments).GetMethod("After", Any), typeof(int), typeof(bool)),
            M("event.OnItemSold", "RunStats.OnItemSold", AccessTools.Method(typeof(RunStats), "OnItemSold", new[] {
                typeof(GameItem), typeof(int), typeof(int), typeof(StoreClient) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(GameItem), typeof(int), typeof(int),
                    typeof(StoreClient)),
            M("event.OnItemBought", "RunStats.OnItemBought", AccessTools.Method(typeof(RunStats), "OnItemBought",
                new[] { typeof(GameItem), typeof(int), typeof(StoreClient) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(GameItem), typeof(int), typeof(StoreClient)),
            M("event.OnServicePaid", "RunStats.OnServicePaid", AccessTools.Method(typeof(RunStats), "OnServicePaid",
                new[] { typeof(string), typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(string), typeof(int)),
            M("event.OnRentPaid", "RunStats.OnRentPaid", AccessTools.Method(typeof(RunStats), "OnRentPaid", new[] {
                typeof(int), typeof(int) }), typeof(void), true, typeof(ShopEventPatches).GetMethod("Money", Any),
                typeof(int), typeof(int)),
            M("event.OnMortgagePayment", "RunStats.OnMortgagePayment", AccessTools.Method(typeof(RunStats),
                "OnMortgagePayment", new[] { typeof(int), typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(int), typeof(int)),
            M("event.OnPermitBought", "RunStats.OnPermitBought", AccessTools.Method(typeof(RunStats),
                "OnPermitBought", new[] { typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(int)),
            M("event.OnPermitBribe", "RunStats.OnPermitBribe", AccessTools.Method(typeof(RunStats), "OnPermitBribe",
                new[] { typeof(int) }), typeof(void), true, typeof(ShopEventPatches).GetMethod("Money", Any),
                typeof(int)),
            M("event.OnInspectorBribe", "RunStats.OnInspectorBribe", AccessTools.Method(typeof(RunStats),
                "OnInspectorBribe", new[] { typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(int)),
            M("event.OnInspection", "RunStats.OnInspection", AccessTools.Method(typeof(RunStats), "OnInspection",
                new[] { typeof(bool), typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(bool), typeof(int)),
            M("event.OnBurglary", "RunStats.OnBurglary", AccessTools.Method(typeof(RunStats), "OnBurglary", new[] {
                typeof(int) }), typeof(void), true, typeof(ShopEventPatches).GetMethod("Money", Any), typeof(int)),
            M("event.OnWildUpgradeBought", "RunStats.OnWildUpgradeBought", AccessTools.Method(typeof(RunStats),
                "OnWildUpgradeBought", new[] { typeof(int) }), typeof(void), true,
                typeof(ShopEventPatches).GetMethod("Money", Any), typeof(int))
        };
        private static Target Payment(string name, MethodInfo method, MethodInfo prefix, MethodInfo finalizer,
            params Type[] args)
        {
            var target = M("direct_payments", name, method, typeof(void), false, prefix, args);
            target.Prefix = true;
            target.Finalizer = finalizer;
            return target;
        }

        internal static List<Target> Helpers() => ChipHelpers().Concat(OtherHelpers()).ToList();

        private static IEnumerable<Target> ChipHelpers() => new[]
        {
            M("chip_data", "GameItem.identifier", typeof(GameItem).GetProperty("identifier",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(string), false, null),
            M("chip_data", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("chip_data", "GeneralHelper.IsItemEffectivelyOwned", AccessTools.Method(typeof(GeneralHelper),
                "IsItemEffectivelyOwned", new[] { typeof(GameItem) }), typeof(bool), true, null, typeof(GameItem)),
            M("chip_data", "HiddenStashHelper.GetParkedItems", typeof(HiddenStashHelper).GetMethod("GetParkedItems",
                Type.EmptyTypes), typeof(List<GameItem>), true, null),
            M("chip_data", "GraphNodeStorage.children", typeof(GraphNodeStorage).GetProperty("children",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(List<GraphNodeStorage>), false,
                null)
        };

        private static IEnumerable<Target> OtherHelpers() => new[]
        {
            Search("GraphUtils.FindChildrenType", SearchChildren(), typeof(List<GameItem>), true,
            typeof(GraphNodeStorage), typeof(Func<GameItem, bool>), typeof(Func<GameItem, bool>)),
            M("mark_wanted_inside", "GraphNodeStorage.children", typeof(GraphNodeStorage).GetProperty("children",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(List<GraphNodeStorage>), false,
                null),
            Search("GameItem.parentInventory", typeof(GameItem).GetProperty("parentInventory",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(GameInventory), false),
            Search("GameInventory.GetParentItem", typeof(GameInventory).GetMethod("GetParentItem",
                BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), typeof(GameItem), false),
            Search("GameItem.identifier", typeof(GameItem).GetProperty("identifier",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(string), false),
            M("price_data", "StoreEventManager.GetActiveEvents", AccessTools.Method(typeof(StoreEventManager),
                "GetActiveEvents", Type.EmptyTypes), typeof(List<StoreEvent>), false, null),
            M("price_data", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("price_data", "GameItem.identifier", typeof(GameItem).GetProperty("identifier",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(string), false, null),
            M("price_data", "StoreStation.GetDayCounter", AccessTools.Method(typeof(StoreStation), "GetDayCounter",
                Type.EmptyTypes), typeof(int), true, null),
            M("service_names", "StoreService.FindServiceByID", ServiceFind, typeof(StoreService), true, null,
                typeof(string)),
            M("service_names", "LocHelper.GetLocalizedUI", AccessTools.Method(typeof(LocHelper), "GetLocalizedUI",
                new[] { typeof(string), typeof(object[]) }), typeof(string), true, null,
                typeof(string), typeof(object[])),
            M("reputation_feed", "StoreReputation.GetReputationExact", AccessTools.Method(typeof(StoreReputation),
                "GetReputationExact", Type.EmptyTypes), typeof(double), false, null),
            M("reputation_feed", "StoreReputation.GetFactionNameByID", AccessTools.Method(typeof(StoreReputation),
                "GetFactionNameByID", new[] { typeof(string) }), typeof(string), true, null, typeof(string)),
            M("reputation_feed", "ReputationUIManager.Notify", AccessTools.Method(typeof(ReputationUIManager),
                "Notify", new[] { typeof(string), typeof(string) }), typeof(void), false, null, typeof(string),
                typeof(string)),
            M("appraisal_fill", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("appraisal_fill", "AppraisalHelper.GetCorrectBaseValue", AccessTools.Method(typeof(AppraisalHelper),
                "GetCorrectBaseValue", new[] { typeof(GameItem) }), typeof(int), true, null, typeof(GameItem)),
            M("appraisal_fill", "GameItem.GetTagReadonly", AccessTools.Method(typeof(GameItem), "GetTagReadonly",
                new[] { typeof(string) }), typeof(TagState), false, null, typeof(string)),
            M("appraisal_fill", "TagState.GetInt", AccessTools.Method(typeof(TagState), "GetInt", Type.EmptyTypes),
                typeof(int), false, null),
            M("appraisal_fill", "GameItem.ModifyTag", AccessTools.Method(typeof(GameItem), "ModifyTag", new[] {
                typeof(string), typeof(Action<TagState>), typeof(bool) }), typeof(GameItem), false, null,
                typeof(string), typeof(Action<TagState>), typeof(bool)),
            M("appraisal_fill", "TagState.Enable", AccessTools.Method(typeof(TagState), "Enable", Type.EmptyTypes),
                typeof(TagState), false, null),
            M("appraisal_fill", "TagState.SetInt", AccessTools.Method(typeof(TagState), "SetInt", new[] {
                typeof(int) }), typeof(TagState), false, null, typeof(int)),
            M("counterfeit_check", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("counterfeit_check", "RenderHandler.GetColorFromPalette", AccessTools.Method(typeof(RenderHandler),
                "GetColorFromPalette", new[] { typeof(RenderHandler.ColorPalette) }), typeof(Color32), true, null,
                typeof(RenderHandler.ColorPalette)),
            M("marks_data", "GameItemElement.ValidateSelect", AccessTools.Method(typeof(GameItemElement),
                "ValidateSelect", new[] { typeof(bool) }), typeof(void), false, null, typeof(bool)),
            M("marks_data", "GameItemElement.IsDestroyed", AccessTools.Method(typeof(GameItemElement),
                "IsDestroyed", Type.EmptyTypes), typeof(bool), false, null),
            M("marks_data", "RenderHandler.GetColorFromPalette", AccessTools.Method(typeof(RenderHandler),
                "GetColorFromPalette", new[] { typeof(RenderHandler.ColorPalette) }), typeof(Color32), true, null,
                typeof(RenderHandler.ColorPalette)),
            M("risk_data", "ContrabandHelper.IsFlaggableItem", AccessTools.Method(typeof(ContrabandHelper),
                "IsFlaggableItem", new[] { typeof(GameItem) }), typeof(bool), true, null, typeof(GameItem)),
            M("ownership_data", "GeneralHelper.IsItemOwned", AccessTools.Method(typeof(GeneralHelper),
                "IsItemOwned", new[] { typeof(GameItem) }), typeof(bool), true, null, typeof(GameItem)),
            M("mark_risk", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("mark_inspection", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("tooltip_risk", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("tooltip_appraisal", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("tooltip_transmitter", "GameItem.identifier", typeof(GameItem).GetProperty("identifier",
                BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod(), typeof(string), false, null),
            M("tooltip_transmitter", "GameItem.IsTag", AccessTools.Method(typeof(GameItem), "IsTag", new[] {
                typeof(string) }), typeof(bool), false, null, typeof(string)),
            M("tooltip_transmitter", "GameItem.GetTagReadonly", AccessTools.Method(typeof(GameItem),
                "GetTagReadonly", new[] { typeof(string) }), typeof(TagState), false, null, typeof(string)),
            M("tooltip_transmitter", "TagState.GetString", AccessTools.Method(typeof(TagState), "GetString",
                Type.EmptyTypes), typeof(string), false, null),
            M("tooltip_transmitter", "StoreReputation.GetFactionNameByID", AccessTools.Method(typeof(StoreReputation),
                "GetFactionNameByID", new[] { typeof(string) }), typeof(string), true, null, typeof(string)),
            M("shop_data", "PlayerStore.FindAllItem", AccessTools.Method(typeof(PlayerStore), "FindAllItem", new[] {
                typeof(bool) }), typeof(List<GameItem>), false, null, typeof(bool)),
            M("shop_data", "GameItemElement.IsDestroyed", AccessTools.Method(typeof(GameItemElement), "IsDestroyed",
                Type.EmptyTypes), typeof(bool), false, null),
            M("risk_data", "GameItem.GetTagReadonly", AccessTools.Method(typeof(GameItem), "GetTagReadonly", new[] {
                typeof(string) }), typeof(TagState), false, null, typeof(string)),
            M("risk_data", "TagState.GetInt", AccessTools.Method(typeof(TagState), "GetInt", Type.EmptyTypes),
                typeof(int), false, null),
            M("risk_data", "TagState.GetString", AccessTools.Method(typeof(TagState), "GetString", Type.EmptyTypes),
                typeof(string), false, null),
            M("wanted_data", "StoreClient.IsClientBuyingThisItem", AccessTools.Method(typeof(StoreClient),
                "IsClientBuyingThisItem", new[] { typeof(GameItem) }), typeof(bool), false, null, typeof(GameItem)),
            M("wanted_data", "GameItem.GetNegociatedValue", AccessTools.Method(typeof(GameItem),
                "GetNegociatedValue", Type.EmptyTypes), typeof(long), false, null),
            M("customer_data", "StoreClient.GetBudget", AccessTools.Method(typeof(StoreClient), "GetBudget",
                Type.EmptyTypes), typeof(int), false, null),
            M("customer_data", "StoreClientInstance.GetClientBlueprint",
                AccessTools.Method(typeof(StoreClientInstance), "GetClientBlueprint", Type.EmptyTypes),
                typeof(StoreClient), false, null),
            M("tooltip_appraisal", "AppraisalHelper.GetCorrectBaseValue",
                AccessTools.Method(typeof(AppraisalHelper), "GetCorrectBaseValue", new[] { typeof(GameItem) }),
                typeof(int), true, null, typeof(GameItem)),
            M("ledger_data", "StoreStation.GetDayCounter", AccessTools.Method(typeof(StoreStation), "GetDayCounter",
                Type.EmptyTypes), typeof(int), true, null),
            M("ledger_data", "ModHelper.GetModData", AccessTools.Method(typeof(ModHelper), "GetModData", new[] {
                typeof(string), typeof(string), typeof(string) }), typeof(string), true, null, typeof(string),
                typeof(string), typeof(string)),
            M("ledger_data", "ModHelper.SetModData", AccessTools.Method(typeof(ModHelper), "SetModData", new[] {
                typeof(string), typeof(string), typeof(string) }), typeof(void), true, null, typeof(string),
                typeof(string), typeof(string)),
            M("standing_data", "StoreReputation.GetReputationExact", AccessTools.Method(typeof(StoreReputation),
                "GetReputationExact", Type.EmptyTypes), typeof(double), false, null),
            M("standing_data", "StoreReputation.GetReputation", AccessTools.Method(typeof(StoreReputation),
                "GetReputation", Type.EmptyTypes), typeof(int), false, null),
            M("standing_data", "StoreReputation.GetReputationStatus", AccessTools.Method(typeof(StoreReputation),
                "GetReputationStatus", new[] { typeof(int) }), typeof(string), true, null, typeof(int)),
            M("window", "CustomUIManager.Window", AccessTools.Method(typeof(CustomUIManager), "Window", new[] {
                typeof(string), typeof(string), typeof(string) }), typeof(CustomUIBuilder), true, null,
                typeof(string), typeof(string), typeof(string)),
            M("window", "CustomUIManager.GetWindow", AccessTools.Method(typeof(CustomUIManager), "GetWindow",
                new[] { typeof(string) }), typeof(CustomUIWindow), false, null, typeof(string)),
            M("window", "CustomUIManager.CloseWindow", AccessTools.Method(typeof(CustomUIManager), "CloseWindow",
                new[] { typeof(string) }), typeof(void), false, null, typeof(string)),
            M("window", "CustomUIBuilder.SetSize", AccessTools.Method(typeof(CustomUIBuilder), "SetSize", new[] {
                typeof(float), typeof(float) }), typeof(CustomUIBuilder), false, null, typeof(float), typeof(float)),
            M("window", "CustomUIBuilder.Center", AccessTools.Method(typeof(CustomUIBuilder), "Center",
                Type.EmptyTypes), typeof(CustomUIBuilder), false, null),
            M("window", "CustomUIBuilder.SetDraggable", AccessTools.Method(typeof(CustomUIBuilder), "SetDraggable",
                new[] { typeof(bool) }), typeof(CustomUIBuilder), false, null, typeof(bool)),
            M("window", "CustomUIBuilder.BeginRow", AccessTools.Method(typeof(CustomUIBuilder), "BeginRow", new[] {
                typeof(float), typeof(TextAnchor) }), typeof(CustomUIBuilder), false, null, typeof(float),
                typeof(TextAnchor)),
            M("window", "CustomUIBuilder.AddButton", AccessTools.Method(typeof(CustomUIBuilder), "AddButton",
                new[] { typeof(string), typeof(Action), typeof(string) }), typeof(CustomUIBuilder), false, null,
                typeof(string), typeof(Action), typeof(string)),
            M("window", "CustomUIBuilder.BeginScroll", AccessTools.Method(typeof(CustomUIBuilder), "BeginScroll",
                new[] { typeof(float) }), typeof(CustomUIBuilder), false, null, typeof(float)),
            M("window", "CustomUIBuilder.AddLabel", AccessTools.Method(typeof(CustomUIBuilder), "AddLabel", new[] {
                typeof(string), typeof(string) }), typeof(CustomUIBuilder), false, null, typeof(string),
                typeof(string)),
            M("window", "CustomUIBuilder.End", AccessTools.Method(typeof(CustomUIBuilder), "End", Type.EmptyTypes),
                typeof(CustomUIBuilder), false, null),
            M("window", "CustomUIBuilder.AddCloseButton", AccessTools.Method(typeof(CustomUIBuilder),
                "AddCloseButton", new[] { typeof(Action), typeof(string) }), typeof(CustomUIBuilder), false, null,
                typeof(Action), typeof(string)),
            M("window", "CustomUIBuilder.Show", AccessTools.Method(typeof(CustomUIBuilder), "Show",
                Type.EmptyTypes), typeof(CustomUIWindow), false, null),
            M("localisation", "ModHelper.GetLocalized", AccessTools.Method(typeof(ModHelper), "GetLocalized",
                new[] { typeof(string), typeof(string), typeof(object[]) }), typeof(string), true, null,
                typeof(string), typeof(string), typeof(object[])),
            M("key_data", "ModHelper.AddGameOptionKeyBind", AccessTools.Method(typeof(ModHelper),
                "AddGameOptionKeyBind", new[] { typeof(string), typeof(string), typeof(string),
                typeof(Func<string>), typeof(Func<KeyCode>), typeof(Action<KeyCode>), typeof(Func<string>) }),
                    typeof(void), true, null, typeof(string), typeof(string), typeof(string), typeof(Func<string>),
                    typeof(Func<KeyCode>), typeof(Action<KeyCode>), typeof(Func<string>)),
            M("runtime", "ModHelper.StartCoroutine", AccessTools.Method(typeof(ModHelper), "StartCoroutine", new[] {
                typeof(string), typeof(System.Collections.IEnumerator) }), typeof(Coroutine), true, null,
                typeof(string), typeof(System.Collections.IEnumerator)),
            M("runtime", "ModHelper.StopAllCoroutines", AccessTools.Method(typeof(ModHelper), "StopAllCoroutines",
                new[] { typeof(string) }), typeof(void), true, null, typeof(string))
        };
        private static Target Search(string name, MethodInfo method, Type returns, bool isStatic, params Type[] args)
        {
            Target target = M("mark_inspection", name, method, returns, isStatic, null, args);
            target.SearchTraversal = true;
            return target;
        }

        private static MethodInfo SearchChildren()
        {
            // Resolve safely before any traversal. Ambiguous overloads also mean fallback.
            MethodInfo[] methods = typeof(GraphUtils).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m
                => m.Name == "FindChildrenType" && m.IsGenericMethodDefinition
                && m.GetGenericArguments().Length == 1).ToArray();
            if (methods.Length != 1)
                return null;
            try
            {
                return methods[0].MakeGenericMethod(typeof(GameItem));
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

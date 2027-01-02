using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        private static readonly FieldInfo playerCash = typeof(PlayerStore).GetField("playerCash", PublicInstance);

        internal static void VerifyFields()
        {
            F("direct_payments", "PlayerStore.playerCash", playerCash, typeof(int));
            try
            {
                Reject("hands_home", HandsShapes.MissingAll());
            }
            catch (Exception error)
            {
                Reject("hands_home", error.Message, FaultReason("HandsShapes.MissingAll", error));
            }

            try
            {
                Reject("price_data", MissingPrice());
            }
            catch (Exception error)
            {
                Reject("price_data", error.Message, FaultReason(nameof(MissingPrice), error));
            }

            Reject("service_names", MissingPublicTabletField(ServiceDisplayName, typeof(string)));
            try
            {
                Reject("tablet_feed", MissingTablet());
            }
            catch (Exception error)
            {
                Reject("tablet_feed", error.Message, FaultReason(nameof(MissingTablet), error));
            }

            VerifyReputationFields();
            VerifyInspectionFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            VerifyMarkFields();
            VerifyCustomerFields();
            VerifyInventoryWindowFields();
        }

        private static void VerifyInventoryWindowFields()
        {
            S("sale_data", "EmporiumEntry.Instance", typeof(EmporiumEntry).GetField("Instance", Any),
            typeof(EmporiumEntry).GetProperty("Instance", Any), typeof(EmporiumEntry));
            P("sale_data", "EmporiumEntry.invElement", typeof(EmporiumEntry).GetProperty("invElement", Any),
                typeof(GameGridInventory));
            P("sale_data", "EmporiumEntry.backInvinvElement", typeof(EmporiumEntry).GetProperty("backInvinvElement",
                Any), typeof(GameGridInventory));
            P("sale_data", "EmporiumEntry.backInvinvElementCounter",
                typeof(EmporiumEntry).GetProperty("backInvinvElementCounter", Any), typeof(GameGridInventory));
            P("sale_data", "EmporiumEntry.showcaseElement", typeof(EmporiumEntry).GetProperty("showcaseElement",
                Any), typeof(GameGridInventory));
            P("sale_data", "GraphNodeStorage.children", typeof(GraphNodeStorage).GetProperty("children", Any),
                typeof(List<GraphNodeStorage>));
            P("shop_data", "GraphNodeStorage.children", typeof(GraphNodeStorage).GetProperty("children", Any),
                typeof(List<GraphNodeStorage>));
            P("shop_data", "GameItem.identifier", typeof(GameItem).GetProperty("identifier", Any), typeof(string));
            P("window", "CustomUIWindow.IsAlive", typeof(CustomUIWindow).GetProperty("IsAlive", Any), typeof(bool));
            P("window", "CustomUIWindow.IsVisible", typeof(CustomUIWindow).GetProperty("IsVisible", Any), typeof(bool));
            P("key_data", "KeyBindHelper.SuppressHotkeys", typeof(KeyBindHelper).GetProperty("SuppressHotkeys",
                Any), typeof(bool), true);
        }

        private static void VerifyCustomerFields()
        {
            P("wanted_data", "GameItem.unitCount", typeof(GameItem).GetProperty("unitCount", Any), typeof(int));
            P("wanted_data", "GameItem.unitValue", typeof(GameItem).GetProperty("unitValue", Any), typeof(long));
            F("mark_same_kind", "ItemMouseDragHandler.currentItem",
                typeof(ItemMouseDragHandler).GetField("currentItem", DragFlags), typeof(GameItemElement));
            P("mark_same_kind", "GameItem.parentInventory", typeof(GameItem).GetProperty("parentInventory", Any),
                typeof(GameInventory));
            F("mark_same_kind", "ItemMouseDragHandler.current", typeof(ItemMouseDragHandler).GetField("current",
                Any), typeof(ItemMouseDragHandler), true);
            F("customer_data", "PlayerStore.currentClientInstance",
                typeof(PlayerStore).GetField("currentClientInstance", Any), typeof(StoreClientInstance));
            F("customer_data", "StoreClient.isSecurity", typeof(StoreClient).GetField("isSecurity", Any), typeof(bool));
            F("customer_data", "StoreClient.clientIntent", typeof(StoreClient).GetField("clientIntent", PublicInstance),
                typeof(StoreClient.ClientIntent));
            F("cash.Information", "StoreClient.serviceCost",
                typeof(StoreClient).GetField("serviceCost", PublicInstance), typeof(int));
            F("customer_data", "StoreClient.useClientBudget", typeof(StoreClient).GetField("useClientBudget", Any),
                typeof(bool));
            F("wanted_data", "StoreClient.useClientBudget", typeof(StoreClient).GetField("useClientBudget", Any),
                typeof(bool));
            F("customer_data", "StoreClient.displayName", typeof(StoreClient).GetField("displayName", Any),
                typeof(string));
            var identifier = typeof(StoreClient).GetField("identifier", PublicInstance);
            F("customer_data", "StoreClient.identifier", identifier, typeof(string));
            F("event.OnItemSold", "StoreClient.identifier", identifier, typeof(string));
            F("customer_data", "StoreClient.clientFaction", typeof(StoreClient).GetField("clientFaction", Any),
                typeof(string));
            F("standing_data", "PlayerStore.storeReputations", typeof(PlayerStore).GetField("storeReputations",
                BindingFlags.Public | BindingFlags.Instance), typeof(List<StoreReputation>));
            F("standing_data", "StoreReputation.factionId", typeof(StoreReputation).GetField("factionId",
                BindingFlags.Public | BindingFlags.Instance), typeof(string));
            F("standing_data", "StoreReputation.factionDisplay", typeof(StoreReputation).GetField("factionDisplay",
                BindingFlags.Public | BindingFlags.Instance), typeof(string));
            P("location_data", "MapUIManager.isOutside", typeof(MapUIManager).GetProperty("isOutside", Any),
                typeof(bool));
        }

        private static void VerifyMarkFields()
        {
            FieldInfo background = AccessTools.Field(typeof(GameItemElement), "background");
            if (background != null)
                F("marks_data", "GameItemElement.background", background, typeof(TreeNodeRender));
            else
                P("marks_data", "GameItemElement.background", AccessTools.Property(typeof(GameItemElement),
                "background"), typeof(TreeNodeRender));
            FieldInfo image = AccessTools.Field(typeof(TreeNodeRender), "image");
            if (image != null)
                F("marks_data", "TreeNodeRender.image", image, typeof(UnityEngine.UI.Image));
            else
                P("marks_data", "TreeNodeRender.image", AccessTools.Property(typeof(TreeNodeRender), "image"),
                typeof(UnityEngine.UI.Image));
            F("marks_data", "PlayerStore.storeState", typeof(PlayerStore).GetField("storeState",
                BindingFlags.Public | BindingFlags.Instance), typeof(PlayerStore.StoreState));
            foreach (string feature in new[]
            {
                "runtime",
                "direct_payments",
                "customer_data",
                "shop_data",
                "standing_data",
                "marks_data"
            }

            )
            {
                S(feature, "PlayerStore.HasInstance", typeof(PlayerStore).GetField("HasInstance", Any),
                typeof(PlayerStore).GetProperty("HasInstance", Any), typeof(bool));
                if (feature != "runtime")
                    S(feature, "PlayerStore.Instance", typeof(PlayerStore).GetField("Instance", Any),
                    typeof(PlayerStore).GetProperty("Instance", Any), typeof(PlayerStore));
            }

            S("location_data", "MapUIManager.Instance", typeof(MapUIManager).GetField("Instance", Any),
                typeof(MapUIManager).GetProperty("Instance", Any), typeof(MapUIManager));
            S("window", "CustomUIManager.Instance", typeof(CustomUIManager).GetField("Instance", Any),
                typeof(CustomUIManager).GetProperty("Instance", Any), typeof(CustomUIManager));
            F("window", "CustomUIManager.LAYER_PAPER", typeof(CustomUIManager).GetField("LAYER_PAPER", Any),
                typeof(string), true);
        }

        private static void VerifyInspectionFields(BindingFlags singleton)
        {
            S("appraisal_fill", "InspectionUIManager.Instance", typeof(InspectionUIManager).GetField("Instance",
            Any), typeof(InspectionUIManager).GetProperty("Instance", Any), typeof(InspectionUIManager));
            F("appraisal_fill", "InspectionUIManager.appraisalPanel",
                typeof(InspectionUIManager).GetField("appraisalPanel", BindingFlags.Public | BindingFlags.Instance),
                typeof(GameObject));
            F("appraisal_fill", "InspectionUIManager.currentInspectingItem",
                typeof(InspectionUIManager).GetField("currentInspectingItem",
                BindingFlags.Public | BindingFlags.Instance), typeof(GameItem));
            F("appraisal_fill", "InspectionUIManager.isEditingAppraisalField",
                typeof(InspectionUIManager).GetField("isEditingAppraisalField",
                BindingFlags.Public | BindingFlags.Instance), typeof(bool));
            F("counterfeit_check", "InspectionUIManager.confrontPanel",
                typeof(InspectionUIManager).GetField("confrontPanel", BindingFlags.Public | BindingFlags.Instance),
                typeof(GameObject));
            S("counterfeit_check", "InspectionUIManager.Instance", typeof(InspectionUIManager).GetField("Instance",
                singleton), typeof(InspectionUIManager).GetProperty("Instance", singleton),
                typeof(InspectionUIManager));
            F("counterfeit_check", "InspectionUIManager.panel", InspectionPanel(), typeof(GameObject));
            F("counterfeit_check", "InspectionUIManager.currentInspectingItem", InspectionItem(), typeof(GameItem));
            F("counterfeit_check", "InspectionUIManager.confrontTitleTMP",
                typeof(InspectionUIManager).GetField("confrontTitleTMP",
                BindingFlags.Public | BindingFlags.Instance), typeof(TMPro.TextMeshProUGUI));
        }

        private static void VerifyReputationFields()
        {
            F("reputation_feed", "PlayerStore.storeReputations", ReputationListField(), typeof(List<StoreReputation>));
            F("reputation_feed", "StoreReputation.factionId", ReputationIdField(), typeof(string));
            const BindingFlags singleton = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            S("reputation_feed", "PlayerStore.HasInstance", typeof(PlayerStore).GetField("HasInstance", singleton),
                typeof(PlayerStore).GetProperty("HasInstance", singleton), typeof(bool));
            S("reputation_feed", "PlayerStore.Instance", typeof(PlayerStore).GetField("Instance", singleton),
                typeof(PlayerStore).GetProperty("Instance", singleton), typeof(PlayerStore));
            S("reputation_feed", "ReputationUIManager.Instance", typeof(ReputationUIManager).GetField("Instance",
                singleton), typeof(ReputationUIManager).GetProperty("Instance", singleton),
                typeof(ReputationUIManager));
        }
    }
}

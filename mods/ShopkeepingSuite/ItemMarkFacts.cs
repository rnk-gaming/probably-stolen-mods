using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal static partial class Marks
    {
        internal static Func<bool> Outside = () => MapUIManager.Instance != null && MapUIManager.Instance.isOutside;
        internal static bool ReallyOutside(bool live = false) => Settings.On("location_data")
            && (live ? Outside() : OutsideShop);
        internal static Func<bool> StoreClosed = () => PlayerStore.Instance.storeState
            == PlayerStore.StoreState.CLOSED;
        internal static Func<StoreClient> Current = () => PlayerStore.HasInstance
            && PlayerStore.Instance.currentClientInstance != null
            ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
        internal static Func<GameItem, bool> Owned = item => GeneralHelper.IsItemOwned(item);
        internal static Func<GameItem, string, bool> Tag = (item, tag) => item.IsTag(tag);
        internal static Func<GameItem, bool> Flaggable = item => ContrabandHelper.IsFlaggableItem(item);
        internal static Func<GameItem, string, int> IntTag = (item, tag) => item.GetTagReadonly(tag).GetInt();
        internal static Func<GameItem, string, string> StringTag = (item, tag) => item.GetTagReadonly(tag).GetString();
        internal static Func<GameItem, int> Appraise = item => AppraisalHelper.GetCorrectBaseValue(item);
        internal static Func<GraphNodeStorage, IEnumerable<GraphNodeStorage>> Children = node => node.children;
        internal static Func<GameItem, GameInventory> ParentInventory = item => item.parentInventory;
        internal static Func<GameItem, bool, ItemFacts> ReadFacts = Facts;
        internal static ItemFacts Facts(GameItem item, bool tooltip)
        {
            bool outside = ReallyOutside(tooltip);
            if (item == null || !Settings.On("location_data") || (!tooltip && Hidden)
                || !Settings.On("enabled") || !Settings.On("ownership_data"))
                return tooltip ? new ItemFacts
                {
                    Outside = outside
                }

                : null;
            StoreClient client = Settings.On("customer_data") ? (tooltip ? Current() : Client) : null;
            bool buyer = client != null && (tooltip ? IsBuyer(client) : Buyer);
            if (outside)
                return ReadOutsideFacts(item, tooltip, client, buyer);
            bool security = client != null && (tooltip ? client.isSecurity : Security);
            bool same = sorting.Contains(item), owned = Owned(item);
            if (!tooltip && ShutterClosed && !owned)
                return null;
            bool preview = SearchPreview.Value && !security;
            if (!tooltip && ShutterClosed)
            {
                security = buyer = false;
                preview = SearchPreview.Value;
            }
            return ReadCoreFacts(item, tooltip, same, owned, client, security, buyer, preview);
        }

        private static ItemFacts ReadOutsideFacts(GameItem item, bool tooltip, StoreClient client, bool buyer)
        {
            if (!Rules.WantedOutside(buyer, Settings.RuleEnabled)
                || !Settings.On(tooltip ? "tooltip_wanted" : "mark_wanted"))
                return tooltip ? new ItemFacts { Outside = true } : null;
            var facts = new ItemFacts { Outside = true, Buyer = buyer, Owned = Owned(item) };
            if (!facts.Owned)
                return tooltip ? facts : null;
            facts.Demand = Wanted.Get(client, item);
            if ((tooltip || facts.Demand == 0) && Settings.On("mark_wanted") && Settings.On("mark_wanted_inside"))
            {
                WantedContents inside = WantedInside.Get(item, client, buyer);
                facts.WantedCount = inside.Count;
                facts.InsideDemand = inside.Demand;
            }

            return tooltip || facts.Demand > 0 || facts.InsideDemand > 0 ? facts : null;
        }

        private static ItemFacts ReadCoreFacts(GameItem item, bool tooltip, bool same, bool owned,
            StoreClient client, bool security, bool buyer, bool preview)
        {
            bool stolen = false, contraband = false, flaggable = false, concealed = false;
            int demand = 0, inspectionCount = 0, wantedCount = 0, insideDemand = 0;
            if ((!owned && Settings.On(tooltip ? "tooltip_risk" : "mark_risk"))
                || (owned && (security || preview) && Settings.On("mark_inspection")))
            {
                stolen = Tag(item, "STOLEN_TAG");
                contraband = Tag(item, "CONTRABAND_ITEM_TAG");
                flaggable = Flaggable(item);
                if (owned && (security || preview) && Settings.On("mark_inspection"))
                {
                    InspectionAnswer inspection = InspectionSearch.Get(item, client, security || preview);
                    concealed = !inspection.Found;
                    inspectionCount = inspection.Holds;
                }
            }

            if (owned && buyer && Settings.On("wanted_data") && Settings.On(tooltip ? "tooltip_wanted"
                : "mark_wanted") && (tooltip || !(same && Settings.On("mark_same_kind")) && !(security
                && (flaggable && !concealed || inspectionCount > 0) && Settings.On("mark_inspection"))))
            {
                demand = Wanted.Get(client, item);
                if ((tooltip || demand == 0) && Settings.On("mark_wanted") && Settings.On("mark_wanted_inside"))
                {
                    WantedContents inside = WantedInside.Get(item, client, buyer);
                    wantedCount = inside.Count;
                    insideDemand = inside.Demand;
                }
            }

            if (!tooltip && !(same && Settings.On("mark_same_kind")) && !(!owned && Settings.On("mark_risk")
                && (stolen || contraband)) && !(owned && (security || preview) && Settings.On("mark_inspection")
                && (flaggable && !concealed || inspectionCount > 0)) && demand == 0 && insideDemand == 0)
                return null;
            var f = new ItemFacts
            {
                Same = same,
                Owned = owned,
                Security = security,
                Preview = preview,
                Buyer = buyer,
                Stolen = stolen,
                Contraband = contraband,
                Flaggable = flaggable,
                Concealed = concealed,
                Demand = demand,
                InspectionCount = inspectionCount,
                WantedCount = wantedCount,
                InsideDemand = insideDemand
            };
            if (tooltip)
                ReadTooltipDetails(f, item, client);
            return f;
        }

        private static void ReadTooltipDetails(ItemFacts f, GameItem item, StoreClient client)
        {
            if (!f.Owned)
            {
                if (f.Stolen)
                    f.Heat = IntTag(item, "STOLEN_VALUE_INT");
                if (f.Contraband)
                    f.Level = StringTag(item, "CONTRABAND_LEVEL");
            }

            if (Settings.On("tooltip_appraisal") && client != null
                && client.clientIntent == StoreClient.ClientIntent.APPRAISAL_SERVICE)
            {
                f.Appraiser = true;
                f.AppraisalItem = Tag(item, "APPRAISAL_ITEM");
                if (f.AppraisalItem)
                    f.Appraisal = Appraise(item);
            }
        }
    }
}

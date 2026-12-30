using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using LocalMods;

namespace Perks
{
    // Replaceable game reads keep the rules and patch failure paths testable offline.
    internal static partial class Runtime
    {
        internal static Func<string, bool> Selected = id => ModHelper.IsStartingPerkActive(id);
        internal static Func<bool> Master = () => PerkMod.Enabled == null || PerkMod.Enabled.Value;
        internal static Func<int> Today = () => StoreStation.GetDayCounter();
        internal static Func<string, string> Read = key => ModHelper.GetModData(PerkMod.Id, key, "");
        internal static Action<string, string> Write = (key, text) => ModHelper.SetModData(PerkMod.Id, key, text);
        internal static Action<string> Log = text => Debug.Log(text);
        internal static Func<StoreClient> Counter = () => PlayerStore.Instance == null
            || PlayerStore.Instance.currentClientInstance == null
                ? null : PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
        internal static Func<bool> InShop = () => MapUIManager.Instance == null || !MapUIManager.Instance.isOutside;
        internal static Func<int> Cash = () => PlayerStore.Instance.playerCash;
        internal static Action<int> SetCash = value => PlayerStore.Instance.playerCash = value;
        internal static Action<int> AppraisalCash = value => PlayerStore.Instance.ModCash(value, false);
        internal static Func<int> StartingDay = () => PlayerStore.Instance.startingDay;
        internal static Func<string> RunId = () => PlayerStore.Instance.runID;
        internal static Func<string, int> VisitCount = id => StoreClientManager.GetCustomerTotalVisitedCount(id);
        internal static Func<int, bool> Roll = percent => RNG.Roll(percent);
        internal static readonly Dictionary<string, string> Unavailable = new Dictionary<string, string>();
        internal static readonly HashSet<string> Registered = new HashSet<string>();
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Action<string> say = Say;
        private static readonly Action<string, Exception> fault = Fault;

        // Only ids are cached: selections and settings remain live reads on every call.
        private static readonly Dictionary<string, string> perkIds = BuildPerkIds();
        private static Dictionary<string, string> BuildPerkIds()
        {
            var result = new Dictionary<string, string>();
            foreach (Definition entry in Catalogue.All)
                result.Add(entry.Slug, entry.Id);
            return result;
        }

        internal static bool Active(string slug) => Master() && !Unavailable.ContainsKey(slug)
            && Selected(perkIds.TryGetValue(slug, out string id) ? id : "rnk.perks." + slug);
        internal static int Week => Rules.Week(Today(), StartingDay());
        internal static bool Ordinary(StoreClient client) => client != null
            && Rules.Ordinary(client.CanReturn, client.isSecurity, client.isWanted,
                client.eventSourceId, client.identifier);
        internal static bool Buyer(StoreClient client) => Ordinary(client)
            && client.clientIntent == StoreClient.ClientIntent.BUY;
        internal static bool Supplier(StoreClient client) => Ordinary(client)
            && client.clientIntent == StoreClient.ClientIntent.SELL;
        internal static bool Stored(string key, int value) =>
            int.TryParse(Read(key), out int stored) && stored == value;
        internal static void Remember(string key, int value) =>
            Write(key, value.ToString(CultureInfo.InvariantCulture));

        internal static void Say(string text)
        {
            try
            { Log("[Perks] " + text); }
            catch { }
        }

        internal static void Report(string key, string text) => FaultGuard.Report(reported, key, text, say);

        internal static void Fault(string where, Exception error)
        {
            string key = "fault:" + where;
            FaultGuard.Count(key, error);
            try
            {
                Report(key, "fault in " + where + "; the game's own behaviour stands. "
                    + error.GetType().Name + ": " + error.Message);
            }
            catch { }
        }

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);

        internal static void Reset()
        {
            Trade.Reset();
            Customers.Reset();
        }
    }
}

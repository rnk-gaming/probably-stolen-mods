using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace AutoBottler
{
    internal static class JacksonStock
    {
        private const string Owner = BottlerMod.Id + ".jackson";
        // The game offers a machine the player already owns on a quarter of Dr. Jackson's visits.
        internal const int OwnedChance = 25;
        // A generator of our own leaves the game's random sequence to the stock that follows on the same visit.
        private static readonly Random random = new Random();
        internal static Func<int, bool> Roll = chance => random.Next(100) < chance;
        internal static Action<string> Place = id => PlayerStore.Instance.AddDirectSellingItemToTable(id);
        private static Harmony harmony;
        [ThreadStatic] private static bool offerHere;

        internal static void Install()
        {
            if (harmony != null)
                return;
            // The vanilla hook also runs for shop visits. Backpacks checks the enclosing call to tell them apart.
            var place = AccessTools.DeclaredMethod(typeof(StoreClientList), "PlaceInventorInventory",
                new[] { typeof(bool) });
            if (place == null || !place.IsStatic || place.ReturnType != typeof(void))
                throw LocalMods.ReportNotes.Mismatch("Dr. Jackson's table setup has changed.");
            harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(place, prefix: new HarmonyMethod(typeof(JacksonStock), nameof(Prefix)),
                    finalizer: new HarmonyMethod(typeof(JacksonStock), nameof(Finalizer)));
                ModHook.OnPlaceInventorInventoryItemLate += Offer;
            }
            catch
            {
                Remove();
                throw;
            }
        }

        internal static void Remove()
        {
            ModHook.OnPlaceInventorInventoryItemLate -= Offer;
            harmony?.UnpatchAll(Owner);
            harmony = null;
        }

        internal static void Prefix(bool __0, out bool __state)
        {
            __state = offerHere;
            offerHere = !__0;
        }

        internal static void Finalizer(bool __state) => offerHere = __state;

        internal static bool Offers(List<GameItem> owned, Func<int, bool> roll) =>
            owned == null || !owned.Exists(item => item?.identifier == BottlerMod.ItemId) || roll(OwnedChance);

        internal static void Offer(List<GameItem> owned)
        {
            if (offerHere && BottlerMod.Enabled)
                BottlerMod.Guard("offering Auto Bottler at Dr. Jackson", () =>
                {
                    if (Offers(owned, Roll))
                        Place(BottlerMod.ItemId);
                });
        }
    }
}

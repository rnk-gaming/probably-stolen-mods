using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace AutoBottler
{
    internal static class JacksonStock
    {
        private const string Owner = BottlerMod.Id + ".jackson";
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

        private static void Prefix(bool __0, out bool __state)
        {
            __state = offerHere;
            offerHere = !__0;
        }

        private static void Finalizer(bool __state) => offerHere = __state;

        private static void Offer(List<GameItem> owned)
        {
            if (offerHere && BottlerMod.Enabled)
                BottlerMod.Guard("offering Auto Bottler at Dr. Jackson",
                    () => PlayerStore.Instance.AddDirectSellingItemToTable(BottlerMod.ItemId));
        }
    }
}

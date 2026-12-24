using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        private const string SaveBagId = "save_bag";
        internal static Func<bool> SaveBagAvailable = () => FaucetShapes.HasSaveBag(SaveBagId);

        private static PlayerStore Store()
        {
            if (!PlayerStore.HasInstance)
                throw new InvalidOperationException("No loaded store; refusing game codec access.");
            return PlayerStore.Instance;
        }

        internal static string Encode(SlotPort port)
        {
            var item = port.Read();
            if (!SlotPolicy.Restorable(port.Key, item?.identifier, item?.unitCount ?? 0, Describe(item)))
                throw new InvalidOperationException("Refusing to save unsafe faucet slot '" + port.Key + "'.");
            var store = Store();
            var features = store.savedItemFeatureList;
            // EncodeItem appends features. SaveGame resets its list after our prefix, so isolate it even if null.
            store.savedItemFeatureList = new List<ItemFeature>();
            try
            {
                return store.EncodeSaveItem(SaveBagId, port.Inventory, null);
            }
            finally
            {
                store.savedItemFeatureList = features;
                port.RestoreCell();
            }
        }

        internal static bool Decode(SlotPort port, string text)
        {
            if (port.Read() != null)
                throw new InvalidOperationException("Refusing to decode over an occupied slot.");
            var store = Store();
            var saved = UnityEngine.JsonUtility.FromJson<SaveState>(text);
            if (!BagLayout.Valid(saved?.saveItems))
                return false;
            try
            {
                store.DecodeSaveItem(text, port.Inventory);
                var item = port.Read();
                if (item == null)
                    return false;
                if (!DecodedItem(port, saved.saveItems))
                    throw new InvalidOperationException("The decoded item differs from its saved slot entry.");
                RestoreFeatures(item);
                if (IsLiquid(item))
                    RefreshLiquid(item);
                return true;
            }
            catch
            {
                // Only newly decoded objects are discarded. The original unreadable string remains saved.
                var partial = port.Read();
                if (partial != null)
                {
                    port.Inventory.Expel(partial);
                    GraphUtils.DestroyIfUnplaced(partial, "Faucet Upgrades preserved an unreadable slot bag");
                }
                throw;
            }
        }

        internal static bool DecodedItem(SlotPort port, List<SaveItemNode> nodes)
        {
            if (!BagLayout.Valid(nodes))
                return false;
            var item = port.Read();
            if (item == null || item.identifier != nodes[1].identifier
                || !SlotPolicy.Restorable(port.Key, item.identifier, item.unitCount, Describe(item)))
                return false;
            if (nodes.Count == 2)
                return !HasItems(item);
            if (!HasItems(item))
                throw new InvalidOperationException(
                    "The saved scanner's place is missing on the restored container; "
                    + "the mod that adds its scanner slot may not be loaded. The saved record is kept.");
            return true;
        }
    }
}

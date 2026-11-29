using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        internal static Func<string, GameItem> DefinitionItem = id => DirectoryMaster.Item(id);
        internal static Func<GameItem, string> DisplayName = item => item.GetDisplayName(false);
        internal static Action<GameItem> DestroyDefinition = item => item.Destroy();
        private static readonly Dictionary<string, string> materialNames = new Dictionary<string, string>();

        internal static string MaterialName(string id)
        {
            if (materialNames.TryGetValue(id, out string name))
                return name;
            GameItem item = null;
            try
            {
                item = DefinitionItem(id);
                if (item == null)
                    throw new InvalidOperationException("Missing item definition: " + id);
                name = DisplayName(item);
                if (string.IsNullOrEmpty(name))
                    throw new InvalidOperationException("Missing item name: " + id);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("reading material name " + id, error);
                return id;
            }
            finally
            {
                if (item != null)
                    FaucetRuntime.Guard("discarding material name item " + id, () => DestroyDefinition(item));
            }
            materialNames[id] = name;
            return name;
        }

        internal static void SlotPicture(GameSlotInventory slot, string id)
        {
            GameItem item = null;
            try
            {
                if (id == "water_filter")
                {
                    slot.SetBackgroundFadeSprite("Items/items_amenities", "water_filter");
                    return;
                }
                item = DefinitionItem(id);
                if (item == null)
                    throw new InvalidOperationException("Missing item definition: " + id);
                slot.SetBackgroundFadeSprite(item.spriteAtlasPath, item.spritePath);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("setting faucet slot picture " + id, error);
            }
            finally
            {
                if (item != null)
                    FaucetRuntime.Guard("discarding slot picture item " + id, () => DestroyDefinition(item));
            }
        }
    }
}

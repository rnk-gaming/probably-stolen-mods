using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stacking
{
    internal static partial class PackedMaterials
    {
        private const string RestKey = "held_material_packs_v1";
        private static readonly HashSet<string> packIds = new HashSet<string>
        {
            "compacted_scrap_metal", "common_electronic_tray", "wire_spool", "compacted_junk",
            "screw_box", "filament_spool"
        };
        private static bool archiveDirty, archiveUnread, archiving;
        internal static Func<string> ReadHeld = () => ModHelper.GetModData("rnk.stacking", RestKey, "");
        internal static Action<string> WriteHeld = text => ModHelper.SetModData("rnk.stacking", RestKey, text);
        internal static Func<GameItem, string> EncodeHeld = EncodePack;
        internal static Func<string, GameItem> DecodeHeld = DecodePack;

        internal static void NewGame(string _) => LoadHeld();

        internal static void LoadHeld()
        {
            held.Clear();
            archiveDirty = false;
            archiveUnread = true;
            try
            {
                string text = ReadHeld();
                var restored = new List<HeldPack>();
                if (!string.IsNullOrEmpty(text))
                {
                    string[] rows = text.Split('\n');
                    if (rows[0] != "1")
                        throw new FormatException("Unknown held-pack record version.");
                    foreach (string row in rows.Skip(1))
                    {
                        var item = DecodeHeld(Encoding.UTF8.GetString(Convert.FromBase64String(row)));
                        if (!IsPack(item) || item.unitCount != 1 || item.parentInventory != null)
                            throw new FormatException("Invalid restored material pack.");
                        restored.Add(new HeldPack { Item = item });
                    }
                }
                held.AddRange(restored);
                archiveUnread = false;
                ReturnHeld();
            }
            catch (Exception error) { Bridge.Fault("loading held material packs; saved record retained", error); }
        }

        private static void RememberHeld()
        {
            archiveDirty = true;
            SaveHeld();
        }

        // The game's save always runs: a fault of ours never stops the player's save.
        // A failed write is reported once and tried again at the next save.
        private static void BeforeSave() => SaveHeld();

        private static bool SaveHeld()
        {
            if (!archiveDirty)
                return true;
            if (archiving)
                return false;
            try
            {
                archiving = true;
                if (archiveUnread)
                    throw new InvalidOperationException("The earlier held-pack record could not be read.");
                var rows = new List<string> { "1" };
                foreach (HeldPack pack in held)
                    rows.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(EncodeHeld(pack.Item))));
                WriteHeld(string.Join("\n", rows));
                archiveDirty = false;
                return true;
            }
            catch (Exception error)
            {
                Bridge.Fault("saving held material packs; their record is written again at the next save", error);
                return false;
            }
            finally { archiving = false; }
        }

        private static string EncodePack(GameItem item)
        {
            var slot = new GameSlotInventory();
            var store = PlayerStore.Instance;
            var features = store.savedItemFeatureList;
            store.savedItemFeatureList = new List<ItemFeature>();
            try
            {
                if (item.parentInventory != null || !slot.UncheckedAccept(item))
                    throw new InvalidOperationException("Could not hold a material pack for encoding.");
                return store.EncodeSaveItem("save_bag", slot, null);
            }
            finally
            {
                store.savedItemFeatureList = features;
                if (ReferenceEquals(item.parentInventory, slot))
                    slot.Expel(item);
            }
        }

        private static GameItem DecodePack(string text)
        {
            var saved = UnityEngine.JsonUtility.FromJson<SaveState>(text);
            var nodes = saved?.saveItems;
            if (nodes == null || nodes.Count != 2 || nodes.Any(node => node == null)
                || nodes[0].identifier != "save_bag" || nodes[1].unitCount != 1
                || !packIds.Contains(nodes[1].identifier)
                || nodes[0].childItems?.Count != 1 || nodes[0].childItems[0] != nodes[1].uuid
                || nodes[0].childItemInventoryNode?.Count != 1 || nodes[0].childItemInventoryNode[0] != 1
                || nodes[1].childItems?.Count > 0)
                throw new FormatException("Invalid held-pack save bag.");
            var slot = new GameSlotInventory();
            PlayerStore.Instance.DecodeSaveItem(text, slot);
            GameItem item = slot.childItem;
            int count = IsPack(item) ? EngineRules.ComparisonTag(item.state, CountTag)?.GetInt() ?? 0 : 0;
            if (count < 1 || count > 20 || item.unitCount != 1 || !ReferenceEquals(item.parentInventory, slot))
                throw new FormatException("Saved remainder is not a material pack.");
            slot.Expel(item);
            return item;
        }
    }
}

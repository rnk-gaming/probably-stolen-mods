using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stacking
{
    internal static partial class PackedMaterials
    {
        private const string RestKey = "held_material_packs_v1";
        private const string RecoveryKey = "held_material_packs_v1_unreadable";
        private const string ArchiveBlockId = "rnk.stacking.held-materials";

        internal static void SavedRecords(Action<string, int> add)
        {
            string text = ModHelper.GetModData("rnk.stacking", RestKey, "");
            if (text.StartsWith("1\n", StringComparison.Ordinal))
                add("held material packs", text.Count(c => c == '\n'));
            add("unreadable pack archives", ModHelper.GetModDataKeys("rnk.stacking")
                .Count(key => key == RecoveryKey || key.StartsWith(RecoveryKey + "_", StringComparison.Ordinal)));
        }

        private static readonly HashSet<string> packIds = new HashSet<string>
        {
            "compacted_scrap_metal", "common_electronic_tray", "wire_spool", "compacted_junk",
            "screw_box", "filament_spool"
        };
        private static bool archiveDirty, archiveNeedsRead, archiving, archiveBlocked;
        private static string unreadRecord;
        internal static Func<string> ReadHeld = () => ModHelper.GetModData("rnk.stacking", RestKey, "");
        internal static Action<string> WriteHeld = text => ModHelper.SetModData("rnk.stacking", RestKey, text);
        internal static Func<GameItem, string> EncodeHeld = EncodePack;
        internal static Func<string, GameItem> DecodeHeld = DecodePack;

        internal static void NewGame(string _)
        {
            Later.Reset();
            LoadHeld();
        }

        internal static void LoadHeld()
        {
            BlockArchive(false);
            held.Clear();
            archiveDirty = false;
            unreadRecord = null;
            archiveNeedsRead = true;
            try
            {
                ReadArchive();
                SaveHeld();
                ReturnHeld();
            }
            catch (Exception error) { Bridge.Fault("loading held material packs; saved record retained", error); }
        }

        private static void ReadArchive()
        {
            string text = ReadHeld();
            archiveNeedsRead = false;
            if (string.IsNullOrEmpty(text))
                return;
            try
            {
                string[] rows = text.Split('\n');
                if (rows[0] != "1")
                    throw new FormatException("Unknown held-pack record version.");
                var restored = new List<HeldPack>();
                foreach (string row in rows.Skip(1))
                {
                    var item = DecodeHeld(Encoding.UTF8.GetString(Convert.FromBase64String(row)));
                    if (!IsPack(item) || item.unitCount != 1 || item.parentInventory != null)
                        throw new FormatException("Invalid restored material pack.");
                    restored.Add(new HeldPack { Item = item });
                }
                held.AddRange(restored);
            }
            catch (Exception error)
            {
                unreadRecord = text;
                archiveDirty = true;
                Bridge.Fault("reading held material packs", error, true,
                    "The unreadable text will be kept for recovery.");
            }
        }

        private static void RememberHeld()
        {
            archiveDirty = true;
            SaveHeld(allowBlock: true);
        }

        private static void BeforeSave() => SaveHeld();

        private static void BlockArchive(bool needed) =>
            MiddaySave.Update(ArchiveBlockId, TextKeys.SaveWaitingForMaterials, needed, ref archiveBlocked);

        internal static void RetryHeld()
        {
            if (!archiveBlocked)
                return;
            // Give the record one retry before the game's next midday save check.
            try { SaveHeld(); }
            finally { BlockArchive(false); }
        }

        private static void SaveHeld(bool allowBlock = false)
        {
            if (archiving || (!archiveDirty && !archiveNeedsRead))
                return;
            bool retryable = false;
            try
            {
                archiving = true;
                if (archiveNeedsRead)
                    ReadArchive();
                if (!archiveDirty)
                    return;
                if (unreadRecord != null)
                    StoreRecovery(unreadRecord);
                string text = EncodeArchive();
                retryable = unreadRecord == null;
                WriteHeld(text);
                if (ReadHeld() != text)
                    throw new InvalidOperationException("The held-pack record could not be stored in this run.");
                unreadRecord = null;
                archiveDirty = false;
                BlockArchive(false);
            }
            catch (Exception error)
            {
                Bridge.Fault("saving held material packs", error, true,
                    "The record will be retried. Game saves can continue.");
                BlockArchive(retryable && (allowBlock || archiveBlocked));
            }
            finally { archiving = false; }
        }

        private static string EncodeArchive()
        {
            var rows = new List<string> { "1" };
            foreach (HeldPack pack in held)
            {
                string text = EncodeHeld(pack.Item);
                if (string.IsNullOrEmpty(text))
                    throw new InvalidOperationException("The game did not encode a held material pack.");
                rows.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
            }
            return string.Join("\n", rows);
        }

        private static void StoreRecovery(string text)
        {
            string key = RecoveryKey;
            for (int suffix = 1; ; suffix++)
            {
                string existing = ModHelper.GetModData("rnk.stacking", key, null);
                if (existing == text)
                    return;
                if (existing == null)
                    break;
                key = RecoveryKey + "_" + suffix;
            }
            ModHelper.SetModData("rnk.stacking", key, text);
            if (ModHelper.GetModData("rnk.stacking", key) != text)
                throw new InvalidOperationException("The unreadable held-pack record could not be copied.");
            Bridge.Report(key, "The unreadable held-material record was copied to " + key + ".");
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

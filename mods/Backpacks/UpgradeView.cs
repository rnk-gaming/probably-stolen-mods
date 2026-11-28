using System;
using System.Collections.Generic;
using LocalMods;
using UnityEngine;
using Material = LocalMods.Material;

namespace Backpacks
{
    internal static class UpgradeView
    {
        internal static Action<GameItem> EnableConfigure = item => item.EnableTag("CONFIGURE_TAG");
        internal static Func<GameItem, string> WindowId = item => "machine_upgrades_backpack_" + item.uniqueId;
        internal static Action<string, string, List<UpgradeViewRules.Block>, Action<int>, Action> Render = BuildWindow;
        internal static Action<string> Close = id => CustomUIManager.Instance.CloseWindow(id);

        private sealed class View
        {
            internal GameItem Item;
            internal string Id;
            internal int Revision;
        }
        private static readonly Dictionary<GameItem, View> open = new Dictionary<GameItem, View>();
        private static readonly Action<GameItem, GameInventory, SlotMarker> configure = ConfigureItem;

        internal static void Attach(GameItem item, string id)
        {
            Storage.Guard("preparing backpack upgrades view", () =>
            {
                if (item == null || !Backpacks.Supported(id) || !Backpacks.Switch("backpack_view_enabled"))
                    return;
                if (item.onConfigureSlotItemFunc != null)
                    foreach (Delegate handler in item.onConfigureSlotItemFunc.GetInvocationList())
                        if (handler.Equals(configure))
                            return;
                EnableConfigure(item);
                item.onConfigureSlotItemFunc += configure;
            });
        }

        private static void ConfigureItem(GameItem item, GameInventory inventory, SlotMarker slot) => Open(item);
        private static bool Usable(GameItem item) => item != null && !Material.Spent(item) && Drops.Alive(item)
            && Storage.Owned(item);
        private static bool Allowed(GameItem item) => BackpacksMod.Running && Usable(item)
            && Backpacks.Supported(item.identifier)
            && Backpacks.Switch("backpack_view_enabled") && !Storage.InCombat();

        internal static void Open(GameItem item)
        {
            Storage.Guard("opening backpack upgrades view", () =>
            {
                if (!Allowed(item))
                {
                    Dismiss(item);
                    return;
                }
                if (!open.TryGetValue(item, out View view))
                {
                    view = new View { Item = item, Id = WindowId(item) };
                    open.Add(item, view);
                }
                Refresh(view);
            });
        }

        private static void Dismiss(GameItem item)
        {
            if (item == null || !open.TryGetValue(item, out View view))
                return;
            open.Remove(item);
            Close(view.Id);
        }

        internal static void Disable()
        {
            var views = new List<View>(open.Values);
            open.Clear();
            foreach (View view in views)
                Storage.Guard("closing stopped backpack upgrades view", () => Close(view.Id));
        }

        internal static List<UpgradeViewRules.Block> Snapshot(GameItem item)
        {
            var tags = new Dictionary<string, int>();
            foreach (string key in new[] { Storage.RowsTag, Storage.ColumnsTag, Backpacks.RowProgressTag,
                Backpacks.ColumnProgressTag,
                Backpacks.TabsTag, Backpacks.StackTag, Pockets.PocketsTag, Pockets.ToolboxTag })
                tags[key] = Storage.Read(item, key);
            foreach (string[] keys in new[] { Backpacks.ProgressTags, Pockets.PocketProgressTags,
                Pockets.ToolboxProgressTags })
                foreach (string key in keys)
                    tags[key] = Storage.Read(item, key);
            var counts = new Dictionary<string, int>();
            var seen = new HashSet<GameItem>();
            foreach (GameItem payer in Drops.Contents(item))
            {
                if (!Usable(payer) || !seen.Add(payer) || payer.identifier == null)
                    continue;
                int n = Math.Max(0, Material.Units(payer));
                counts.TryGetValue(payer.identifier, out int previous);
                counts[payer.identifier] = (int)Math.Min(int.MaxValue, (long)previous + n);
            }
            var switches = new Dictionary<string, bool>();
            foreach (string key in new[] { "backpacks_enabled", "backpack_view_enabled", "backpack_rows_enabled",
                "backpack_width_enabled",
                "backpack_tabs_enabled", "backpack_stacking_enabled", "backpack_pockets_enabled",
                    "backpack_toolbox_enabled" })
                switches[key] = Backpacks.Switch(key);
            switches["own_backpacks_enabled"] = !OwnPacks.IsOwnPack(item.identifier) || OwnPacks.Enabled();
            int width = 0, height = 0;
            int[][] pages = Storage.Sizes(item);
            foreach (int[] page in pages)
            {
                width = Math.Max(width, page[0]);
                height = Math.Max(height, page[1]);
            }
            return UpgradeViewRules.Build(item.identifier, tags, counts, switches, new[] { width, height,
                pages.Length });
        }

        private static UpgradeViewRules.Block Find(GameItem item, int kind)
        {
            foreach (UpgradeViewRules.Block block in Snapshot(item))
                if (block.Kind == kind)
                    return block;
            return null;
        }

        private static void Refresh(View view)
        {
            int revision = ++view.Revision;
            Render(view.Id, TextTable.Get(TextKeys.ViewTitle, view.Item.name), Snapshot(view.Item),
                kind => Storage.Guard("using backpack upgrade contents", () =>
                {
                    if (open.TryGetValue(view.Item, out View active) && active == view && view.Revision == revision)
                        Use(view, kind);
                }),
                () => Storage.Guard("closing backpack upgrades view", () =>
                {
                    if (open.TryGetValue(view.Item, out View active) && active == view && view.Revision == revision)
                        open.Remove(view.Item);
                }));
        }

        private static void Use(View view, int kind)
        {
            GameItem item = view.Item;
            if (!Allowed(item))
            {
                Dismiss(item);
                return;
            }
            UpgradeViewRules.Block initial = Find(item, kind);
            if (initial == null || !initial.Button)
            {
                Refresh(view);
                return;
            }
            int cap = 0;
            foreach (int need in initial.Needs.Values)
                cap += need;
            // Every payment counts, even when Tinkerer keeps it. Re-read after each
            // payment, stop at the initial step, and never borrow a donor bag.
            for (int n = 0; n < cap && Allowed(item); n++)
            {
                UpgradeViewRules.Block block = Find(item, kind);
                if (block == null || !block.Button || block.Step != initial.Step)
                    break;
                GameItem source = null;
                foreach (GameItem payer in Drops.Contents(item))
                    if (Usable(payer) && payer.identifier != null && Material.Units(payer) > 0
                        && block.Needs.ContainsKey(payer.identifier))
                    {
                        source = payer;
                        break;
                    }
                if (source == null || !Backpacks.ApplyFor(source, item, kind))
                    break;
            }
            if (Allowed(item))
                Refresh(view);
            else
                Dismiss(item);
        }

        // All CustomUIManager access lives behind Render/Close, replaced offline.
        private static void BuildWindow(string id, string title, List<UpgradeViewRules.Block> blocks, Action<int> use,
            Action closed)
        {
            var manager = CustomUIManager.Instance;
            var previous = manager.GetWindow(id);
            Vector2? position = previous != null && previous.IsAlive ? previous.Rect.anchoredPosition : (Vector2?)null;
            var builder = manager.CreateWindow(id, title, "rear").SetSize(560,
                680).SetDraggable(true).SetCloseOnEscape()
                .UseMachineryStyle().OnClose(closed);
            if (position.HasValue)
                builder.SetPosition(position.Value);
            else
                builder.Center();
            builder.BeginScroll(570);
            foreach (UpgradeViewRules.Block block in blocks)
            {
                builder.AddHeader(block.Heading).AddLabel(block.Next);
                if (block.After != null)
                    builder.AddLabel(block.After);
                if (block.Contents != null)
                    builder.AddLabel(block.Contents);
                if (block.Note != null)
                    builder.AddLabel(block.Note);
                if (block.Button)
                {
                    int kind = block.Kind;
                    builder.AddButton(TextTable.Get(TextKeys.ViewUse), () => use(kind));
                }
                builder.AddSeparator();
            }
            builder.AddLabel(UpgradeViewRules.Help).End();
            builder.Show();
        }
    }
}

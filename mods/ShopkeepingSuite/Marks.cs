using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static partial class Marks
    {
        internal static Func<List<GameItem>> ShopItems = ReadShop;
        internal static Func<List<GameItem>> SaleItems = ReadSaleItems;
        internal static List<GameItem> ItemsBelow(IEnumerable<GraphNodeStorage> roots)
        {
            var result = new List<GameItem>();
            var seen = new HashSet<GraphNodeStorage>();
            var todo = new Stack<GraphNodeStorage>(roots);
            while (todo.Count > 0)
            {
                GraphNodeStorage node = todo.Pop();
                if (node == null || !seen.Add(node))
                    continue;
                if (node is GameItem item)
                    result.Add(item);
                foreach (GraphNodeStorage child in Children(node))
                    if (child != null)
                        todo.Push(child);
            }

            return result;
        }

        private static List<GameItem> ReadSaleItems()
        {
            if (!Settings.On("sale_data") || EmporiumEntry.Instance == null)
                return new List<GameItem>();
            EmporiumEntry shop = EmporiumEntry.Instance;
            return ItemsBelow(new GraphNodeStorage[] { shop.invElement, shop.backInvinvElement,
                shop.backInvinvElementCounter, shop.showcaseElement });
        }

        internal static Func<GameItem, IEnumerable<GameItem>> Contents = OwnContents;
        internal static Func<GameItem> Dragged = ReadDragged;
        internal static Action<GameItem> Redraw = item =>
        {
            if (item is GameItemElement element && !element.IsDestroyed())
                element.ValidateSelect(false); /* updateBackground: the corner mark is drawn either way. */
        };
        internal static readonly RenderHandler.ColorPalette[] Palette =
        {
            RenderHandler.ColorPalette.White,
            RenderHandler.ColorPalette.White,
            RenderHandler.ColorPalette.Red,
            RenderHandler.ColorPalette.Purple,
            RenderHandler.ColorPalette.LightRed,
            RenderHandler.ColorPalette.LightGreen,
            RenderHandler.ColorPalette.LightOrange
        };
        internal static Func<int, Color> Colour = kind => RenderHandler.GetColorFromPalette(Palette[kind]);
        private sealed class Drawn
        {
            internal MarkKind Kind;
            internal bool Engine;
            internal long Revision;
            internal int Size, Price;
            internal bool Chip;
        }

        private static ConditionalWeakTable<GameItem, Drawn> drawn = new ConditionalWeakTable<GameItem, Drawn>();
        private static HashSet<GameItem> sorting = new HashSet<GameItem>();
        private static readonly Queue<GameItem> queue = new Queue<GameItem>();
        private static readonly HashSet<GameItem> queued = new HashSet<GameItem>();
        private static bool all;
        internal static StoreClient Client;
        internal static bool OutsideShop, Security, Buyer, ShutterClosed;
        // The shop's shutter does not hide goods carried to an outside buyer.
        internal static bool Hidden => !ReallyOutside() && ShutterClosed && !SearchPreview.Value && sorting.Count == 0;
        internal static bool ObserveCustomer(StoreClient client, bool outside)
        {
            bool security = client != null && client.isSecurity, buyer = IsBuyer(client);
            bool customerChanged = !ReferenceEquals(Client, client);
            bool changed = customerChanged || OutsideShop != outside || Security != security
                || Buyer != buyer;
            if (customerChanged && client != null)
                ChipOwned.DropOtherOffers(client);
            Client = client;
            OutsideShop = outside;
            Security = security;
            Buyer = buyer;
            if (changed)
            {
                InspectionWarning.Reset();
                InspectionSearch.Reset();
                Wanted.Reset();
                WantedInside.Reset();
            }

            return changed;
        }

        internal static bool IsBuyer(StoreClient client) => client != null
            && (client.clientIntent == StoreClient.ClientIntent.BUY
            || client.clientIntent == StoreClient.ClientIntent.SELLNBUY);
        internal static IEnumerable<GameItem> OwnContents(GameItem item)
        {
            var todo = new Stack<(GraphNodeStorage Node, bool InInventory)>();
            var seen = new HashSet<GraphNodeStorage>();
            foreach (var child in Children(item))
                if (child != null)
                    todo.Push((child, false));
            while (todo.Count > 0)
            {
                var entry = todo.Pop();
                var node = entry.Node;
                if (!seen.Add(node))
                    continue;
                if (node is GameItem held)
                {
                    if (entry.InInventory)
                        yield return held;
                    continue;
                }

                bool inInventory = entry.InInventory || node is GameInventory;
                foreach (var child in Children(node))
                    if (child != null)
                        todo.Push((child, inInventory));
            }
        }

        private static List<GameItem> ReadShop()
        {
            return Settings.On("shop_data") && PlayerStore.HasInstance ? PlayerStore.Instance.FindAllItem(false)
            : new List<GameItem>();
        }

        internal static void BeginDrag()
        {
            try
            {
                if (!Settings.On("enabled") || !Settings.On("mark_same_kind") || Outside())
                    return;
                GameItem dragged = Dragged();
                if (dragged == null || ParentInventory(dragged) == null)
                    return;
                HashSet<GameItem> next = Rules.Containers(ShopItems(), dragged, Owned, Contents);
                foreach (var item in sorting)
                    if (!next.Contains(item))
                        Request(item);
                foreach (var item in next)
                    if (!sorting.Contains(item))
                        Request(item);
                sorting = next;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("drag start", error);
            }
        }

        internal static void EndDrag()
        {
            try
            {
                ChipOwned.Changed();
                Wanted.Reset();
                InspectionSearch.Reset();
                WantedInside.Reset();
                // A move can change every ancestor's count, including when the
                // same-kind aid is off. Reuse this hook and the bounded redraw queue.
                if (Settings.On("enabled") && ((Security || SearchPreview.Value)
                    && Settings.On("mark_inspection") || Buyer && Settings.On("mark_wanted")
                    && Settings.On("mark_wanted_inside")))
                    RequestAll();
                foreach (var item in sorting)
                    Request(item);
                sorting.Clear();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("drag end", error);
            }
        }

        internal static void CheckDrag()
        {
            if (Settings.On("mark_same_kind") && sorting.Count > 0 && Dragged() == null)
                EndDrag();
        }

        internal static void Request(GameItem item)
        {
            Enqueue(item);
        }

        private static void Enqueue(GameItem item)
        {
            if (item != null && queued.Add(item))
                queue.Enqueue(item);
        }

        internal static void RequestAll()
        {
            ChipOwned.Changed();
            InspectionSearch.Reset();
            WantedInside.Reset();
            InspectionSearch.Batch = WantedInside.Batch = true;
            ChipOwned.Batch = true;
            all = true;
        }

        internal static void RefreshStep()
        {
            try
            {
                if (all)
                {
                    all = false;
                    InspectionWarning.Begin();
                    List<GameItem> items = ShopItems();
                    ChipOwned.Capture(items);
                    foreach (GameItem item in items)
                        Enqueue(item);
                }

                for (int count = 0; count < 200 && queue.Count > 0; count++)
                {
                    GameItem item = queue.Dequeue();
                    queued.Remove(item);
                    try
                    {
                        RefreshItem(item);
                    }
                    catch (Exception error)
                    {
                        InspectionWarning.Abort();
                        SuiteMod.Fault("redrawing item", error);
                    }
                }
            }
            catch (Exception error)
            {
                InspectionWarning.Abort();
                SuiteMod.Fault("finding shop items", error);
            }
            finally
            {
                if (!all && queue.Count == 0)
                {
                    InspectionWarning.Complete();
                    InspectionSearch.Batch = WantedInside.Batch = false;
                    if (ChipOwned.Batch)
                        ChipOwned.EndBatch();
                }
            }
        }

        private static void RefreshItem(GameItem item)
        {
            InspectionWarning.Observe(item);
            if (IsDragged(item))
                return;
            Drawn previous = drawn.GetOrCreateValue(item);
            MarkKind next = Hidden || !Settings.On("marks_data") || !Settings.On("enabled")
                || previous.Engine ? MarkKind.None : Rules.Mark(ReadFacts(item, false), Settings.RuleEnabled);
            int price = Prices.Mark(item);
            bool chip = ChipOwned.CanDraw && ChipOwned.Get(item, refreshing: true) == true;
            int size = MarkArt.Size(Settings.Size());
            if (previous.Kind == next && previous.Price == price && previous.Chip == chip
                && ((next == MarkKind.None && price == 0 && !chip) || previous.Size == size))
                return;
            long revision = previous.Revision;
            Redraw(item);
            previous.Size = size;
            previous.Price = price;
            previous.Chip = chip;
            // The real redraw records its actual answer in the postfix.
            // A stand-in redraw used by a test has no such callback.
            if (previous.Revision == revision)
                previous.Kind = previous.Engine ? MarkKind.None : next;
        }

        internal static bool IsDragged(GameItem item) =>
            !Settings.Disabled.Contains("mark_same_kind") && ReferenceEquals(item, Dragged());

        internal static void Reset()
        {
            ChipOwned.Reset();
            InspectionWarning.Reset();
            Prices.Reset();
            InspectionSearch.Reset();
            WantedInside.Reset();
            InspectionSearch.Batch = WantedInside.Batch = false;
            try
            {
                MarkArt.Clear();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("clearing mark shapes", error);
            }

            sorting.Clear();
            drawn = new ConditionalWeakTable<GameItem, Drawn>();
            queue.Clear();
            queued.Clear();
            all = false;
            Client = null;
            OutsideShop = Security = Buyer = ShutterClosed = false;
            Wanted.Reset();
        }

        // Bind the private slot only after its shape check; a drag reads a field delegate afterwards.
        private static HarmonyLib.AccessTools.FieldRef<ItemMouseDragHandler, GameItemElement> draggedItem;
        internal static void BindDrag()
        {
            if (!Settings.Disabled.Contains("mark_same_kind") && draggedItem == null)
                draggedItem = HarmonyLib.AccessTools.FieldRefAccess<ItemMouseDragHandler,
                GameItemElement>("currentItem");
        }

        private static GameItem ReadDragged() => ItemMouseDragHandler.current == null ? null
            : draggedItem(ItemMouseDragHandler.current);
    }
}

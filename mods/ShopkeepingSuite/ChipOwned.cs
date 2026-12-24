using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class ChipOwned
    {
        internal static Func<GameItem, string> Id = item => item.identifier;
        internal static Func<GameItem, bool> EffectivelyOwned = item => GeneralHelper.IsItemEffectivelyOwned(item);
        internal static Func<GameItem, bool> Live = item => !(item is GameItemElement element)
            || !element.IsDestroyed();
        internal static Action<GameItem, int, int> Draw = MarkArt.DrawChip;
        internal static Action Clear = MarkArt.ClearChip;
        private sealed class Offer
        {
            internal readonly WeakReference<GameItem> Item;
            internal StoreClient Customer;
            internal Offer(GameItem item, StoreClient customer)
            {
                Item = new WeakReference<GameItem>(item);
                Customer = customer;
            }
        }

        private static readonly HashSet<string> owned = new HashSet<string>(StringComparer.Ordinal);
        private static ConditionalWeakTable<GameItem, Offer> seen = new ConditionalWeakTable<GameItem, Offer>();
        private static readonly List<Offer> offers = new List<Offer>();
        private static List<GameItem> snapshot;
        private static bool fresh, refreshDue, failed;
        private static float lastChange;
        internal static bool Batch;
        private static bool Available => !failed && Settings.On("enabled") && Settings.On("chip_data")
            && Settings.On("shop_data");
        internal static bool CanDraw => !Marks.Hidden && Settings.On("marks_data");

        private static string OfferId(GameItem item) => Marks.Tag(item, "PRINTER_CHIP_TAG") && !EffectivelyOwned(item)
            ? Id(item) : null;

        private static string ReadOfferId(GameItem item) => item != null && Available && Live(item)
            ? OfferId(item) : null;

        private static void Track(GameItem item)
        {
            if (seen.TryGetValue(item, out Offer offer))
            {
                // A temporary loss of customer data must not erase a known association.
                if (offer.Customer == null)
                    offer.Customer = Marks.Client;
                return;
            }

            if (offers.Count == 0)
                lastChange = SuiteRuntime.Clock();
            offer = new Offer(item, Marks.Client);
            seen.Add(item, offer);
            offers.Add(offer);
        }

        internal static bool? Get(GameItem item, bool refreshing = false)
        {
            try
            {
                string id = ReadOfferId(item);
                if (string.IsNullOrEmpty(id))
                    return false;

                // Looking up a redraw's answer does not by itself mean the item was painted.
                if (!refreshing)
                    Track(item);
                if (refreshing && refreshDue)
                    fresh = refreshDue = false;
                if (!fresh && Batch && !refreshing)
                {
                    // The queued refresh decides whether the existing mark stays or goes.
                    Marks.Request(item);
                    return null;
                }

                if (!fresh)
                    Read();
                return owned.Contains(id);
            }
            catch (Exception error)
            {
                Fault(error);
                return false;
            }
        }

        private static void Read()
        {
            owned.Clear();
            // Reuse the shop snapshot and graph walk used by the existing marks.
            // Walking below its roots includes inventory slots inside machines and containers.
            foreach (GameItem item in Marks.ItemsBelow(snapshot ?? Marks.ShopItems())
                .Concat(HiddenStashHelper.GetParkedItems()))
                if (item != null && EffectivelyOwned(item))
                {
                    string id = Id(item);
                    if (!string.IsNullOrEmpty(id))
                        owned.Add(id);
                }
            snapshot = null;
            fresh = true;
        }

        internal static void Capture(List<GameItem> items)
        {
            if (!fresh)
                snapshot = items;
        }

        internal static void EndBatch()
        {
            Batch = refreshDue = false;
            snapshot = null;
        }

        private static void RequestOffers()
        {
            bool available = Available;
            for (int i = offers.Count - 1; i >= 0; i--)
            {
                if (!offers[i].Item.TryGetTarget(out GameItem item))
                {
                    offers.RemoveAt(i);
                    continue;
                }

                bool live = Live(item);
                // A surviving item may still have a mark to erase after purchase.
                if (live)
                    Marks.Request(item);
                if (!live || available && string.IsNullOrEmpty(OfferId(item)))
                {
                    seen.Remove(item);
                    offers.RemoveAt(i);
                }
            }
        }

        internal static void Invalidate()
        {
            // Keep the last answer for tooltips while the chip marks cannot be refreshed.
            fresh = refreshDue = false;
            snapshot = null;
        }

        internal static void Changed()
        {
            Invalidate();
            try
            {
                if (!failed && offers.Count > 0)
                    RefreshOffers(SuiteRuntime.Clock());
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        private static void RefreshOffers(float now)
        {
            lastChange = now;
            Batch = true;
            RequestOffers();
        }

        internal static void Poll(float now)
        {
            if (failed || offers.Count == 0 || Batch
                || now >= lastChange && now - lastChange < WantedInside.RefreshSeconds)
                return;
            try
            {
                if (Available)
                {
                    // Keep the cache if the queue cannot read ownership in this batch.
                    refreshDue = true;
                    RefreshOffers(now);
                }
                else
                    lastChange = now;
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        internal static void DropOtherOffers(StoreClient customer)
        {
            try
            {
                for (int i = offers.Count - 1; i >= 0; i--)
                {
                    Offer offer = offers[i];
                    if (offer.Customer == null || ReferenceEquals(offer.Customer, customer))
                        continue;
                    if (offer.Item.TryGetTarget(out GameItem item))
                        seen.Remove(item);
                    offers.RemoveAt(i);
                }
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        internal static bool? Paint(GameItem item, int size)
        {
            if (failed)
                return false;
            bool? chip = CanDraw ? Get(item) : false;
            if (!failed && chip.HasValue)
                Draw(item, chip.Value ? 1 : 0, size);
            return chip;
        }

        internal static void Tooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                string id = ReadOfferId(item);
                if (string.IsNullOrEmpty(id))
                    return;
                Track(item);
                if (!fresh && CanDraw && !Marks.IsDragged(item))
                {
                    Batch = true;
                    Marks.Request(item);
                    return;
                }
                if (owned.Contains(id))
                    SuiteRuntime.AddLine(builder, TextTable.Get(TextKeys.TooltipChipOwned));
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        internal static void Fault(Exception error)
        {
            failed = true;
            Invalidate();
            owned.Clear();
            offers.Clear();
            SuiteMod.Fault("owned chip aid", error);
            try
            {
                Clear();
            }
            catch (Exception)
            {
            }
        }

        internal static void Reset()
        {
            Invalidate();
            failed = Batch = false;
            owned.Clear();
            offers.Clear();
            seen = new ConditionalWeakTable<GameItem, Offer>();
            try
            {
                Clear();
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }
    }
}

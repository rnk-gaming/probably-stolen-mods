using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class TabletQueue
    {
        // The presentation clock advances only after a successful draw. Hold timing uses
        // the same clock, so invisibility and magnifier pre-emption cannot double-count.
        private double clock, lastTime;
        private bool timed, shown = true;
        private void Advance(double now)
        {
            if (!timed)
            {
                clock = now;
                timed = true;
            }
            else if (shown)
                clock += Math.Max(0, now - lastTime);
            lastTime = now;
        }

        internal void Shown(double now, bool visible)
        {
            Advance(now);
            shown = visible;
        }

        internal object HeldItem;
        private List<TabletPage> held;
        private double heldAt, pausedAt;
        internal void Hold(object item, List<TabletPage> pages, double now)
        {
            Advance(now);
            now = clock;
            if (ReferenceEquals(HeldItem, item))
                return;
            if (item != null && (pages == null || pages.Count == 0))
                throw new ArgumentException("A held item needs pages", nameof(pages));
            if (HeldItem == null && item != null)
                pausedAt = now;
            if (HeldItem != null && item == null && current != null)
                until += Math.Max(0, now - pausedAt);
            HeldItem = item;
            held = pages;
            heldAt = now;
        }

        internal readonly List<TabletPage> Waiting = new List<TabletPage>();
        private TabletPage current;
        private double until;
        internal bool HasPages => HeldItem != null || current != null || Waiting.Count > 0;

        internal void Add(TabletPage page)
        {
            if (page.Id != null)
            {
                TabletPage waiting = Waiting.Find(p => p.Id == page.Id);
                if (waiting != null)
                {
                    waiting.Amount += page.Amount;
                    return;
                }
            }

            Waiting.Add(page);
            if (Waiting.Count > 12)
                Waiting.RemoveAt(0);
        }

        internal TabletPage Step(double now)
        {
            Advance(now);
            now = clock;
            if (HeldItem != null)
                return held[(int)(Math.Max(0, Math.Floor((now - heldAt) / 3)) % held.Count)];
            if (current != null && now < until)
                return current;
            current = null;
            if (Waiting.Count > 0)
            {
                current = Waiting[0];
                Waiting.RemoveAt(0);
                until = now + 3;
            }

            return current;
        }

        internal void Reset()
        {
            current = null;
            Waiting.Clear();
            until = 0;
            HeldItem = null;
            held = null;
            heldAt = pausedAt = 0;
            clock = lastTime = 0;
            timed = false;
            shown = true;
        }
    }
}

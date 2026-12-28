using System;
using System.Reflection;
using LocalMods;

namespace Backpacks
{
    internal static class ShownContent
    {
        // The slot remembers the window's child when the backpack is put in; the window stays locked throughout.
        private sealed class SlotFields
        {
            internal FieldInfo Content, Inner;
        }

        private static readonly Lazy<SlotFields> shape = new Lazy<SlotFields>(Find);
        internal static Func<GameItem, GameSlotInventory> Slot = item => item.parentInventory as GameSlotInventory;
        internal static Func<GameItem, bool> ReplacesChild = item =>
            item.contentWindow?.childElement is GameGridInventory;
        internal static Func<GameItem, PixelElement> Child = item => item.contentWindow?.childElement;
        internal static Func<bool> ShapeAvailable = () => shape.Value != null;
        internal static Func<GameSlotInventory, PixelElement> Borrowed = slot =>
            (PixelElement)shape.Value.Content.GetValue(slot);
        internal static Action<GameSlotInventory, GameItem> HandBack = ReturnContent;
        internal static Action<GameSlotInventory, GameItem> Retake = TakeContent;
        internal static Action<GameSlotInventory, PixelElement> SetBorrowed = (slot, content) =>
            shape.Value.Content.SetValue(slot, content);
        internal static Action<GameItem> Unlock = item => item.contentWindow?.Unlock();
        internal static Action<GameSlotInventory> Validate = slot => slot.Validate();
        internal static Action<GameItem, PixelElement> RenderInWindow = (item, content) =>
            content?.SetRenderingParent(item.contentWindow);
        internal static Action<GameSlotInventory, PixelElement> RenderInSlot = (slot, content) =>
        {
            content.SetRenderingParent(slot);
            var inner = (TreeNodeRender)shape.Value.Inner.GetValue(slot);
            content.handler.rectTransform.SetParent(inner.rectTransform, false);
        };

        internal enum Decision { Plain, Transfer, Refuse }

        internal static Decision Decide(bool replaces, bool shown, bool fits, bool borrowed, bool same)
            => !replaces || !shown ? Decision.Plain : !fits ? Decision.Refuse
                : !borrowed ? Decision.Plain : same ? Decision.Transfer : Decision.Refuse;

        private static SlotFields Find()
        {
            const BindingFlags fields = BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            FieldInfo content = typeof(GameSlotInventory).GetField("stolenUI", fields),
                inner = typeof(GameSlotInventory).GetField("stolenInner", fields),
                flag = typeof(GameSlotInventory).GetField("stealUI", fields);
            return Fits(content, inner, flag) ? new SlotFields { Content = content, Inner = inner } : null;
        }

        internal static bool Fits(FieldInfo content, FieldInfo inner, FieldInfo flag) =>
            MemberShape.Field(content, typeof(PixelElement), false) && content.IsPrivate && content.Name == "stolenUI"
            && MemberShape.Field(inner, typeof(TreeNodeRender), false) && inner.IsPrivate && inner.Name == "stolenInner"
            && MemberShape.Field(flag, typeof(bool), false) && flag.IsPublic && flag.Name == "stealUI";

        internal static bool CanUpgrade(GameItem item)
        {
            try
            {
                // Only the grid-to-row conversion replaces the window's child.
                return !ReplacesChild(item) || Inspect(item, true, out _) != Decision.Refuse;
            }
            catch (Exception error)
            {
                Storage.Fault("checking shown backpack content", error);
                return false;
            }
        }

        internal static bool CanDescribeUpgrade(GameItem item) =>
            !ReplacesChild(item) || Inspect(item, true, out _, report: false) != Decision.Refuse;

        private static Decision Inspect(GameItem item, bool refusing, out GameSlotInventory slot, bool report = true)
        {
            slot = Slot(item);
            if (slot == null || !slot.stealUI)
                return Decision.Plain;
            bool fits = ShapeAvailable();
            PixelElement borrowed = fits ? Borrowed(slot) : null;
            bool same = borrowed != null && ReferenceEquals(borrowed, Child(item));
            string advice = refusing ? "; take the backpack out to upgrade" : "";
            if (report && !fits)
                Storage.Fault("shown backpack slot shape",
                    new InvalidOperationException("Backpack slot fields differ from the expected shape" + advice));
            else if (report && borrowed != null && !same)
                Storage.Fault("shown backpack slot state",
                    new InvalidOperationException("Backpack slot content differs from the window's child" + advice));
            return Decide(true, true, fits, borrowed != null, same);
        }

        internal static void Run(GameItem item, Action expand)
        {
            GameSlotInventory slot = null;
            bool transfer = false;
            try
            {
                transfer = ReplacesChild(item) && Inspect(item, false, out slot) == Decision.Transfer;
            }
            catch (Exception error)
            {
                Storage.Fault("checking shown backpack content", error);
            }
            // Restore must still run when a slot's shape or content differs.
            // A successful transfer keeps the window hidden and locked.
            try
            {
                if (transfer)
                    try
                    {
                        HandBack(slot, item);
                    }
                    catch (Exception error)
                    {
                        Storage.Fault("returning shown backpack content", error);
                        throw;
                    }
                expand();
            }
            finally
            {
                if (transfer)
                    Recover(slot, item);
            }
        }

        private static void Recover(GameSlotInventory slot, GameItem item)
        {
            try
            {
                Retake(slot, item);
            }
            catch (Exception error)
            {
                Storage.Fault("retaking shown backpack content", error);
                // Expelling a slot with no remembered content will not unlock its window.
                Storage.Guard("returning failed shown content to its window", () => RenderInWindow(item, Child(item)));
                Storage.Guard("clearing failed shown backpack content", () => SetBorrowed(slot, null));
                Storage.Guard("unlocking backpack content after a failed retake", () => Unlock(item));
            }
        }

        internal static void Committed(GameItem item)
        {
            try
            {
                GameSlotInventory slot = Slot(item);
                if (slot != null && slot.stealUI)
                    Validate(slot);
            }
            catch (Exception error)
            {
                Storage.Fault("measuring shown backpack content after an upgrade", error);
            }
        }

        private static void ReturnContent(GameSlotInventory slot, GameItem item)
        {
            PixelElement content = Borrowed(slot);
            RenderInWindow(item, content);
            SetBorrowed(slot, null);
        }

        private static void TakeContent(GameSlotInventory slot, GameItem item)
        {
            PixelElement content = Child(item)
                ?? throw new InvalidOperationException("Missing backpack content after expansion");
            SetBorrowed(slot, content);
            RenderInSlot(slot, content);
            Validate(slot);
        }
    }
}

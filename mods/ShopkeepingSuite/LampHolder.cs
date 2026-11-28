using System;
using LocalMods;
using UnityEngine;

namespace ShopkeepingSuite
{
    // Thin engine boundary; tests exercise the controller with a view that needs no Unity scene.
    internal sealed class LampView
    {
        internal PixelWindow Window;
        internal GameItem Item;
        internal Func<bool> Alive;
        internal Func<string, bool> Picture;
        internal Action Position, Destroy;
    }

    internal static class LampHolder
    {
        internal static LampView Create()
        {
            var window = new PixelWindow(false, null, default);
            GameItem item = null;
            try
            {
                window.SetTransparency(1);
                var slot = new GameSlotInventory(2, 2);
                slot.SetTransparency(1);
                if (!window.Attach(slot))
                    throw new InvalidOperationException("The Inspection Lamp holder could not attach its slot.");
                item = ItemDirectory.CreateEmptyItem(InspectionLamp.ResearchId);
                if (!(item is GameItemElement))
                    throw new InvalidOperationException("The Inspection Lamp item could not be created.");
                Wire(item, slot);
                var picture = new LampPicture(item);
                if (!picture.Set(InspectionLamp.PictureKey(SearchPreview.Value, InspectionWarning.Active)))
                    throw new InvalidOperationException("The Inspection Lamp's initial picture could not be set.");
                if (!slot.UncheckedAccept(item))
                    throw new InvalidOperationException("The Inspection Lamp could not enter its own holder.");
                window.Validate();
                window.Show();
                GameItem lamp = item;
                picture.Validate = () => lamp.Validate();
                return new LampView
                {
                    Window = window,
                    Item = item,
                    Alive = () => window.rectTransform != null && !Destroyed(lamp),
                    Picture = picture.Set,
                    Position = () => Position(window),
                    Destroy = () => Destroy(lamp, window)
                };
            }
            catch
            {
                Destroy(item, window);
                throw;
            }
        }

        // The game activates a slot item only when it is owned, and writes "not owned" in its tooltip otherwise.
        internal static Action<GameItem> Own = item => GeneralHelper.SetItemOwned(item, true);

        internal static void Wire(GameItem item, GameSlotInventory slot)
        {
            Own(item);
            slot.mayInventoryAddItemFunc = InspectionLamp.CanAdd;
            slot.mayInventoryRemoveItemFunc = InspectionLamp.CanRemove;
            item.uniqueId = -28101;
            item.name = TextTable.Get(TextKeys.LampTitle);
            item.shortDescription = TextTable.Get(TextKeys.LampDescription);
            item.canActivateSlotItemFunc = InspectionLamp.CanActivate;
            item.mayActivateSlotItemFunc = InspectionLamp.CanActivate;
            item.onActivateSlotItemFunc = InspectionLamp.Activate;
            item.soundActivate = "default";
        }

        internal static Func<GameItem, bool> Destroyed = item
            => item is GameItemElement element && element.IsDestroyed();
        internal static Action<GameItem> DestroyItem = item => item.Destroy();
        internal static Action<PixelWindow> DestroyWindow = window => window.Destroy();

        internal static void Destroy(GameItem item, PixelWindow window)
        {
            SuiteMod.Guard("destroying Inspection Lamp item", () =>
            {
                if (item != null && !Destroyed(item))
                    DestroyItem(item);
            });
            SuiteMod.Guard("destroying Inspection Lamp holder", () =>
            {
                if (window != null)
                    DestroyWindow(window);
            });
        }

        internal static Func<PixelWindow> Cassette = ()
            => (InspectionLamp.Scene() as EmporiumEntry)?.cassettePlayerWindow;
        internal static Func<PixelWindow, RectTransform> Canvas = cassette
            => cassette.rectTransform?.parent as RectTransform;
        internal static Func<Vector2> CanvasSize = () => InspectionLamp.Scene() is EmporiumEntry shop
            ? new Vector2(shop.canvasWidth, shop.canvasHeight) : Vector2.zero;
        internal static Action<PixelWindow, PixelWindow, RectTransform> Place = PlaceOnCanvas;

        internal static void Position(PixelWindow window)
        {
            PixelWindow cassette = Cassette();
            if (cassette == null)
                return;
            RectTransform canvas = Canvas(cassette);
            if (canvas != null)
                Place(window, cassette, canvas);
        }

        private static void PlaceOnCanvas(PixelWindow window, PixelWindow cassette, RectTransform canvas)
        {
            if (window.rectTransform.parent != canvas)
                window.rectTransform.SetParent(canvas, false);
            // The game lays its own holders out on a canvas of 960 by 540 units and keeps the real size in
            // the shop's canvasWidth and canvasHeight. The parent's rect is not that size.
            Vector2 size = CanvasSize();
            if (size.x <= 0f || size.y <= 0f)
                return;
            Vector2 offset = new Vector2(Settings.LampX(), Settings.LampY());
            Vector2 position = cassette.rectTransform.anchoredPosition + new Vector2(
                Mathf.Round(offset.x * size.x / 960f), Mathf.Round(offset.y * size.y / 540f));
            if (window.rectTransform.anchoredPosition != position)
            {
                window.rectTransform.anchoredPosition = position;
                // The game validates a holder window after moving it; without that the move does not show.
                window.Validate();
            }
            bool shown = cassette.rectTransform.gameObject.activeInHierarchy;
            if (window.rectTransform.gameObject.activeSelf != shown)
                window.rectTransform.gameObject.SetActive(shown);
        }
    }
}

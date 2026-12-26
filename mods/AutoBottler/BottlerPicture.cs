using System;
using LocalMods;
using UnityEngine;

namespace AutoBottler
{
    internal static class BottlerPicture
    {
        internal const string Key = "rnk_auto_bottler";
        private static LoadedMod owner;
        internal static Func<string, Sprite> Find = FindSprite;
        internal static Action<GameItem> SetBase = item => item.SetSpriteAndShapeFromMod(BottlerMod.Id, Key);
        internal static Action<GameItem, Sprite> Paint = PaintImages;
        internal static Action<string, Exception> Fault = BottlerMod.Fault;

        internal static void Loaded(LoadedMod mod)
        {
            if (mod?.Manifest?.ID == BottlerMod.Id)
                owner = mod;
        }

        internal static Sprite Apply(GameItem item) => FaultGuard.Run("setting the Auto Bottler base picture", () =>
        {
            var sprite = Get(Key);
            SetBase(item);
            return sprite;
        }, null, Fault);

        internal static Sprite Get(string key) => Find(key)
            ?? throw new InvalidOperationException($"The Auto Bottler sprite '{key}' is missing.");

        private static Sprite FindSprite(string key)
        {
            var mod = owner ?? ModLoader.Mods?.Find(entry => entry?.Manifest?.ID == BottlerMod.Id);
            return mod?.Sprites != null && mod.Sprites.TryGetValue(key, out var sprite) ? sprite : null;
        }

        private static void PaintImages(GameItem item, Sprite sprite)
        {
            if (!(item is GameItemElement element))
                return;
            // The game has already laid out the normal and dragged images at the base sprite size.
            var image = element.background?.image;
            if (image != null && image.sprite != sprite)
                image.sprite = sprite;
            var dragged = element.fakeBackground?.image;
            if (dragged != null && dragged.sprite != sprite)
                dragged.sprite = sprite;
        }
    }
}

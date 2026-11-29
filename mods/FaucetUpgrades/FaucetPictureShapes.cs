using System;
using System.Collections.Generic;
using LocalMods;
using UnityEngine;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> pictures = new Lazy<bool>(() => Checked("faucet pictures", CheckPictures));
        internal static bool PictureFits() => pictures.Value;

        private static bool CheckPictures() =>
            Member((System.Reflection.MemberInfo)typeof(GameItem).GetField("getItemSpriteModifierForItemFunc", Any)
                ?? typeof(GameItem).GetProperty("getItemSpriteModifierForItemFunc", Any),
                typeof(Func<GameItem, List<ItemSpriteModifier>>), false)
            && MemberShape.Method(typeof(GameItemElement).GetMethod("HandleInnateModSprite", Any),
                typeof(void), false, true)
            && MemberShape.Property(typeof(Sprite).GetProperty("rect"), typeof(Rect), false)
            && typeof(ItemSpriteModifier).GetConstructor(new[]
            {
                typeof(Sprite), typeof(Vector2), typeof(int), typeof(bool), typeof(int), typeof(bool), typeof(Color)
            }) != null;
    }
}

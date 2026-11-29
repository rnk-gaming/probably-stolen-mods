using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static bool CheckTooltip() =>
            Member(typeof(GameItem).GetProperty("shortDescription", Any), typeof(string), false)
            && Method(typeof(NetworkUpgrade).GetMethod("IsUnlocked", new[] { typeof(string) }),
                typeof(NetworkUpgrade), "IsUnlocked", true, typeof(bool), typeof(string))
            && Method(typeof(RichTextBuilder).GetMethod("AddLine", new[]
                {
                    typeof(string), typeof(bool), typeof(RenderHandler.ColorPalette), typeof(bool), typeof(bool),
                    typeof(bool), typeof(bool), typeof(RenderHandler.ColorPalette), typeof(RenderHandler.ColorPalette),
                    typeof(RenderHandler.ColorPalette)
                }), typeof(RichTextBuilder), "AddLine", false, typeof(RichTextBuilder),
                typeof(string), typeof(bool), typeof(RenderHandler.ColorPalette), typeof(bool), typeof(bool),
                typeof(bool), typeof(bool), typeof(RenderHandler.ColorPalette), typeof(RenderHandler.ColorPalette),
                typeof(RenderHandler.ColorPalette))
            && Method(typeof(GameItem).GetProperty("shortDescription", Any)?.GetSetMethod(),
                typeof(GameItem), "set_shortDescription", false, typeof(void), typeof(string))
            && Hook("OnCreateTooltipLate", typeof(Action<RichTextBuilder, GameItem>))
            && Hook("OnCreateTooltipEarly", typeof(Action<RichTextBuilder, GameItem>));

        private static bool CheckSplit() =>
            Method(typeof(SlotMarker).GetMethod("TryAcceptOnce", new[] { typeof(int) }),
                typeof(SlotMarker), "TryAcceptOnce", false, typeof(int), typeof(int))
            && Member(typeof(SlotMarker).GetField("item", Any), typeof(GameItem), false)
            && Member(typeof(SlotMarker).GetField("inventory", Any), typeof(GameInventory), false)
            && Member(typeof(SlotMarker).GetField("targetItem", Any), typeof(GameItem), false)
            && Member(typeof(SlotMarker).GetField("numTransfer", Any), typeof(int), false)
            && Method(typeof(GameItem).GetMethod("GetSplitItem", new[] { typeof(int) }),
                typeof(GameItem), "GetSplitItem", false, typeof(GameItem), typeof(int));

        private static bool CheckDurability()
        {
            try
            {
                return CheckDurabilityMethods() && CheckDurabilityItems();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool CheckDurabilityMethods() =>
            Method(typeof(DurabilityHelper).GetMethod("SetDurability", new[]
                {
                    typeof(GameItem), typeof(int), typeof(int), typeof(int)
                }), typeof(DurabilityHelper), "SetDurability", true, typeof(void),
                typeof(GameItem), typeof(int), typeof(int), typeof(int))
            && Method(typeof(DurabilityHelper).GetMethod("SetDurability", new[]
                {
                    typeof(GameItem), typeof(int), typeof(int), typeof(int), typeof(int)
                }), typeof(DurabilityHelper), "SetDurability", true, typeof(void),
                typeof(GameItem), typeof(int), typeof(int), typeof(int), typeof(int))
            && Method(typeof(DurabilityHelper).GetMethod("CreateIngotTooltip", new[]
                {
                    typeof(RichTextBuilder), typeof(GameItem)
                }), typeof(DurabilityHelper), "CreateIngotTooltip", true, typeof(void),
                typeof(RichTextBuilder), typeof(GameItem))
            && Method(typeof(DurabilityHelper).GetMethod("FeatureDurability", Type.EmptyTypes),
                typeof(DurabilityHelper), "FeatureDurability", true, typeof(ItemFeature))
            && Method(typeof(GameItem).GetMethod("FindItemFeatureByID", new[] { typeof(string) }),
                typeof(GameItem), "FindItemFeatureByID", false, typeof(ItemFeature), typeof(string))
            && Method(typeof(GameItem).GetMethod("AddItemFeature", new[] { typeof(ItemFeature) }),
                typeof(GameItem), "AddItemFeature", false, typeof(void), typeof(ItemFeature));

        private static bool CheckDurabilityItems() =>
            Method(typeof(GameItem).GetMethod("IsTag", new[] { typeof(string) }),
                typeof(GameItem), "IsTag", false, typeof(bool), typeof(string))
            && Method(typeof(GameItem).GetMethod("GetTagReadonly", new[] { typeof(string) }),
                typeof(GameItem), "GetTagReadonly", false, typeof(TagState), typeof(string))
            && Method(typeof(TagState).GetMethod("GetInt", Type.EmptyTypes),
                typeof(TagState), "GetInt", false, typeof(int))
            && Method(typeof(DurabilityHelper).GetMethod("GetMaxDurability", new[] { typeof(GameItem) }),
                typeof(DurabilityHelper), "GetMaxDurability", true, typeof(int), typeof(GameItem))
            && Method(typeof(DurabilityHelper).GetMethod("GetDefDurability", new[] { typeof(GameItem) }),
                typeof(DurabilityHelper), "GetDefDurability", true, typeof(int), typeof(GameItem))
            && Method(typeof(DurabilityHelper).GetMethod("ChangeDurability", new[] { typeof(GameItem), typeof(int) }),
                typeof(DurabilityHelper), "ChangeDurability", true, typeof(void), typeof(GameItem), typeof(int))
            && Member(typeof(GameItem).GetProperty("identifier", Any), typeof(string), false)
            && Member(typeof(PlayerStore).GetProperty("HasInstance", Any), typeof(bool), true)
            && Member(typeof(PlayerStore).GetProperty("Instance", Any), typeof(PlayerStore), true)
            && Method(typeof(PlayerStore).GetMethod("FindAllItem", new[] { typeof(bool) }),
                typeof(PlayerStore), "FindAllItem", false, typeof(List<GameItem>), typeof(bool));
    }
}

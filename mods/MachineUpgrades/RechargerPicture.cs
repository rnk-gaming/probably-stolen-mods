using System;
using System.Collections.Generic;
using System.Reflection;
using LocalMods;
using UnityEngine;

namespace MachineUpgrades
{
    internal static class RechargerPicture
    {
        // The game lays out batteries and lamps in one row at 16-pixel intervals. The cover
        // and the original four pairs fit. Leave the actual inventory and the game's list intact.
        private const int RowWidth = 4 * 16;
        internal static Func<FieldInfo> FindPosition = () =>
            typeof(ItemSpriteModifier).GetField(nameof(ItemSpriteModifier.position), BindingFlags.Public
                | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        private static Func<ItemSpriteModifier, Vector2> position;

        internal static bool Prepare()
        {
            FieldInfo field = FindPosition();
            position = typeof(ItemSpriteModifier).IsValueType && MemberShape.Field(field, typeof(Vector2), false)
                && field.DeclaringType == typeof(ItemSpriteModifier)
                && field.Name == nameof(ItemSpriteModifier.position) && field.IsPublic ? ReadPosition : null;
            return position != null;
        }

        private static Vector2 ReadPosition(ItemSpriteModifier part) => part.position;

        internal static void Attach(GameItem item)
        {
            var original = item.getItemSpriteModifierForItemFunc;
            if (original != null)
                item.getItemSpriteModifierForItemFunc = machine => Visible(original(machine));
        }

        private static List<ItemSpriteModifier> Visible(List<ItemSpriteModifier> parts)
        {
            if (!MachineUpgradesMod.Running || parts == null || parts.Count <= 9)
                return parts;
            try
            {
                var visible = new List<ItemSpriteModifier>(9);
                for (int i = 0; i < parts.Count; i++)
                {
                    if (position(parts[i]).x < RowWidth)
                        visible.Add(parts[i]);
                }
                return visible;
            }
            catch (Exception error)
            {
                Storage.Fault("limiting recharger pictures", error);
                return parts;
            }
        }
    }
}

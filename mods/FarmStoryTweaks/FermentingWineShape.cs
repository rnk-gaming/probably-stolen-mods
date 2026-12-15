using System;
using System.Reflection;
using LocalMods;

namespace FarmStoryTweaks
{
    internal static class FermentingWineShape
    {
        internal static bool Fits(MethodInfo start) =>
            MemberShape.DeclaredMethod(start, typeof(WineHelper), "StartFermentation", true,
                typeof(void), typeof(GameItem))
            && ModStatusFits() && ItemFits();

        private static bool ModStatusFits() =>
            MemberShape.DeclaredMethod(typeof(ModHelper).GetMethod("IsModRunning", new[] { typeof(string) }),
                typeof(ModHelper), "IsModRunning", true, typeof(bool), typeof(string));

        private static bool ItemFits() =>
            ItemProperty("identifier", typeof(string), false)
            && ItemProperty("useSpriteFromMod", typeof(bool), true)
            && ItemProperty("spriteAtlasPath", typeof(string), false)
            && ItemProperty("spritePath", typeof(string), false)
            && MemberShape.DeclaredMethod(typeof(GameItem).GetMethod("GetTagReadonly", new[] { typeof(string) }),
                typeof(GameItem), "GetTagReadonly", false, typeof(TagState), typeof(string))
            && MemberShape.DeclaredMethod(typeof(TagState).GetMethod("GetInt", Type.EmptyTypes),
                typeof(TagState), "GetInt", false, typeof(int))
            && MemberShape.DeclaredMethod(typeof(GameItem).GetMethod("SetSprite",
                new[] { typeof(string), typeof(string) }), typeof(GameItem), "SetSprite", false,
                typeof(GameItem), typeof(string), typeof(string))
            && MemberShape.Method(typeof(GameItem).GetMethod("Validate", Type.EmptyTypes), typeof(void), false, true);

        private static bool ItemProperty(string name, Type type, bool writable)
        {
            PropertyInfo property = typeof(GameItem).GetProperty(name);
            return MemberShape.Property(property, type, false, true, true)
                && (!writable || MemberShape.Method(property.GetSetMethod(), typeof(void), false, true, type));
        }
    }
}

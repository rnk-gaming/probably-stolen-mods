using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace Backpacks
{
    // The game's Item Spawner makes its icons through a factory entry point that our
    // item patch does not see. Replace the placeholder for our two ids with our picture.
    [HarmonyPatch]
    internal static class OwnPackSpawnerIconPatch
    {
        internal static MethodBase TargetMethod() => AccessTools.Method("CustomUIItemSpawner:ResolveIcon",
            new[] { typeof(string) });
        internal static bool Prepare() => ReportNotes.Fits(TargetMethod() is MethodInfo method && method.IsStatic
            && method.ReturnType == typeof(Sprite), "CustomUIItemSpawner.ResolveIcon has changed.");
        internal static void Postfix(string identifier, ref Sprite __result)
        {
            try
            {
                Sprite ours = OwnPacks.Icon(identifier);
                if ((object)ours != null)
                    __result = ours;
            }
            catch (Exception error)
            {
                Storage.Fault("own pack spawner icon", error);
            }
        }
    }

    // Some of the game's windows show an item by copying its picture's atlas path and
    // sprite name onto a new item with the ordinary routine (the list of backpacks to
    // take when leaving the shop does). For an item with a picture from a mod the atlas
    // path is the mod's id, which that routine cannot load, and the game shows its
    // question mark. When the path is our own mod's id
    // and the name is one of our pictures, the game's own routine for mod pictures is
    // used in its place.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.SetSpriteAndShape), new[] { typeof(string), typeof(string) })]
    internal static class OwnPackCopiedPicturePatch
    {
        internal static Func<GameItem, string, string, GameItem> FromMod = (item, mod,
            key) => item.SetSpriteAndShapeFromMod(mod, key);

        internal static bool Prefix(GameItem __instance, string spriteAtlasPath, string spritePath,
            ref GameItem __result)
        {
            try
            {
                if (!OwnPacks.Ours(spriteAtlasPath, spritePath))
                    return true;
                __result = FromMod(__instance, OwnPacks.PictureOwner, spritePath);
                return false;
            }
            catch (Exception error)
            {
                Storage.Fault("own pack copied picture", error);
                return true;
            }
        }
    }
}

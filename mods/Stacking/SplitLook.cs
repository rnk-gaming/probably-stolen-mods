using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Every stacking engine receives a directory item when it splits a stack.
    internal static class SplitLook
    {
        internal static Func<bool> ShapeFits = Fits;
        internal static bool Installed;
        private static bool gaveUp;

        internal static bool Fits() =>
            PatchSupport.MethodFits(AccessTools.Method(typeof(GameItem), "GetSplitItem", new[] { typeof(int) }),
                typeof(GameItem), false, true, typeof(int))
            && ItemProperty("shape", typeof(GridShape))
            && ItemProperty("spritePath", typeof(string)) && ItemProperty("spriteAtlasPath", typeof(string))
            && ItemProperty("useSpriteFromMod", typeof(bool))
            && ItemMember("state", typeof(TagSystem)) && ItemMember("modifiedState", typeof(TagSystem))
            && ItemMember("identifier", typeof(string)) && ItemMember("parentInventory", typeof(GameInventory))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GameItem), "SetSprite",
                new[] { typeof(string), typeof(string) }),
                typeof(GameItem), false, true, typeof(string), typeof(string))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GameItem), "SetShape", new[] { typeof(GridShape) }),
                typeof(GameItem), false, true, typeof(GridShape))
            && MemberShape.Property(typeof(GridShape).GetProperty("width"), typeof(int), false, true, true)
            && MemberShape.Property(typeof(GridShape).GetProperty("height"), typeof(int), false, true, true)
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GridShape), "GetLocal",
                new[] { typeof(int), typeof(int) }),
                typeof(byte), false, true, typeof(int), typeof(int))
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GridShape), "Clone", Type.EmptyTypes),
                typeof(GridShape), false, true)
            && typeof(GridShapeBuilder).GetConstructor(new[] { typeof(GridShape) }) != null
            && PatchSupport.MethodFits(AccessTools.Method(typeof(GridShapeBuilder), "SetPosition",
                new[] { typeof(int), typeof(int) }), typeof(GridShapeBuilder), false, true, typeof(int), typeof(int));

        private static bool ItemProperty(string name, Type type)
        {
            PropertyInfo property = typeof(GameItem).GetProperty(name);
            return MemberShape.Property(property, type, false, true, true)
                && PatchSupport.MethodFits(property.GetSetMethod(), typeof(void), false, true, type);
        }

        private static bool ItemMember(string name, Type type) =>
            MemberShape.Member((MemberInfo)typeof(GameItem).GetProperty(name) ?? typeof(GameItem).GetField(name),
                type, false);

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                if (!Bridge.Active || Installed || gaveUp)
                    return;
                if (!ShapeFits())
                {
                    gaveUp = true;
                    Bridge.Reject("split look shape", "the game's split or appearance is laid out differently; "
                        + "split items' pictures and shapes were not patched.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                target = AccessTools.Method(typeof(GameItem), "GetSplitItem", new[] { typeof(int) });
                postfix = AccessTools.Method(typeof(SplitLook), nameof(Postfix));
                harmony.Patch(target, postfix: new HarmonyMethod(postfix) { priority = Priority.Last });
                Installed = true;
                Bridge.Report("split look installed", "an item split off a stack keeps its picture and shape.");
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, target, postfix,
                    "removing an incomplete split appearance patch", Bridge.Fault);
                Bridge.Fault("connecting split items' pictures and shapes", error);
            }
        }

        // The loader removes all patches under Bridge.HarmonyId before enabling again.
        internal static void Reset() => Installed = gaveUp = false;

        private static void Postfix(GameItem __instance, GameItem __result)
        {
            try
            {
                if (!Installed || !Bridge.Active || __instance == null || __result == null
                    || ReferenceEquals(__instance, __result) || __result.parentInventory != null
                    || __instance.identifier != __result.identifier)
                    return;
                // The directory can return a fresh item before any other mod copies its pin.
                bool pinned = __instance.state?.IsTag(Rules.PinTag) == true;
                CopyPin(__result.state, pinned);
                CopyPin(__result.modifiedState, pinned);
                Apply(__result, __instance.useSpriteFromMod, __instance.spriteAtlasPath,
                    __instance.spritePath, __instance.shape);
            }
            catch (Exception error) { Bridge.Fault("copying a split item's picture, shape and pin", error); }
        }

        private static void CopyPin(TagSystem state, bool pinned)
        {
            if (state == null || state.IsTag(Rules.PinTag) == pinned)
                return;
            if (pinned)
                state.EnableTag(Rules.PinTag);
            else
                state.DisableTag(Rules.PinTag);
        }

        internal static bool SameShape(GridShape a, GridShape b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null || a.width != b.width || a.height != b.height)
                return false;
            for (int x = 0; x < a.width; x++)
                for (int y = 0; y < a.height; y++)
                    if (a.GetLocal(x, y) != b.GetLocal(x, y))
                        return false;
            return true;
        }

        // Build the detached shape before writing. Restore the original properties
        // if a setter fails after changing the item, so a failed copy is not partial.
        // The restore writes the properties only; it does not run the game's validation again.
        internal static void Apply(GameItem item, bool modSprite, string atlas, string sprite, GridShape shape)
        {
            bool oldModSprite = item.useSpriteFromMod;
            string oldAtlas = item.spriteAtlasPath, oldSprite = item.spritePath;
            GridShape oldShape = item.shape;
            bool picture = oldModSprite != modSprite || oldAtlas != atlas || oldSprite != sprite;
            // A stack without a shape gives nothing to copy.
            bool outline = shape != null && !SameShape(shape, oldShape);
            if (!picture && !outline)
                return;
            // A consumed unit can be restored in place; only detached units start at the origin.
            GridShape copy = !outline ? null : item.parentInventory == null
                ? new GridShapeBuilder(shape).SetPosition(0, 0) : shape;
            try
            {
                if (picture)
                {
                    item.useSpriteFromMod = modSprite;
                    item.SetSprite(atlas, sprite);
                }
                if (outline)
                    item.SetShape(copy);
            }
            catch
            {
                item.useSpriteFromMod = oldModSprite;
                item.spriteAtlasPath = oldAtlas;
                item.spritePath = oldSprite;
                item.shape = oldShape;
                throw;
            }
        }
    }
}

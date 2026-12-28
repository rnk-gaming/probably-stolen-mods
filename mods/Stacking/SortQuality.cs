using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static class SortQuality
    {
        // The scanner checks that reflected members belong to a named game type.
        internal static Func<(MethodInfo Pack, FieldInfo Items, FieldInfo Rotate)> FindPack = () =>
        {
            Type context = AccessTools.TypeByName("InventorySortHelper+Context");
            return (AccessTools.DeclaredMethod(typeof(InventorySortHelper), "PackShelves"),
                AccessTools.Field(context, "movingItems"), AccessTools.Field(context, "autoRotate"));
        };
        private static Func<object, List<GameItem>> movingItems;
        private static Func<object, bool> autoRotate;
        private static bool tried;

        internal static void TryInstall()
        {
            if (!Bridge.Active || tried)
                return;
            tried = true;
            Harmony harmony = null;
            MethodInfo target = null, prefix = null;
            try
            {
                var (pack, items, rotate) = FindPack();
                target = pack;
                if (!Bind(target, items, rotate))
                {
                    Bridge.Report("sort quality shape", "the game's shelf packing is laid out differently; "
                        + "sorting by quality was not patched.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                prefix = AccessTools.DeclaredMethod(typeof(SortQuality), nameof(Prefix));
                harmony.Patch(target, prefix: new HarmonyMethod(prefix) { priority = Priority.First });
            }
            catch (Exception error)
            {
                movingItems = null;
                autoRotate = null;
                PatchSupport.Remove(harmony, target, prefix, "removing an incomplete quality sort patch", Bridge.Fault);
                Bridge.Fault("connecting sorting by quality", error, true);
            }
        }

        private static bool Bind(MethodInfo target, FieldInfo items, FieldInfo rotate)
        {
            if (!MemberShape.Method(target, typeof(List<(GameItem, GridShape)>), true) || !target.IsPrivate)
                return false;
            ParameterInfo[] arguments = target.GetParameters();
            if (arguments.Length != 1)
                return false;
            Type context = arguments[0].ParameterType;
            if (!context.IsClass || !context.IsNestedPrivate || context.DeclaringType != target.DeclaringType)
                return false;

            if (!MemberShape.Field(items, typeof(List<GameItem>), false) || items.DeclaringType != context
                || !MemberShape.Field(rotate, typeof(bool), false) || rotate.DeclaringType != context)
                return false;
            movingItems = CachedFieldReader.Instance<object, List<GameItem>>(items);
            autoRotate = CachedFieldReader.Instance<object, bool>(rotate);
            return true;
        }

        // The loader removes all patches under Bridge.HarmonyId before enabling again.
        internal static void Reset()
        {
            tried = false;
            movingItems = null;
            autoRotate = null;
        }

        private static void Prefix(object __0)
        {
            try
            {
                if (Bridge.Active && movingItems != null)
                    Reorder(movingItems(__0), autoRotate(__0));
            }
            catch (Exception error) { Bridge.Fault("sorting by quality", error, true); }
        }

        private static void Reorder(List<GameItem> items, bool rotate)
        {
            if (items.Count < 2)
                return;

            // Plan every run before touching the shared list. A later bad item must
            // leave the original order intact for packing, fallback and Undo.
            GameItem[] order = null;
            int start = 0;
            var footprint = Footprint(items[0], rotate);
            for (int end = 1; end <= items.Count; end++)
            {
                var next = end == items.Count ? default : Footprint(items[end], rotate);
                if (end < items.Count && next == footprint)
                    continue;
                if (end - start > 1)
                {
                    order ??= items.ToArray();
                    var run = Enumerable.Range(start, end - start).Select(index => items[index]);
                    int position = start;
                    // Packing starts at the chosen corner and walks the list forwards.
                    foreach (GameItem item in run.OrderByDescending(SortMarks.Read))
                        order[position++] = item;
                }
                start = end;
                footprint = next;
            }

            if (order == null)
                return;
            for (int i = 0; i < order.Length; i++)
                if (!ReferenceEquals(items[i], order[i]))
                    items[i] = order[i];
        }

        private static (string Id, int Width, int Height) Footprint(GameItem item, bool rotate)
        {
            GridShape shape = item.modifiedShape;
            int width = shape.globalWidth, height = shape.globalHeight;
            return rotate && width < height ? (item.identifier, height, width) : (item.identifier, width, height);
        }
    }
}

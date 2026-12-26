using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace AutoBottler
{
    internal static class BottlerPicturePatches
    {
        private const string Owner = "mod.rnk.auto-bottler.pictures";
        private static readonly ConditionalWeakTable<GameItem, BottlerLamps> lamps = new();
        private static readonly ConditionalWeakTable<GameInventory, BottlerLamps> stocks = new();

        internal static (MethodInfo Redraw, MethodInfo Changed) Targets()
        {
            var redraw = AccessTools.DeclaredMethod(typeof(GameItemElement), "ValidateSelectLocked",
                new[] { typeof(bool) });
            var changed = AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.ValidateShapeState),
                Type.EmptyTypes);
            if (!Fits(redraw) || !Fits(changed))
                throw new InvalidOperationException("The Auto Bottler redraw or item validation hook differs.");
            return (redraw, changed);
        }

        internal static void Install()
        {
            var (redraw, changed) = Targets();
            var harmony = new Harmony(Owner);
            try
            {
                AddPostfix(harmony, redraw, nameof(Redrawn));
                AddPostfix(harmony, changed, nameof(Changed));
            }
            catch
            {
                BottlerMod.Guard("removing incomplete Auto Bottler picture patches", Remove);
                throw;
            }
        }

        private static bool Fits(MethodInfo method) =>
            MemberShape.Method(method, typeof(void), isStatic: false) && !method.IsAbstract;

        private static void AddPostfix(Harmony harmony, MethodInfo target, string name) =>
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(BottlerPicturePatches), name));

        internal static void Remove() => new Harmony(Owner).UnpatchAll(Owner);

        internal static BottlerLamps Attach(GameItem item, UnityEngine.Sprite dark, BottlerRun run, Func<bool> canRun,
            GameInventory[] storages, Action<Stop, Stop> refreshWindow = null)
        {
            var picture = new BottlerLamps(item, dark, run, canRun, refreshWindow);
            lamps.Add(item, picture);
            foreach (var inventory in storages)
            {
                stocks.Add(inventory, picture);
                inventory.onSlotAddItemEndFunc += (_, _, _) => picture.Refresh();
                inventory.onSlotRemoveItemEndFunc += (_, _, _) => picture.Refresh();
            }
            item.onLoaded += _ => picture.Refresh();
            return picture;
        }

        internal static void RefreshAll() =>
            BottlerMod.Guard("refreshing Auto Bottlers after a setting change", RefreshAllMachines);

        private static void RefreshAllMachines()
        {
            if (!BottlerMod.Enabled)
                return;
            foreach (var entry in lamps)
                BottlerMod.Guard("refreshing an Auto Bottler after a setting change", () =>
                {
                    if (BottlerLamps.Alive(entry.Key))
                        entry.Value.Refresh();
                });
        }

        private static void Redrawn(GameItemElement __instance)
        {
            if (BottlerMod.Enabled && lamps.TryGetValue(__instance, out var picture))
                picture.Draw();
        }

        private static void Changed(GameItem __instance)
        {
            try
            {
                // Validation can catch in-place changes. A refill or recharge may skip it, so readiness
                // is also checked on item additions and removals, load, run completion, window open and each night.
                if (BottlerMod.Enabled && __instance.parentInventory is GameInventory parent
                    && stocks.TryGetValue(parent, out var picture))
                    picture.Refresh();
            }
            catch (Exception error)
            {
                BottlerMod.Fault("refreshing the Auto Bottler after an item change", error);
            }
        }
    }
}

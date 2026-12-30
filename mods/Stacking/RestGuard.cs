using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Economy returns the unused part even when it found no home for it. Only
    // that detached, live remainder belongs to this guard; placed goods stay put.
    internal static class RestGuard
    {
        private const int Destinations = 4;
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.StackUse");
        internal static Func<MethodInfo> FindSettle = () => AccessTools.Method("StationEconomy.StackUse:Settle");
        internal static Func<FieldInfo> FindUsedItem = () => AccessTools.Field("StationEconomy.StackUseSnap:It");
        internal static Func<FieldInfo> FindInventory = () => AccessTools.Field("StationEconomy.StackUseSnap:Inv");
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Func<GameInventory> Main = () =>
            EmporiumEntry.Instance == null ? null : EmporiumEntry.Instance.invElement;
        internal static Func<GameInventory> Back = () =>
            EmporiumEntry.Instance == null ? null : EmporiumEntry.Instance.backInvinvElement;
        internal static Func<GameInventory> BackCounter = () =>
            EmporiumEntry.Instance == null ? null : EmporiumEntry.Instance.backInvinvElementCounter;
        internal static Func<GameInventory, GameItem, int, GameItem, List<SlotMarker>, int> SpaceFor = RestSpace.Count;
        internal static Func<GameInventory, GameItem, int, int> Place =
            (inventory, item, amount) => GraphUtils.TryAcceptAll(inventory, item, amount);
        internal static Action<GameItem, int> SetCount = ItemAccess.SetCount;
        // The game's own routine after a count has changed, so that what is drawn follows.
        internal static Action<GameItem> Redraw = ItemAccess.Redraw;
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch =
            (harmony, target, postfix) => harmony.Patch(target, postfix: postfix);
        internal static bool Installed;
        private static bool gaveUp;
        private static FieldInfo usedItem, inventory;
        private static Func<object, GameItem> readUsedItem;
        private static Func<object, GameInventory> readInventory;
        private static int events;

        internal static bool Fits(Type type, MethodInfo method, FieldInfo item, FieldInfo inv)
        {
            if (type == null || !type.IsAbstract || !type.IsSealed || type.ContainsGenericParameters
                || method == null || method.DeclaringType != type || method.Name != "Settle" || !method.IsStatic
                || method.ContainsGenericParameters || method.ReturnType != typeof(GameItem))
                return false;
            ParameterInfo[] args = method.GetParameters();
            if (args.Length != 1 || args[0].ParameterType.FullName != "StationEconomy.StackUseSnap")
                return false;
            Type snap = args[0].ParameterType;
            return item != null && item.Name == "It" && !item.IsStatic && item.FieldType == typeof(GameItem)
                && item.DeclaringType.IsAssignableFrom(snap)
                && inv != null && inv.Name == "Inv" && !inv.IsStatic
                && typeof(GameInventory).IsAssignableFrom(inv.FieldType)
                && inv.DeclaringType.IsAssignableFrom(snap);
        }

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                if (!Bridge.Active || Installed || gaveUp || !Bridge.Running())
                    return;
                Type type = FindType();
                if (type == null)
                    return; // Assemblies can arrive after this mod.
                target = FindSettle();
                FieldInfo item = FindUsedItem(), inv = FindInventory();
                if (!Fits(type, target, item, inv))
                {
                    gaveUp = true;
                    Bridge.Reject("rest shape", "Station Economy's used stack settlement is laid out differently; "
                        + "the rest guard was not patched.");
                    return;
                }
                usedItem = item;
                inventory = inv;
                readUsedItem = LocalMods.CachedFieldReader.Instance<object, GameItem>(item);
                readInventory = LocalMods.CachedFieldReader.Instance<object, GameInventory>(inv);
                harmony = new Harmony(Bridge.HarmonyId);
                postfix = AccessTools.Method(typeof(RestGuard), nameof(Postfix));
                Patch(harmony, target, new HarmonyMethod(postfix));
                Installed = true;
                Bridge.Report("rest installed", "the rest of a used stack is never lost "
                    + "(with Station Economy's stacking).");
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                usedItem = inventory = null;
                readUsedItem = null;
                readInventory = null;
                PatchSupport.Remove(harmony, target, postfix, "removing an incomplete rest patch", Bridge.Fault);
                Bridge.Fault("connecting the rest guard to Station Economy", error);
            }
        }

        internal static void Reset()
        {
            Installed = gaveUp = false;
            usedItem = inventory = null;
            readUsedItem = null;
            readInventory = null;
            events = 0;
        }

        // A postfix only: an exception thrown by Economy itself is never swallowed.
        private static void Postfix(object __0, GameItem __result)
        {
            try
            {
                if (!Installed || !Bridge.On() || ReferenceEquals(__result, null)
                    || Gone(__result) || __result.unitCount <= 0 || __result.parentInventory != null)
                    return;
                // Both room checks count the extra destinations even when optional rescue is off.
                if (!Rules.HasUseCount(__result) && !WeaponStacks.IsWeapon(__result)
                    && !Bridge.Switch("save_stack_rest"))
                    return;
                int count = __result.unitCount, left = count;
                string identifier = __result.identifier;
                int[] unplaced = new int[Destinations];
                for (int step = 0; step < unplaced.Length; step++)
                {
                    if (left > 0)
                        left = PlaceStep(() => __0 == null ? null : readInventory(__0), __result, left, step, false);
                    unplaced[step] = left;
                }
                bool returned = false;
                if (left > 0 && __result.parentInventory == null && !Gone(__result))
                {
                    GameItem used = __0 == null ? null : readUsedItem(__0);
                    if (!ReferenceEquals(used, null) && !ReferenceEquals(used, __result)
                        && !Gone(used) && used.parentInventory != null)
                    {
                        ReturnUnplaced(used, __result, left);
                        returned = true;
                        try
                        {
                            Redraw(used);
                        }
                        catch (Exception error)
                        {
                            Bridge.Fault("redrawing a stack that took its rest back", error);
                        }
                    }
                }
                if (events < 20)
                {
                    events++;
                    Bridge.Log?.Invoke("[Stacking] the rest of a used stack found no room: "
                        + Rules.RestMessage(count, unplaced, returned, identifier));
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("saving the rest of a used stack", error);
            }
        }

        private static void ReturnUnplaced(GameItem used, GameItem rest, int left)
        {
            int before = used.unitCount;
            try
            { ReturnToStack(used, rest, left); }
            finally
            {
                // This transfer bypasses Economy's merge. A setter can throw after crediting the units.
                if (rest.unitCount == 0 && used.unitCount - before == left && PaidPrice.Read(rest) is int share)
                    PaidPrice.Set(used, checked((PaidPrice.Read(used) ?? 0) + share));
            }
        }

        internal static bool HasRoom(GameItem item, GameItem other, int left, List<SlotMarker> reserved,
            bool direct = false)
        {
            GameInventory home = item.parentInventory;
            var seen = new HashSet<GameInventory>();
            // Economy tries home and back. MoveItemToBackCounter tries back again.
            // Only our postfix can then use main and the back counter.
            bool economy = !direct && Runtime.Mode == StackMode.Economy;
            int destinations = economy && !Installed ? 2 : Destinations;
            for (int step = 0; step < destinations; step++)
            {
                GameInventory destination = Destination(home, step, economy);
                if (destination != null && seen.Add(destination))
                {
                    left -= direct ? RestSpace.Reserve(destination, item, left, other, reserved, true)
                        : SpaceFor(destination, item, left, other, reserved);
                    if (left <= 0)
                        return true;
                }
            }
            return false;
        }

        // The own engine places in the same order as the rescue postfix.
        internal static int PlaceRest(GameInventory home, GameItem rest, int left, out int placed)
        {
            placed = 0;
            for (int step = 0; step < Destinations && left > 0; step++)
            {
                int before = rest.unitCount;
                try
                {
                    left = PlaceStep(() => home, rest, left, step, true);
                }
                finally
                {
                    // Credit units transferred out, even when placement faults. A
                    // live placed remainder is counted separately by its caller.
                    int remaining = Gone(rest) ? 0 : rest.unitCount;
                    placed += Math.Max(0, before - remaining);
                }
            }
            return left;
        }

        private static GameInventory Destination(GameInventory home, int step, bool economy = false) => step switch
        {
            0 => home,
            1 => economy ? Back() : Main(),
            2 => economy ? Main() : Back(),
            _ => BackCounter()
        };

        private static int PlaceStep(Func<GameInventory> home, GameItem rest, int left, int step, bool own)
        {
            try
            {
                GameInventory destination = Destination(step == 0 ? home() : null, step);
                if (destination != null)
                {
                    int answer = Place(destination, rest, left);
                    if (answer < 0 || answer > left)
                        throw new InvalidOperationException("Unexpected unplaced unit count.");
                    if (own && answer == 0 && !Gone(rest) && rest.parentInventory == null && rest.unitCount > 0)
                        throw new InvalidOperationException("Placement left a live detached remainder.");
                    if (answer > 0 && (Gone(rest) || rest.parentInventory != null || rest.unitCount != answer))
                        throw new InvalidOperationException(
                            "The detached remainder does not match the unplaced unit count.");
                    left = Rules.RestLeft(left, answer);
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("saving the rest of a used stack", error);
                // A failed placement may have moved units already. Only the detached,
                // live remainder may continue to the next destination.
                if (Gone(rest) || rest.parentInventory != null)
                    left = 0;
                else
                {
                    int remaining = rest.unitCount;
                    if (remaining > left)
                        throw new InvalidOperationException("The remainder grew during placement.");
                    left = Math.Max(0, remaining);
                }
            }
            return left;
        }

        internal static void ReturnToStack(GameItem used, GameItem rest, int left, bool reportFault = true)
        {
            int before = used.unitCount, total = checked(before + left);
            try
            {
                // Empty before crediting. Keep the empty object rather than calling
                // Destroy and involving another mod's destruction patches.
                SetCount(rest, 0);
                if (rest.unitCount != 0)
                    throw new InvalidOperationException("The remainder count was not cleared.");
                SetCount(used, total);
                if (used.unitCount != total)
                    throw new InvalidOperationException("The stack did not retain the rescued units.");
            }
            catch (Exception error)
            {
                if (reportFault)
                    Bridge.Fault("saving the rest of a used stack", error);
                // A setter may throw after its write. Restore only the units that
                // were not credited, so an already completed transfer is not doubled.
                int credited = used.unitCount - before;
                if (credited == 0)
                    RestoreCount(rest, left);
                else if (credited == left)
                    RestoreCount(rest, 0);
                throw;
            }
        }

        internal static void RestoreSplit(GameItem item, GameItem rest, int total, int placed, bool placing,
            string context)
        {
            try
            {
                if (!placing)
                {
                    if (rest != null && !ReferenceEquals(rest, item))
                    {
                        RestoreCount(rest, 0);
                        if (rest.unitCount != 0)
                            throw new InvalidOperationException("The invalid split remainder could not be emptied.");
                    }
                    RestoreCount(item, total);
                }
                // Only detached units may be returned; placement can have moved some
                // before failing, and those units must not be credited twice.
                else if (!Gone(rest) && rest.parentInventory == null && rest.unitCount > 0)
                    ReturnToStack(item, rest, rest.unitCount);
            }
            finally
            {
                long accounted = (long)item.unitCount + placed;
                if (rest != null && !ReferenceEquals(rest, item) && !Gone(rest))
                    accounted += rest.unitCount;
                if (accounted < total)
                    EngineRules.Fault("accounting for " + item.identifier + " after " + context,
                        new InvalidOperationException((total - accounted)
                            + " units could not be accounted for after restoring the count."));
            }
        }

        internal static void RestoreCount(GameItem item, int count)
        {
            // Retry a transient setter failure once, inspecting after each attempt.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (item.unitCount != count)
                        SetCount(item, count);
                    if (item.unitCount == count)
                        return;
                }
                catch (Exception error)
                {
                    Bridge.Fault("saving the rest of a used stack", error);
                }
            }
        }
    }
}

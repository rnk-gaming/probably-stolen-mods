using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Only a successful Take owns an item. Crossed instance/target roles share that ownership.
    internal static class NestedUseGuard
    {
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.StackUse");
        internal static Func<MethodInfo> FindTake = () => AccessTools.Method("StationEconomy.StackUse:Take");
        internal static Func<MethodInfo> FindSettle = () => AccessTools.Method("StationEconomy.StackUse:Settle");
        internal static Func<FieldInfo> FindBulk = () => AccessTools.Field("StationEconomy.StackUse:Bulk");
        internal static Func<FieldInfo> FindBulkIds = () => AccessTools.Field("StationEconomy.StackUse:BulkIds");
        internal static Func<FieldInfo> FindPackIds = () => AccessTools.Field("StationEconomy.StackUse:PackIds");
        internal static Func<FieldInfo[]> FindFields = () => new[]
        {
            AccessTools.Field("StationEconomy.StackUseSnap:It"), AccessTools.Field("StationEconomy.StackUseSnap:N"),
            AccessTools.Field("StationEconomy.StackUseSnap:St"), AccessTools.Field("StationEconomy.StackUseSnap:Inv")
        };
        internal static bool Installed;
        private static bool tried;
        private static AccessTools.FieldRef<bool> bulk;
        private static HashSet<string> bulkIds, packIds;
        private static Func<object, GameItem> item;
        private static FastInvokeHandler settleDeferred;

        internal static bool On() => Installed && Runtime.Mode == StackMode.Economy && Bridge.On();

        // Keep the live sets. Station Economy Compatibility can add materials while the game runs.
        internal static bool RepeatMaterial(GameItem source, GameItem target) =>
            (bulkIds?.Contains(source?.identifier) == true
                || (packIds?.Contains(source?.identifier) == true && PackedMaterials.IsPack(target)
                    && MaterialCompactorHelper.MaterialIdOf(target) == source.identifier))
            && Bridge.SkipsUse(source);

        private static HashSet<string> Materials(Type type, string name, Func<FieldInfo> find)
        {
            try
            {
                FieldInfo field = find();
                if (field != null && field.DeclaringType == type && field.Name == name
                    && field.IsPrivate && field.IsInitOnly
                    && LocalMods.MemberShape.Field(field, typeof(HashSet<string>), true)
                    && field.GetValue(null) is HashSet<string> ids)
                    return ids;
                Bridge.Reject(name, "Station Economy's " + name + " list could not be read. "
                    + "Stacks it skips will be used one unit at a time.");
            }
            catch (Exception error) { Bridge.Fault("reading Station Economy's " + name, error); }
            return null;
        }

        // Old weapon stacks still need protection with new stacking switched off.
        internal static bool TrackWeapon(GameItem item) => Installed && Runtime.Mode == StackMode.Economy
            && WeaponStacks.Installed && UnitCandidate.IsStack(item) && WeaponStacks.IsWeapon(item);

        internal static bool Fits(Type type, MethodInfo take, MethodInfo settle, FieldInfo bulkField,
            FieldInfo[] fields)
        {
            if (type == null || !type.IsAbstract || !type.IsSealed || type.ContainsGenericParameters
                || take == null || take.DeclaringType != type || take.Name != "Take" || !take.IsPublic
                || take.IsGenericMethod || !take.IsStatic)
                return false;
            Type snap = take.ReturnType;
            if (snap.FullName != "StationEconomy.StackUseSnap"
                || !PatchSupport.MethodFits(take, snap, true, true, typeof(GameItem))
                || settle == null || settle.DeclaringType != type || settle.Name != "Settle"
                || settle.IsGenericMethod || !settle.IsPublic
                || !PatchSupport.MethodFits(settle, typeof(GameItem), true, true, snap))
                return false;
            return fields != null && fields.Length == 4
                && Field(fields[0], snap, "It", typeof(GameItem)) && Field(fields[1], snap, "N", typeof(int))
                && Field(fields[2], snap, "St", typeof(TagSystem))
                && Field(fields[3], snap, "Inv", typeof(GameInventory))
                && bulkField != null && bulkField.DeclaringType == type && bulkField.IsPublic
                && bulkField.IsStatic && bulkField.FieldType == typeof(bool);
        }

        private static bool Field(FieldInfo field, Type type, string name, Type fieldType) =>
            field != null && field.DeclaringType == type && field.Name == name
                && field.IsPublic && !field.IsStatic && field.FieldType == fieldType;

        internal static void TryInstall()
        {
            if (Installed || tried)
                return;
            Harmony harmony = null;
            MethodInfo take = null, settle = null;
            try
            {
                if (!Bridge.Active || !Bridge.Running())
                    return;
                Type type = FindType();
                if (type == null)
                    return;
                tried = true;
                take = FindTake();
                settle = FindSettle();
                FieldInfo bulkField = FindBulk();
                FieldInfo[] fields = FindFields();
                if (!Fits(type, take, settle, bulkField, fields))
                {
                    Bridge.Reject("nested use shape", "Station Economy's stack snapshots are laid out differently; "
                        + "the nested-use guard was not patched.");
                    return;
                }
                item = LocalMods.CachedFieldReader.Instance<object, GameItem>(fields[0]);
                bulk = LocalMods.CachedFieldReader.Static<bool>(bulkField);
                settleDeferred = MethodInvoker.GetHandler(settle);
                harmony = new Harmony(Bridge.HarmonyId);
                harmony.Patch(take, prefix: Hook(nameof(TakePrefix)), postfix: Hook(nameof(TakePostfix)));
                harmony.Patch(settle, prefix: Hook(nameof(SettlePrefix)),
                    postfix: new HarmonyMethod(typeof(NestedUseGuard), nameof(SettlePostfix))
                    { priority = Priority.First },
                    finalizer: Hook(nameof(SettleFinalizer)));
                Installed = true;
                bulkIds = Materials(type, "BulkIds", FindBulkIds);
                packIds = Materials(type, "PackIds", FindPackIds);
            }
            catch (Exception error)
            {
                Installed = false;
                Remove(harmony, take, nameof(TakePrefix));
                Remove(harmony, take, nameof(TakePostfix));
                Remove(harmony, settle, nameof(SettlePrefix));
                Remove(harmony, settle, nameof(SettlePostfix));
                Remove(harmony, settle, nameof(SettleFinalizer));
                Bridge.Fault("connecting the nested-use guard", error);
            }
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(NestedUseGuard), name);
        private static void Remove(Harmony harmony, MethodInfo target, string name) =>
            PatchSupport.Remove(harmony, target, AccessTools.Method(typeof(NestedUseGuard), name),
                "removing the nested-use guard", Bridge.Fault);

        internal static void Reset()
        {
            Installed = tried = false;
            bulk = null;
            bulkIds = packIds = null;
            item = null;
            settleDeferred = null;
            TargetFrames.Current = null;
        }

        private static bool TakePrefix(GameItem __0)
        {
            try
            {
                if (!On() || TargetFrames.Current == null || bulk())
                    return true;
                for (var frame = TargetFrames.Current.Outer; frame != null; frame = frame.Outer)
                {
                    if (frame.Snapshots == null)
                        continue;
                    foreach (var snapshot in frame.Snapshots)
                        if (ReferenceEquals(snapshot.Item, __0) && !snapshot.Settled)
                        {
                            (TargetFrames.Current.Withheld ??= new List<TargetFrames.Snapshot>(2)).Add(snapshot);
                            return false;
                        }
                }
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack snapshot", error); }
            return true;
        }

        private static void TakePostfix(GameItem __0, object __result)
        {
            try
            {
                if (__result == null || TargetFrames.Current == null || (!TrackWeapon(__0) && !On()))
                    return;
                GameItem held = SnapshotItem(__result, __0);
                (TargetFrames.Current.Snapshots ??= new List<TargetFrames.Snapshot>(2))
                    .Add(new TargetFrames.Snapshot
                    {
                        Value = __result,
                        Item = held,
                        UnitValue = held.unitValue,
                        Features = Features.Copies(held.itemFeatures)
                    });
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack snapshot", error); }
        }

        private static GameItem SnapshotItem(object snapshot, GameItem original)
        {
            try
            { return item(snapshot); }
            catch (Exception error)
            {
                // Take has already captured the original item. Keep tracking its
                // price even if reading the same reference from the snapshot fails.
                Bridge.Fault("checking a nested stack snapshot", error);
                return original;
            }
        }

        // Bulk can change inside the call. If it allowed another Take, the first actual
        // settlement owns the remainder, even if Bulk is cleared before an outer postfix.
        private static bool SettlePrefix(object __0, out DuringSettlement __state)
        {
            __state = default;
            try
            {
                if (__0 == null || TargetFrames.Find(__0) is not TargetFrames.Snapshot snap)
                    return true;
                if (snap.Suppress)
                {
                    __state.Suppressed = true;
                    return false;
                }
                if (On())
                    __state.Lend(snap);
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack settlement", error); }
            return true;
        }

        private static void SettlePostfix(object __0, GameItem __result, ref DuringSettlement __state)
        {
            try
            {
                __state.Restore();
                if (__state.Suppressed || !On())
                    return;
                if (__0 == null)
                {
                    if (TargetFrames.Current?.Withheld != null)
                        foreach (var withheld in TargetFrames.Current.Withheld)
                            withheld.Deferred = true;
                    return;
                }
                var snapshot = TargetFrames.Find(__0);
                if (snapshot == null)
                    return;
                snapshot.Rest = __result;
                snapshot.Settled = true;
                if (__result == null)
                    return;
                for (var frame = TargetFrames.Current.Outer; frame != null; frame = frame.Outer)
                {
                    if (frame.Snapshots == null)
                        continue;
                    foreach (var other in frame.Snapshots)
                        if (ReferenceEquals(other.Item, snapshot.Item))
                        {
                            other.Settled = true;
                            other.Suppress = true;
                        }
                }
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack settlement", error); }
        }

        private static void SettleFinalizer(ref DuringSettlement __state)
        {
            try
            { __state.Restore(); }
            catch (Exception error) { Bridge.Fault("restoring the used item after settlement", error); }
        }

        // Economy copies the current features and price alongside its snapshot of the old tags.
        // Remember the used item before lending either field, even if settlement throws.
        private struct DuringSettlement
        {
            internal bool Suppressed;
            private GameItem used;
            private long usedPrice;
            private List<ItemFeature> usedFeatures;

            internal void Lend(TargetFrames.Snapshot snap)
            {
                usedPrice = snap.Item.unitValue;
                usedFeatures = snap.Item.itemFeatures;
                used = snap.Item;
                used.unitValue = snap.UnitValue;
                used.itemFeatures = snap.Features;
            }

            internal void Restore()
            {
                if (used == null)
                    return;
                used.unitValue = usedPrice;
                used.itemFeatures = usedFeatures;
                used = null;
            }
        }

        internal static Exception Finish(TargetFrames.Frame frame, Exception original)
        {
            if (!On() || frame.Snapshots == null)
                return original;
            foreach (var snapshot in frame.Snapshots)
            {
                if (snapshot.Deferred && !snapshot.Settled)
                {
                    // The nested postfix ran, but its owner skipped settlement (Bulk).
                    // Execute only the settlement withheld from that nested postfix.
                    try
                    { settleDeferred(null, new[] { snapshot.Value }); }
                    catch (Exception error) { Bridge.Fault("settling a deferred stack", error); }
                }
            }
            return original;
        }
    }
}

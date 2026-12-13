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
        internal static Func<FieldInfo[]> FindFields = () => new[]
        {
            AccessTools.Field("StationEconomy.StackUseSnap:It"), AccessTools.Field("StationEconomy.StackUseSnap:N"),
            AccessTools.Field("StationEconomy.StackUseSnap:St"), AccessTools.Field("StationEconomy.StackUseSnap:Inv")
        };
        internal static bool Installed;
        private static bool tried;
        private static AccessTools.FieldRef<bool> bulk;
        private static Func<object, GameItem> item;
        private static FastInvokeHandler settleDeferred;

        internal static bool On() => Installed && Runtime.Mode == StackMode.Economy && Bridge.On();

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
                    Bridge.Report("nested use shape", "Station Economy's stack snapshots are laid out differently; "
                        + "the nested-use guard was not patched.");
                    return;
                }
                item = LocalMods.CachedFieldReader.Instance<object, GameItem>(fields[0]);
                bulk = LocalMods.CachedFieldReader.Static<bool>(bulkField);
                settleDeferred = MethodInvoker.GetHandler(settle);
                harmony = new Harmony(Bridge.HarmonyId);
                harmony.Patch(take, prefix: Hook(nameof(TakePrefix)), postfix: Hook(nameof(TakePostfix)));
                harmony.Patch(settle, prefix: Hook(nameof(SettlePrefix)), postfix: Hook(nameof(SettlePostfix)));
                Installed = true;
            }
            catch (Exception error)
            {
                Installed = false;
                Remove(harmony, take, nameof(TakePrefix));
                Remove(harmony, take, nameof(TakePostfix));
                Remove(harmony, settle, nameof(SettlePrefix));
                Remove(harmony, settle, nameof(SettlePostfix));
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

        private static void TakePostfix(object __result)
        {
            try
            {
                if (!On() || __result == null || TargetFrames.Current == null)
                    return;
                GameItem held = item(__result);
                (TargetFrames.Current.Snapshots ??= new List<TargetFrames.Snapshot>(2))
                    .Add(new TargetFrames.Snapshot { Value = __result, Item = held });
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack snapshot", error); }
        }

        // Bulk can change inside the call. If it allowed another Take, the first actual
        // settlement owns the remainder, even if Bulk is cleared before an outer postfix.
        private static bool SettlePrefix(object __0, out bool __state)
        {
            __state = true;
            try
            {
                if (On() && __0 != null && TargetFrames.Find(__0) is TargetFrames.Snapshot snap && snap.Suppress)
                    __state = false;
            }
            catch (Exception error) { Bridge.Fault("checking a nested stack settlement", error); }
            return __state;
        }

        private static void SettlePostfix(object __0, GameItem __result, bool __state)
        {
            try
            {
                if (!__state || !On())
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

using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static partial class Bridge
    {
        private static AccessTools.FieldRef<bool> economyNoMerge, economySplitting, economyBulkUse;
        private static Func<GameItem, bool> economyUsable, economyLiquor;

        internal static bool EconomyChecksFakes => sellerInstalled;

        private static void BindRefusalReaders(Type stacking)
        {
            try
            {
                economyNoMerge = ReadRefusalFlag(AccessTools.Field("StationEconomy.Stacking:NoMerge"), stacking);
                economySplitting = ReadRefusalFlag(AccessTools.Field("StationEconomy.Stacking:SplitNow"), stacking);
                economyBulkUse = ReadRefusalFlag(AccessTools.Field("StationEconomy.StackUse:Bulk"),
                    stacking.Assembly.GetType("StationEconomy.StackUse"));
                economyUsable = ReadKindRule(FindUsable(), stacking);
                economyLiquor = ReadKindRule(FindLiquor(), stacking);
            }
            catch (Exception error) { Fault("connecting Station Economy's stack refusal diagnostics", error); }
        }

        private static AccessTools.FieldRef<bool> ReadRefusalFlag(FieldInfo field, Type type) =>
            field != null && field.IsStatic && field.FieldType == typeof(bool) && field.DeclaringType == type
                ? CachedFieldReader.Static<bool>(field) : null;

        private static Func<GameItem, bool> ReadKindRule(MethodInfo method, Type type) =>
            method?.DeclaringType == type && Fits(method, typeof(bool), typeof(GameItem))
                ? (Func<GameItem, bool>)method.CreateDelegate(typeof(Func<GameItem, bool>)) : null;

        private static void ResetRefusalReaders()
        {
            economyNoMerge = economySplitting = economyBulkUse = null;
            economyUsable = economyLiquor = null;
        }

        internal static bool EconomyChanging(GameItem a, GameItem b)
        {
            if ((economyNoMerge != null && economyNoMerge()) || (economySplitting != null && economySplitting())
                || (economyBulkUse != null && economyBulkUse()))
                return true;
            for (TargetFrames.Frame frame = TargetFrames.Current; frame != null; frame = frame.Outer)
                if (frame.Source == a || frame.Source == b || frame.Target == a || frame.Target == b
                    || frame.ActualSource == a || frame.ActualSource == b)
                    return true;
            return false;
        }

        // Economy leaves these pairs out of its general comparison altogether.
        internal static bool EconomySkipsPair(GameItem target, GameItem other) =>
            target.unitCount >= Rules.MaximumStack || HasOwnRule?.Invoke(target) == true
            || HasOwnRule?.Invoke(other) == true;

        internal static bool EconomyRefusesKind(GameItem item)
        {
            // Packs and gourds have a pair-specific exception to Economy's single-item rules.
            if (PackedMaterials.IsPack(item))
                return !PackedMaterials.CanStack(item);
            bool useCount = PackedUsableInstalled && EconomyAllowsUseCount(item);
            return (!useCount && (economyUsable?.Invoke(item) ?? Rules.IsLottery(item)))
                || (!Rules.WineGourd(item.identifier) && economyLiquor?.Invoke(item) == true)
                || (!WeaponStacks.HasSlots(item) && EngineRules.HasInventory(item));
        }
    }
}

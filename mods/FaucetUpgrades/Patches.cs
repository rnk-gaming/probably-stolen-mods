using System;
using System.Collections.Generic;
using HarmonyLib;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed class TapFrame
    {
        internal TapFrame Previous;
        internal object Token;
        internal GameItem Source;
        internal FaucetSession Session;
        internal bool Consumed;
    }

    internal sealed class WaterSample
    {
        internal FaucetSession Session;
        internal GameItem Source;
        internal Dictionary<string, long> Before;
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target), new[] { typeof(GameItem) })]
    internal static class TapPaymentFramePatch
    {
        private static bool Prepare() => FaucetShapes.Fits();

        // The spent final unit must stay alive through other postfixes, including on the Core route.
        [HarmonyPriority(Priority.First)]
        private static void Prefix(out Material.Frame __state) =>
            __state = FaucetRuntime.Running ? Material.Enter() : null;

        private static void Finalizer(Material.Frame __state) => Material.Leave(__state);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target), new[] { typeof(GameItem) })]
    internal static class TapTargetPatch
    {
        [ThreadStatic] internal static TapFrame Current;
        internal static void Clear()
        {
            Current = null;
        }

        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();

        internal static bool Prefix(GameItem __instance, GameItem __0, out TapFrame __state)
        {
            __state = null;
            if (FaucetCompactedMaterial.UseTarget(__instance, __0))
            {
                DropEnding.Used(__instance, __0);
                return false;
            }
            try
            {
                if (!FaucetRuntime.Running)
                    return true;
                // Nested Target calls shadow the tap marker, including non-faucet calls from item behaviours.
                __state = new TapFrame { Previous = Current, Token = FaucetRuntime.Token };
                Current = __state;
                if (SlotProtection.RefuseTarget(__instance, __0))
                    return false;
                if (PayUpgrade(__instance, __0))
                    return false;
                if (!WaterHelper.IsFaucet(__0) || !GameAccess.IsLiquid(__instance))
                    return true;
                FaucetRuntime.Attach();
                var session = FaucetRuntime.Current;
                // No unmanaged draws before loading finishes. Disabled treatment leaves the ordinary tap.
                if (!FaucetRuntime.Setting())
                    return true;
                if (!FaucetRuntime.LoadComplete)
                    return false;
                if (session == null)
                    return true;
                if (!ReferenceEquals(session.Faucet, __0))
                    return true;
                if (!session.Ready)
                    return true;
                __state.Source = __instance;
                __state.Session = session;
                return true;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("tap target marker", error);
                return true;
            }
        }

        private static bool PayUpgrade(GameItem source, GameItem target)
        {
            if (!FaucetMayTargetPatch.CanPay(source, target))
                return false;
            if (FaucetRuntime.Current.Upgrade(source))
                DropEnding.Used(source, target);
            return true;
        }

        private static void Postfix(GameItem __instance, GameItem __0, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Used(__instance, __0);
        }

        internal static Exception Finalizer(Exception __exception, TapFrame __state)
        {
            // Never replace the game's exception. A prefix skipped by another mod installed no shadow.
            if (__state != null)
                Current = ReferenceEquals(__state.Token, FaucetRuntime.Token) ? __state.Previous : null;
            else if (Current != null && !ReferenceEquals(Current.Token, FaucetRuntime.Token))
                Current = null;
            return __exception;
        }
    }

    [HarmonyPatch(typeof(WaterHelper), nameof(WaterHelper.AddWater), new[]
    {
        typeof(GameItem), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(int), typeof(bool)
    })]
    internal static class FaucetWaterPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        internal static Func<int> Today = FaucetSource.Today;
        internal static bool Signature(bool range, int low, int high, int today) =>
            range && low == today && high == today;

        [HarmonyPriority(Priority.Last)]
        internal static void Prefix(GameItem __0, bool __3, int __4, int __5, out WaterSample __state)
        {
            __state = null;
            try
            {
                var frame = TapTargetPatch.Current;
                if (!FaucetRuntime.Running || frame == null || frame.Session == null || frame.Consumed
                    || !ReferenceEquals(frame.Source, __0) || !frame.Session.Ready
                    || !Signature(__3, __4, __5, Today()))
                    return;
                frame.Consumed = true;
                __state = new WaterSample { Source = __0, Session = frame.Session, Before = GameAccess.Liquids(__0) };
            }
            catch (Exception error)
            {
                FaucetMod.Fault("measuring tap water", error);
            }
        }

        [HarmonyPriority(Priority.Last)]
        internal static void Postfix(WaterSample __state)
        {
            if (__state == null || !FaucetRuntime.Running)
                return;
            FaucetRuntime.Guard("treating tap water", __state,
                sample => sample.Session.Treat(sample.Source, sample.Before));
        }
    }
}

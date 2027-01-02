using System;
using HarmonyLib;

namespace Stacking
{
    // First priority presents one unit to every later prefix on a target use.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target))]
    [HarmonyPriority(Priority.First)]
    internal static class TargetPatch
    {
        private static bool Prepare() => GameShape.Ready;

        private static void Prefix(GameItem __instance, GameItem targetItem, out Use __state)
        {
            __state = null;
            try
            {
                BehaviourTargetPatch.BeginTarget(__instance, targetItem, onTarget: true, ref __state);
                if (Runtime.Own)
                    WholeStack.CaptureRefurbish(__state, targetItem);
            }
            catch (Exception error)
            {
                EngineRules.Fault("starting the use of a stack", error);
            }
        }

        // Always restore the count; only a successful drop can continue using units.
        private static Exception Finalizer(GameItem __instance, GameItem targetItem, Use __state, Exception __exception)
        {
            if (__state == null || !OneUnit.Active)
                return __exception;
            try
            {
                BehaviourTargetPatch.EndTarget(__state);
                // Follow a pour or bulk supply only after both sides have settled.
                if (TargetFrames.Current is { UsesSupply: true } frame)
                {
                    frame.OwnSource = __state;
                    return __exception;
                }
            }
            catch (Exception error)
            {
                EngineRules.Fault("ending the use of a stack", error);
                return __exception;
            }
            if (!Runtime.Own || __exception != null || __state.TargetOnly || __state.StopsTarget)
                return __exception;
            try
            {
                return WholeStack.Run(__instance, targetItem, __state);
            }
            catch (Exception error)
            {
                EngineRules.Fault("using the rest of a stack", error);
                return __exception;
            }
        }
    }

    // Mod-registered behaviours run inside the same target drop.
    [HarmonyPatch(typeof(ItemBehaviourManager), nameof(ItemBehaviourManager.Target))]
    [HarmonyPriority(Priority.First)]
    internal static class BehaviourTargetPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Prefix(GameItem source, GameItem target, out Use __state)
        {
            __state = null;
            try
            {
                BeginTarget(source, target, onTarget: false, ref __state);
            }
            catch (Exception error)
            {
                EngineRules.Fault("starting the use of a stack", error);
            }
        }

        private static void Finalizer(Use __state)
        {
            if (!OneUnit.Active)
                return;
            try
            {
                EndTarget(__state);
            }
            catch (Exception error)
            {
                EngineRules.Fault("ending the use of a stack", error);
            }
        }

        internal static void BeginTarget(GameItem source, GameItem target, bool onTarget, ref Use use)
        {
            // Economy takes independent snapshots at normal priority. Cards still need
            // one unit for a lock even when Economy would take a snapshot.
            bool presentSource = Runtime.Own || Bridge.SkipsUse(source, cardSource: onTarget);
            bool presentTarget = Bridge.SkipsUse(target);
            if (!presentSource && !presentTarget)
                return;
            GameItem disposable = KeycardAbsorption.Disposable(source, target);
            if (presentSource && !ReferenceEquals(disposable, source))
            {
                use = OneUnit.Begin(source);
                if (use != null)
                    use.OnTarget = onTarget && Runtime.Own;
            }
            if ((!presentTarget && !EngineRules.On) || ReferenceEquals(disposable, target))
                return;
            Use targetUse = OneUnit.Begin(target);
            if (targetUse == null)
                return;
            // A single source still needs a settlement for its stacked target.
            if (use == null)
                use = new Use { Stack = source, Count = 1, TargetOnly = true };
            use.TargetUse = targetUse;
            TargetFrames.OwnTarget(target, targetUse);
        }

        internal static void EndTarget(Use use)
        {
            if (use == null)
                return;
            try
            {
                OneUnit.End(use.TargetUse);
            }
            finally
            {
                if (!use.TargetOnly)
                    OneUnit.End(use);
                if (use.StopsTarget)
                    WholeStack.StopAfterUse();
            }
        }

    }

    [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.Destroy))]
    [HarmonyPriority(Priority.First)]
    internal static class DestroyPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static bool Prefix(GameItemElement __instance)
        {
            try
            {
                if (OneUnit.Completing(__instance))
                    return true;
                // Open uses settle at their end; remembered delayed uses take one now.
                if (UnitSites.KeepDonationRemainder(__instance) || OneUnit.Intercept(__instance)
                    || ConfirmationGuard.Take(__instance)
                    || (Runtime.Own && Later.Take(__instance)))
                    return false;
                return !KeycardAbsorption.KeepRemainder(__instance);
            }
            catch (Exception error)
            {
                EngineRules.Fault("the check before an item is destroyed", error);
                return true;
            }
        }
    }
}

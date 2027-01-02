using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // The base game destroys delayed activation inputs synchronously inside its
    // confirmation callback. No destruction outside that callback belongs to us.
    internal static class ConfirmationGuard
    {
        internal static Func<Type> FindType = () => typeof(GenericConfirmationUIManager);
        internal static Func<PropertyInfo> FindInstance = () =>
            AccessTools.Property(typeof(GenericConfirmationUIManager), "Instance");
        internal static Func<MethodInfo> FindOpen = () => AccessTools.Method(typeof(GenericConfirmationUIManager),
            "OpenPanel", new[] { typeof(string), typeof(string), typeof(string), typeof(Action), typeof(Action) });
        internal static Func<MethodInfo> FindSingle = () => AccessTools.Method(typeof(GenericConfirmationUIManager),
            "OpenPanelSingleButton", new[] { typeof(string), typeof(string), typeof(Action) });
        internal static Func<MethodInfo> FindConfirm = () =>
            AccessTools.Method(typeof(GenericConfirmationUIManager), "ConfirmButtonPressed", Type.EmptyTypes);
        internal static Func<MethodInfo> FindCancel = () =>
            AccessTools.Method(typeof(GenericConfirmationUIManager), "CancelButtonPressed", Type.EmptyTypes);
        internal static Func<object> ReadInstance = () => GenericConfirmationUIManager.Instance;
        internal static bool Installed;
        private static bool gaveUp;
        private static WeakReference<GameItem> pending;
        [ThreadStatic] internal static Use Activating;
        [ThreadStatic] private static Confirmation confirming;

        internal sealed class Confirmation
        {
            internal WeakReference<GameItem> Item;
            internal bool Taken;
        }

        internal static void TryInstall()
        {
            if (!OneUnit.Active || Installed || gaveUp)
                return;
            Harmony harmony = null;
            var applied = new List<(MethodInfo Target, MethodInfo Patch)>();
            try
            {
                Type type = FindType();
                PropertyInfo instance = FindInstance();
                MethodInfo open = FindOpen(), single = FindSingle(), confirm = FindConfirm(), cancel = FindCancel();
                if (!GameShape.ConfirmationFits(type, instance, open, single, confirm, cancel))
                {
                    gaveUp = true;
                    EngineRules.Reject("confirmation shape", "the game's confirmation dialog is laid out differently; "
                        + "delayed activation protection is off. Split the stack before confirming its use.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                Install(harmony, open, nameof(Opened), HarmonyPatchType.Postfix, applied);
                Install(harmony, single, nameof(Opened), HarmonyPatchType.Postfix, applied);
                Install(harmony, cancel, nameof(Cancel), HarmonyPatchType.Prefix, applied);
                Install(harmony, confirm, nameof(Begin), HarmonyPatchType.Prefix, applied);
                Install(harmony, confirm, nameof(End), HarmonyPatchType.Finalizer, applied);
                Installed = true;
            }
            catch (Exception error)
            {
                Reset();
                gaveUp = true;
                foreach (var patch in applied)
                    PatchSupport.Remove(harmony, patch.Target, patch.Patch,
                        "removing an incomplete confirmation patch", EngineRules.Fault);
                EngineRules.Fault("connecting delayed activation protection; split stacks before confirming their use",
                    error);
            }
        }

        private static void Install(Harmony harmony, MethodInfo target, string patch, HarmonyPatchType kind,
            List<(MethodInfo Target, MethodInfo Patch)> applied)
        {
            MethodInfo handler = AccessTools.Method(typeof(ConfirmationGuard), patch);
            applied.Add((target, handler));
            var hook = new HarmonyMethod(handler);
            harmony.Patch(target, prefix: kind == HarmonyPatchType.Prefix ? hook : null,
                postfix: kind == HarmonyPatchType.Postfix ? hook : null,
                finalizer: kind == HarmonyPatchType.Finalizer ? hook : null);
        }

        internal static void Reset()
        {
            Installed = gaveUp = false;
            pending = null;
            Activating = null;
            confirming = null;
        }

        internal static void Forget(GameItem item)
        {
            if (pending != null && (!pending.TryGetTarget(out GameItem waiting) || ReferenceEquals(waiting, item)))
                pending = null;
        }

        private static void Opened(object __instance)
        {
            pending = null;
            try
            {
                if (!Installed || !ReferenceEquals(__instance, ReadInstance()))
                    return;
                Use use = Activating;
                if (use?.Home != null && !use.Consumed && !RestGuard.Gone(use.Stack))
                    pending = new WeakReference<GameItem>(use.Stack);
            }
            catch (Exception error) { EngineRules.Fault("remembering a stack's confirmation dialog", error); }
        }

        private static void Cancel() => pending = null;

        private static void Begin(object __instance, out Confirmation __state)
        {
            __state = confirming;
            confirming = null;
            WeakReference<GameItem> waiting = pending;
            pending = null;
            try
            {
                if (Installed && waiting != null && OneUnit.Active
                    && ReferenceEquals(__instance, ReadInstance())
                    && waiting.TryGetTarget(out GameItem item) && !RestGuard.Gone(item))
                    confirming = new Confirmation { Item = waiting };
            }
            catch (Exception error) { EngineRules.Fault("starting a stack's confirmation", error); }
        }

        // A void finalizer leaves an exception from the game's callback untouched.
        private static void End(Confirmation __state) => confirming = Installed ? __state : null;

        internal static bool Take(GameItem item)
        {
            Confirmation current = confirming;
            if (!Installed || current == null || !current.Item.TryGetTarget(out GameItem expected)
                || !ReferenceEquals(item, expected) || RestGuard.Gone(item) || OneUnit.InUse(item))
                return false;
            if (current.Taken)
                return true;
            if (!EngineRules.IsStack(item))
                return false;
            int before = item.unitCount;
            item.unitCount--;
            current.Taken = true;
            PaidPrice.KeepShare(item, before);
            try
            { Runtime.Redraw(item); }
            catch (Exception error) { EngineRules.Fault("redrawing a stack after confirmation", error); }
            return true;
        }
    }
}

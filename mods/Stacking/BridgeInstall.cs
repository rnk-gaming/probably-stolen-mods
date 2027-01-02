using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Discover and validate Economy once before connecting its holder and sweep hooks.
    internal static partial class Bridge
    {
        internal static Func<bool> TypeAvailable = () => AccessTools.TypeByName("StationEconomy.Stacking") != null;
        internal static Func<MethodInfo> FindOn = () =>
            AccessTools.PropertyGetter(AccessTools.TypeByName("StationEconomy.Stacking"), "On");
        internal static Func<MethodInfo> FindHolder = () => AccessTools.Method("StationEconomy.Stacking:OkHolder");
        internal static Func<MethodInfo> FindOwn = () => AccessTools.Method("StationEconomy.Stacking:HasOwnRule");
        internal static Func<MethodInfo> FindOtherStacker = () =>
            AccessTools.Method("StationEconomy.StackValue:OtherStacker", Type.EmptyTypes);
        internal static Func<MethodInfo> FindSweep = () => AccessTools.Method("StationEconomy.Stacking:AutoMergeTick");

        internal static string Missing(MethodInfo on, MethodInfo holder, MethodInfo own, MethodInfo sweep)
        {
            if (!EconomySwitchGuard.GetterFits(on))
                return "On";
            if (!Fits(holder, typeof(bool), typeof(GameInventory)))
                return "OkHolder";
            if (!Fits(own, typeof(bool), typeof(GameItem)))
                return "HasOwnRule";
            if (!Fits(sweep, typeof(void)))
                return "AutoMergeTick";
            return null;
        }

        private static bool Fits(MethodInfo method, Type result, params Type[] args) =>
            PatchSupport.MethodFits(method, result, true, true, args);

        // Before all assemblies arrive, an absent Economy may simply not be loaded yet.
        internal static void InstallOrSayWhy()
        {
            TryInstall();
            try
            {
                if (!Active || Installed || gaveUp)
                    return;
                if (!running)
                    Report("absent", "Station Economy is not running; waiting for the startup mode decision.");
                else
                    Reject("no type", "Station Economy runs, but its stacking was not found; nothing was patched.");
            }
            catch (Exception error)
            {
                Fault("looking for Station Economy", error);
            }
        }

        internal static void TryInstall()
        {
            TypeGuard.TryInstall();
            AppraisalGuard.TryInstall();
            RestGuard.TryInstall();
            TargetGuard.TryInstall();
            NestedUseGuard.TryInstall();
            FaucetGuard.TryInstall();
            VarietyGuard.TryInstall();
            RequestGuard.TryInstall();
            BarterGuard.TryInstall();
            CartelPickupGuard.TryInstall();
            if (!Active || gaveUp)
                return;
            if (Installed)
            {
                try
                {
                    running = Running();
                    InstallPackedUsable();
                }
                catch (Exception error)
                {
                    Fault("looking for Station Economy", error);
                }
                return;
            }
            InstallEconomy();
        }

        private static void InstallEconomy()
        {
            Harmony harmony = null;
            MethodInfo holder = null, sweep = null;
            MethodInfo holderPostfix = null, sweepPrefix = null, sweepFinalizer = null;
            try
            {
                running = Running();
                if (!running || !TypeAvailable())
                    return; // Local mods load before Workshop assemblies.
                MethodInfo on = FindOn(), own = FindOwn();
                holder = FindHolder();
                sweep = FindSweep();
                string missing = Missing(on, holder, own, sweep);
                if (missing != null)
                {
                    gaveUp = true;
                    LocalMods.ReportNotes.Refused("Station Economy stacking: " + missing);
                    Report("mode", "Station Economy is laid out differently (" + missing
                        + "); nothing was patched. ItemStacks must be switched off.");
                    return;
                }
                EconomyOn = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), on);
                OkHolder = (Func<GameInventory, bool>)Delegate.CreateDelegate(
                    typeof(Func<GameInventory, bool>), holder);
                HasOwnRule = (Func<GameItem, bool>)Delegate.CreateDelegate(typeof(Func<GameItem, bool>), own);
                BindOtherStacker(own.DeclaringType.Assembly.GetType("StationEconomy.StackValue"));
                harmony = new Harmony(HarmonyId);
                holderPostfix = AccessTools.Method(typeof(Bridge), nameof(HolderPostfix));
                sweepPrefix = AccessTools.Method(typeof(Bridge), nameof(SweepPrefix));
                sweepFinalizer = AccessTools.Method(typeof(Bridge), nameof(SweepFinalizer));
                // Keep the targets before patching: a failed patch can already have applied.
                harmony.Patch(holder, postfix: new HarmonyMethod(holderPostfix));
                harmony.Patch(sweep, prefix: new HarmonyMethod(sweepPrefix),
                    finalizer: new HarmonyMethod(sweepFinalizer));
                Installed = true;
                Report("connected", "connected to Station Economy's stacking.");
                InstallStamp(harmony);
                InstallSellerItems(harmony);
                InstallPackedUsable();
                BindRefusalReaders(own.DeclaringType);
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                if (harmony != null)
                {
                    Remove(harmony, holder, holderPostfix);
                    Remove(harmony, sweep, sweepPrefix);
                    Remove(harmony, sweep, sweepFinalizer);
                }
                Fault("connecting to Station Economy", error);
            }
        }

        private static void BindOtherStacker(Type type)
        {
            OtherStacker = null;
            try
            {
                MethodInfo method = type == null ? null : FindOtherStacker();
                if (PatchSupport.MethodFits(method, typeof(bool), true, false) && !method.IsGenericMethod
                    && method.DeclaringType == type && method.Name == "OtherStacker")
                    OtherStacker = (Func<bool>)method.CreateDelegate(typeof(Func<bool>));
                else
                    Reject("other stacker", "Station Economy's OtherStacker check is unavailable. "
                        + "Assuming no other stacking mod.");
            }
            catch (Exception error)
            {
                Fault("binding Station Economy's OtherStacker check", error, true, "Assuming no other stacking mod.");
            }
        }

        private static void Remove(Harmony harmony, MethodInfo target, MethodInfo patch) =>
            PatchSupport.Remove(harmony, target, patch, "removing an incomplete patch", Fault);
    }
}

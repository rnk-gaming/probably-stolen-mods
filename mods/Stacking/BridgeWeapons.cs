using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static partial class Bridge
    {
        internal static bool EquipInstalled, InsideInstalled;

        internal static void InstallWeapons()
        {
            if (!Active || !Installed || Runtime.Mode != StackMode.Economy)
                return;
            Harmony harmony = null;
            MethodInfo equip = null, prefix = null;
            try
            {
                Type stacking = AppraisalGuard.FindType();
                Type economy = stacking?.Assembly.GetType("StationEconomy.Economy");
                Type arms = stacking?.Assembly.GetType("StationEconomy.Arms");
                equip = AccessTools.Method("StationEconomy.Arms:Equip");
                if (!EquipFits(arms, economy, equip))
                {
                    Reject("weapon equip", "Station Economy's Arms.Equip has changed. Weapons with slots stay apart.");
                    return;
                }
                harmony = new Harmony(HarmonyId);
                prefix = AccessTools.Method(typeof(Bridge), nameof(EquipPrefix));
                harmony.Patch(equip, prefix: new HarmonyMethod(prefix));
                EquipInstalled = true;
                InstallInside(stacking, harmony);
            }
            catch (Exception error)
            {
                Remove(harmony, equip, prefix);
                Fault("connecting Station Economy's squad equipment", error, true, "Weapons with slots stay apart.");
            }
        }

        private static string MissingWeaponGuard()
        {
            if (!EquipInstalled)
                return "the equipment guard is missing";
            if (!RestGuard.Installed || !NestedUseGuard.Installed || !PackedUsableInstalled)
                return "the stack use guards are incomplete";
            if (itemStacksRunning)
                return "ItemStacks disables use snapshots";
            return AppraisalGuard.Installed && PackedMaterials.ComparisonInstalled ? null : "the pair check is missing";
        }

        internal static bool WeaponGuardsReady => InsideInstalled && MissingWeaponGuard() == null;

        private static void InstallInside(Type stacking, Harmony harmony)
        {
            MethodInfo inside = null, postfix = null;
            try
            {
                if (!WeaponStacks.Installed)
                    return; // The slot installer has already reported the change.
                if (MissingWeaponGuard() is string missing)
                {
                    Reject("weapon guards", missing + ". Weapons with slots stay apart beside Station Economy.");
                    return;
                }
                inside = AccessTools.Method("StationEconomy.Stacking:HasInside");
                if (!InsideFits(stacking, inside))
                {
                    Reject("weapon inventory", "Station Economy's HasInside changed. Weapons with slots stay apart.");
                    return;
                }
                postfix = AccessTools.Method(typeof(Bridge), nameof(InsidePostfix));
                harmony.Patch(inside, postfix: new HarmonyMethod(postfix));
                InsideInstalled = true;
            }
            catch (Exception error)
            {
                Remove(harmony, inside, postfix);
                Fault("connecting Station Economy's inventory check", error, true, "Weapons with slots stay apart.");
            }
        }

        internal static bool InsideFits(Type stacking, MethodInfo method) =>
            stacking?.FullName == "StationEconomy.Stacking" && method?.DeclaringType == stacking
            && method.Name == "HasInside" && method.IsPrivate
            && PatchSupport.MethodFits(method, typeof(bool), true, false, typeof(GameItem));

        private static void InsidePostfix(GameItem __0, ref bool __result)
        {
            try
            {
                if (!InsideInstalled || Runtime.Mode != StackMode.Economy || !On())
                    return;
                // Service guns can also be revolvers without a window. Keep them out of deliveries.
                if (!__result)
                    __result = WeaponStacks.Service(__0);
                // AutoMergeTick bypasses slot limits and would merge up to Economy's own maximum.
                else if (sweepDepth == 0 && __0?.contentWindow != null && WeaponStacks.CanStack(__0))
                    __result = false;
            }
            catch (Exception error) { Fault("checking empty weapon slots", error); }
        }

        internal static bool EquipFits(Type arms, Type economy, MethodInfo equip) =>
            arms?.FullName == "StationEconomy.Arms" && economy?.FullName == "StationEconomy.Economy"
            && arms.Assembly == economy.Assembly && MemberShape.DeclaredMethod(equip, arms, "Equip", true,
                typeof(string), economy, typeof(string), typeof(GameItem));

        internal static string EquipRefusal() => TextTable.Get(TextKeys.EquipNoRoom);

        private static bool EquipPrefix(GameItem __2, ref string __result)
        {
            try
            {
                if (!EquipInstalled || !Active || Runtime.Mode != StackMode.Economy || !UnitCandidate.IsStack(__2)
                    || __2.modifiedState?.IsTag(AmmoBoxHelper.AMMO_TYPE_TAG) == true)
                    return true;
            }
            catch (Exception error)
            {
                Fault("checking a squad member's equipment", error);
                return true;
            }
            try
            {
                if (WeaponStacks.Separate(__2, null) != null)
                    return true;
            }
            catch (Exception error)
            {
                // Separate has undone the placements. Armory.EquipPack has already removed the stored pack
                // and only puts it back on a refusal. Letting the callback error escape would lose the pack.
                LocalMods.FaultGuard.Count("placing the rest before squad equipment", error);
                try
                {
                    Log?.Invoke("[Stacking] a fault in placing the rest before squad equipment. "
                        + "Equipment change refused. " + error);
                }
                catch (Exception) { } // A failed logger must still let the armoury recover the pack.
            }
            try
            { __result = EquipRefusal(); }
            catch (Exception error) { Fault("reporting a refused equipment change", error); }
            return false;
        }
    }
}

using System;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Both tools call this routine. The Precision Tool then checks the same weapon for destruction.
    internal static class WeaponDisassembly
    {
        internal static void Install(Harmony harmony)
        {
            var method = AccessTools.Method(typeof(GunHelper), "DisassembleWeapon", new[] { typeof(GameItem) });
            if (!MemberShape.DeclaredMethod(method, typeof(GunHelper), "DisassembleWeapon", true,
                typeof(void), typeof(GameItem)))
                throw new MissingMethodException("GunHelper.DisassembleWeapon has changed.");
            harmony.Patch(method, new HarmonyMethod(typeof(WeaponDisassembly), nameof(Before))
            { priority = Priority.First }, finalizer: new HarmonyMethod(typeof(WeaponDisassembly), nameof(After)));
        }

        private static bool Before(GameItem __0, out WeaponStacks.Separation __state)
        {
            __state = null;
            try
            {
                if (!WeaponStacks.Installed || !Bridge.Active || __0?.parentInventory == null
                    || !WeaponStacks.IsWeapon(__0))
                    return true;
                if (Runtime.Own && !OneUnit.ReleaseWeapon(__0))
                    return false;
                if (__0.unitCount <= 1)
                    return true;
                if (Runtime.Mode == StackMode.Economy && !NestedUseGuard.Installed)
                {
                    Bridge.Reject("disassembly guard", "Station Economy's stack use guard is unavailable. "
                        + "Split one weapon off before taking it apart.");
                    return false;
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("checking a weapon for disassembly", error, true, "Disassembly stopped.");
                return false;
            }

            // Only a placing callback can throw here. Separate has already undone its moves in that case.
            __state = WeaponStacks.Separate(__0, null);
            if (__state == null)
                return false;
            TargetFrames.ForgetConsumedStack(__0);
            return true;
        }

        private static void After(WeaponStacks.Separation __state)
        {
            if (__state == null)
                return;
            try
            {
                // A later prefix may cancel the job, or unloading may throw before destruction.
                // Once destroyed, even a throwing material receiver must leave the rest alone.
                if (!RestGuard.Gone(__state.Stack))
                    WeaponStacks.Undo(__state);
            }
            catch (Exception error) { Bridge.Fault("settling a disassembled weapon", error, true); }
        }
    }
}

using System;

namespace ShopkeepingSuite
{
    internal static class ContainerFill
    {
        // The patch is FillDrop.Prefix, which also keeps repeated calls of one drop out. This is one drop on
        // its own, as the offline tests call it.
        internal static bool Prefix(GameItem __instance, GameItem __0) => Handle(__instance, __0, out _);

        internal static bool Handle(GameItem source, GameItem target, out bool attempted)
        {
            attempted = false;
            FillRun run = null;
            try
            {
                // Order matters: most drags return before reading ownership or liquid state.
                if (!Settings.On("enabled") || !Settings.On("fill_from_container")
                    || source == null || !FillCalls.Liquid(source) || FillCalls.Dropper(source)
                    || !FillCalls.Owned(source) || !FillCalls.Empty(source))
                    return true;
                if (target == null || ReferenceEquals(target, source) || !FillCalls.Liquid(target)
                    || !FillCalls.Owned(target) || FillCalls.Empty(target)
                    || FillCalls.Faucet(target) || FillCalls.Drain(target))
                    return true;
                if (FillCalls.Count(target) > 1)
                    return true;
                run = new FillRun(source, target);
                attempted = true;
                run.Fill();
                return false;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("filling from a container", error);
                run?.Recover();
                return true;
            }
            finally
            {
                run?.Finish();
            }
        }
    }
}

using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Backpacks owns the supported identifiers, including aliases from older saves.
    internal static class BackpackUpgrade
    {
        internal static Func<MethodInfo> FindSupported = () => AccessTools.Method("Backpacks.Backpacks:Supported");
        internal static Func<FieldInfo> FindRunning = () =>
            AccessTools.Field(AccessTools.TypeByName("Backpacks.BackpacksMod"), "Running");
        private static Func<string, bool> supported;
        private static Func<bool> running;
        private static bool tried;

        internal static void Reset()
        {
            supported = null;
            running = null;
            tried = false;
        }

        internal static void Install()
        {
            if (tried)
                return;
            tried = true;
            try
            {
                MethodInfo question = FindSupported();
                FieldInfo flag = FindRunning();
                if (question == null && flag == null)
                    return;
                if (question == null)
                {
                    Bridge.Report("backpack upgrade version",
                        "Backpacks' supported-backpack question is unavailable in this version; "
                        + "backpacks still require the stack size upgrade.");
                    return;
                }
                if (!UpgradeDropTargets.Fits(question, question.DeclaringType, typeof(string))
                    || !MemberShape.Field(flag, typeof(bool), true)
                    || flag.DeclaringType.Assembly != question.DeclaringType.Assembly)
                    throw new InvalidOperationException("Backpacks support members differ");
                var read = CachedFieldReader.Static<bool>(flag);
                var ask = (Func<string, bool>)question.CreateDelegate(typeof(Func<string, bool>));
                running = () => read();
                supported = ask;
            }
            catch (Exception error) { Bridge.Fault("binding the backpack upgrade question", error); }
        }

        internal static bool Needs(GameItem backpack)
        {
            if (!Bridge.Switch("backpack_needs_upgrade"))
                return false;
            try
            {
                if (backpack != null && supported != null && running())
                    return supported(backpack.identifier);
            }
            catch (Exception error) { Bridge.Fault("asking about the backpack upgrade", error); }
            return true;
        }
    }
}

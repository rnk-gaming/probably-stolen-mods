using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Backpacks owns the supported identifiers, including aliases from older saves.
    internal static class BackpackUpgrade
    {
        internal static Func<MethodInfo> FindLimit = () => AccessTools.Method("Backpacks.Backpacks:StackLimit");
        internal static Func<MethodInfo> FindSupported = () => AccessTools.Method("Backpacks.Backpacks:Supported");
        internal static Func<FieldInfo> FindRunning = () =>
            AccessTools.Field(AccessTools.TypeByName("Backpacks.BackpacksMod"), "Running");
        private static Func<GameItem, int?> limit, legacyLimit;
        private static ConditionalWeakTable<GameItem, GameItem> failedQuestions =
            new ConditionalWeakTable<GameItem, GameItem>();
        private static bool tried;
        private const string StackTag = "MACHINE_UPGRADES_STACKING_INT";
        private const string LegacyRead = "reading the older backpack stack level";

        internal static void Reset()
        {
            limit = legacyLimit = null;
            failedQuestions = new ConditionalWeakTable<GameItem, GameItem>();
            tried = false;
        }

        internal static void Install()
        {
            if (tried)
                return;
            tried = true;
            try
            {
                FieldInfo flag = FindRunning();
                MethodInfo supported = FindSupported();
                if (MemberShape.Field(flag, typeof(bool), true)
                    && MemberShape.Method(supported, typeof(bool), true, false, typeof(string))
                    && supported.DeclaringType.Assembly == flag.DeclaringType.Assembly)
                {
                    var running = CachedFieldReader.Static<bool>(flag);
                    var supports = (Func<string, bool>)supported.CreateDelegate(typeof(Func<string, bool>));
                    legacyLimit = backpack => running() && supports(backpack.identifier)
                        ? OldLevelLimit(backpack) : (int?)null;
                }
                MethodInfo question = FindLimit();
                if (question == null && flag == null && supported == null)
                    return;
                if (question == null && legacyLimit != null)
                {
                    Bridge.Report("backpack upgrade version",
                        "Backpacks' stack limit question is unavailable in this version. "
                        + "Using one item plus the upgrade level in supported backpacks.");
                    return;
                }
                if (!MemberShape.Method(question, typeof(int?), true, false, typeof(GameItem))
                    || !MemberShape.Field(flag, typeof(bool), true)
                    || flag.DeclaringType.Assembly != question.DeclaringType.Assembly)
                    throw new InvalidOperationException("Backpacks stack limit members differ");
                limit = (Func<GameItem, int?>)question.CreateDelegate(typeof(Func<GameItem, int?>));
            }
            catch (Exception error)
            {
                Bridge.Fault("binding the backpack stack limit", error, false, "Using the fallback limit.");
            }
        }

        private static int OldLevelLimit(GameItem backpack)
        {
            // GetTagReadonly reads the derived tag and requires a valid entry. Only the integer is needed here.
            if (backpack.modifiedState?.dict is { } tags)
            {
                if (!tags.TryGetValue(StackTag, out TagState level))
                    return 1;
                if (level != null)
                    return 1 + Math.Clamp(level.GetInt(), 0, 4);
            }
            Bridge.Report(LegacyRead, "Could not read the older backpack stack level. Using a limit of one.");
            return 1;
        }

        internal static int? Limit(GameItem backpack)
        {
            if (backpack == null)
                return null;
            if (limit != null && !failedQuestions.TryGetValue(backpack, out _))
            {
                try
                {
                    int? answer = limit(backpack);
                    if (answer is < 1 or > 99)
                        throw new InvalidOperationException("Backpacks returned a stack limit outside 1 to 99");
                    return answer;
                }
                catch (Exception error)
                {
                    failedQuestions.GetValue(backpack, item => item);
                    Bridge.Fault("asking Backpacks for a stack limit", error, false, "Using the fallback limit.");
                }
            }
            try
            { return legacyLimit?.Invoke(backpack); }
            catch (Exception error)
            {
                Bridge.Fault("checking older Backpacks support", error, false, "Using the category limit.");
                return null;
            }
        }
    }
}

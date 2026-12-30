using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static class PhoneEnglishLabels
    {
        private static readonly Type[] labelArgs = { typeof(Rect), typeof(string), typeof(GUIStyle) };
        private static readonly Type[] padRowArgs =
        {
            typeof(Rect), typeof(int), typeof(float), typeof(Color), typeof(string), typeof(string),
            typeof(string), typeof(string), typeof(bool), typeof(bool)
        };
        private static readonly HashSet<string> refused = new HashSet<string>();
        private static MethodInfo unityLabel, translatedLabel;
        private static bool attempted, wrapperSaid;

        internal static void TryInstall()
        {
            try
            {
                if (attempted || !EnglishAdditions.Active || !EnglishAdditions.On())
                    return;
                Type phone = AccessTools.TypeByName("StationEconomy.PhoneUI");
                if (phone == null)
                    return;
                attempted = true;
                Type wrapper = AccessTools.TypeByName("StationEconomy.GUI");
                Type economy = AccessTools.TypeByName("StationEconomy.Economy");
                MethodInfo translated = wrapper == null ? null
                    : AccessTools.DeclaredMethod(wrapper, "Label", labelArgs);
                Install(phone, translated, economy,
                    phone.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly));
            }
            catch (Exception error) { Bridge.Fault("installing phone English labels", error); }
        }

        internal static void Install(Type phone, MethodInfo translated, Type economy, MethodInfo[] methods)
        {
            MethodInfo unity = AccessTools.DeclaredMethod(typeof(GUI), "Label", labelArgs);
            if (!MemberShape.Method(unity, typeof(void), true, true, labelArgs)
                || !MemberShape.Method(translated, typeof(void), true, true, labelArgs)
                || translated.DeclaringType.Assembly != phone.Assembly)
            {
                Bridge.SayShape(ref wrapperSaid,
                    "[Station Economy Compat] The phone's label wrapper has changed shape. Its label patches are off.");
                return;
            }

            unityLabel = unity;
            translatedLabel = translated;
            var harmony = new Harmony(Bridge.HarmonyId);
            var rewrite = new HarmonyMethod(typeof(PhoneEnglishLabels), nameof(Rewrite));
            var deskArgs = economy == null ? null : new[] { economy, typeof(float) };
            Patch(harmony, rewrite, methods, "PadRow", typeof(bool), false, padRowArgs);
            Patch(harmony, rewrite, methods, "DeskPower", typeof(void), true, deskArgs);
            Patch(harmony, rewrite, methods, "DeskPowerPad", typeof(void), false, deskArgs);
        }

        private static void Patch(Harmony harmony, HarmonyMethod rewrite, MethodInfo[] methods, string name,
            Type result, bool isPublic, Type[] args)
        {
            MethodInfo target = null;
            try
            {
                if (args != null)
                    target = methods.SingleOrDefault(method => method.Name == name
                        && (isPublic ? method.IsPublic : method.IsPrivate)
                        && MemberShape.Method(method, result, true, isPublic, args));
                if (target?.GetMethodBody() == null
                    || !PatchProcessor.ReadMethodBody(target).Any(code =>
                        code.Key == OpCodes.Call && Equals(code.Value, unityLabel)))
                    SayShape(name);
                else
                    harmony.Patch(target, transpiler: rewrite);
            }
            catch (Exception error)
            {
                Bridge.Guard("removing the phone label patch for " + name,
                    () => Bridge.RemovePatch(target, rewrite.method));
                Bridge.Fault("patching phone labels in " + name, error);
            }
        }

        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            try
            {
                var code = new List<CodeInstruction>(instructions);
                bool replaced = false;
                for (int i = 0; i < code.Count; i++)
                    if (code[i].opcode == OpCodes.Call && code[i].Calls(unityLabel))
                    {
                        code[i] = new CodeInstruction(code[i]) { operand = translatedLabel };
                        replaced = true;
                    }
                if (!replaced)
                    SayShape(original.Name);
                return code;
            }
            catch (Exception error) { Bridge.Fault("rewriting phone labels in " + original.Name, error); }
            return instructions;
        }

        private static string Difference(string name) =>
            "The phone method " + name + " or its label calls have changed shape. Its label patch is off.";

        internal static IEnumerable<string> Refused() => refused.Select(Difference);

        private static void SayShape(string name)
        {
            if (refused.Add(name))
                Bridge.Log("[Station Economy Compat] " + Difference(name));
        }

        internal static void Disable() => attempted = false;
    }
}

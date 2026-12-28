using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static class PhoneReplyRoom
    {
        private const int MinimumCallDistance = 8;
        private const string InstallWhere = "installing the phone reply height patch";
        private static bool attempted, shapeSaid;

        internal static void TryInstall()
        {
            try
            {
                if (attempted)
                    return;
                Type phone = AccessTools.TypeByName("StationEconomy.PhoneUI");
                if (phone != null)
                    Install(phone.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly));
            }
            catch (Exception error) { Bridge.Fault(InstallWhere, error); }
        }

        internal static void Install(IEnumerable<MethodInfo> methods)
        {
            if (attempted)
                return;
            attempted = true;
            MethodInfo target = null, rewrite = null;
            try
            {
                target = FindTarget(methods);
                MethodInfo minimum = IntMinimum();
                if (target == null || target.ContainsGenericParameters || target.GetMethodBody() == null
                    || minimum == null || CountMatches(ReadCode(target), minimum, out _) != 1)
                {
                    SayShape();
                    return;
                }

                rewrite = AccessTools.DeclaredMethod(typeof(PhoneReplyRoom), nameof(Rewrite));
                new Harmony(Bridge.HarmonyId).Patch(target, transpiler: new HarmonyMethod(rewrite));
            }
            catch (Exception error)
            {
                if (rewrite != null)
                    Bridge.Guard("removing the phone reply height patch", () => Bridge.RemovePatch(target, rewrite));
                Bridge.Fault(InstallWhere, error);
            }
        }

        internal static void Disable() => attempted = false;

        internal static MethodInfo FindTarget(IEnumerable<MethodInfo> methods)
        {
            MethodInfo target = null;
            foreach (MethodInfo method in methods)
            {
                if (method.Name != "DeskWx")
                    continue;
                if (target != null)
                    return null;
                target = method;
            }
            return target;
        }

        private static MethodInfo IntMinimum() =>
            AccessTools.DeclaredMethod(typeof(Mathf), nameof(Mathf.Min), new[] { typeof(int), typeof(int) });

        private static List<CodeInstruction> ReadCode(MethodInfo target) =>
            PatchProcessor.ReadMethodBody(target).Select(code => new CodeInstruction(code.Key, code.Value)).ToList();

        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            IEnumerable<CodeInstruction> unchanged = instructions;
            try
            {
                // Other transpilers can change the instructions after the installation check.
                var code = instructions as IReadOnlyList<CodeInstruction> ?? new List<CodeInstruction>(instructions);
                unchanged = code;
                MethodInfo minimum = IntMinimum();
                if (minimum != null && CountMatches(code, minimum, out int start) == 1)
                    return ExpandPanel(code, start);
                SayShape();
            }
            catch (Exception error) { Bridge.Fault("rewriting the phone reply height", error); }
            return unchanged;
        }

        private static void SayShape() => Bridge.SayShape(ref shapeSaid,
            "[Station Economy Compat] The Messages reply height in PhoneUI.DeskWx has changed shape. "
            + "Its patch is off.");

        // Search and replace on instruction lists without installing a patch or touching the original instructions.
        internal static int CountMatches(IReadOnlyList<CodeInstruction> code, MethodInfo minimum, out int start)
        {
            start = -1;
            int matches = 0;
            for (int i = 0; i < code.Count - 1; i++)
            {
                if (!LoadsInt(code[i], 260) || !LoadsInt(code[i + 1], 104) || !HasPanelMinimum(code, i, minimum))
                    continue;
                start = i;
                matches++;
            }
            return matches;
        }

        private static bool HasPanelMinimum(IReadOnlyList<CodeInstruction> code, int start, MethodInfo minimum)
        {
            bool hasRowHeight = false;
            int end = Math.Min(start + MinimumCallDistance, code.Count - 1);
            for (int i = start + 2; i <= end; i++)
            {
                CodeInstruction instruction = code[i];
                if (hasRowHeight && instruction.opcode == OpCodes.Call && instruction.Calls(minimum))
                    return true;
                FlowControl flow = instruction.opcode.FlowControl;
                if (flow == FlowControl.Branch || flow == FlowControl.Cond_Branch
                    || flow == FlowControl.Return || flow == FlowControl.Throw)
                    break;
                hasRowHeight |= LoadsInt(instruction, 36);
            }
            return false;
        }

        private static bool LoadsInt(CodeInstruction instruction, int value) =>
            (instruction.opcode == OpCodes.Ldc_I4 || instruction.opcode == OpCodes.Ldc_I4_S)
            && instruction.LoadsConstant(value);

        private static List<CodeInstruction> ExpandPanel(IReadOnlyList<CodeInstruction> code, int start)
        {
            // The reply list loses 118 pixels to the rest of the panel. Allow five rows before scrolling.
            var expanded = new List<CodeInstruction>(code);
            expanded[start] = new CodeInstruction(code[start]) { opcode = OpCodes.Ldc_I4, operand = 298 };
            expanded[start + 1] = new CodeInstruction(code[start + 1]) { opcode = OpCodes.Ldc_I4, operand = 118 };
            return expanded;
        }
    }
}

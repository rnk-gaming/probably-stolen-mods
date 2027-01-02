using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Stacking
{
    internal static partial class BarterGuard
    {
        internal static Func<MethodInfo> FindPayment = () =>
            AccessTools.Method(typeof(ExchangeBarter), "FindPayment", new[] { typeof(bool) });
        internal static Action<Harmony, MethodInfo, HarmonyMethod> PatchPayment =
            (h, target, patch) => h.Patch(target, transpiler: patch);
        private static MethodInfo paymentSearch;
        private static bool paymentWired;

        private static void InstallPaymentSearch(Harmony harmony, MemberInfo[] members,
            List<KeyValuePair<MethodInfo, MethodInfo>> patches)
        {
            MethodInfo target = FindPayment();
            Type result = target?.ReturnType;
            // FindPayment is absent before game 1.0. Never patch a generic method or declaring type.
            if (target == null || target.IsGenericMethod || target.DeclaringType.IsGenericType
                || result == null || result.Name != "Payment" || result.DeclaringType != target.DeclaringType
                || result.IsGenericType || !Method(target, result, true, typeof(bool)))
                throw LocalMods.ReportNotes.Mismatch("Unexpected payment method shape.");
            paymentSearch = ((MethodInfo)members[7]).MakeGenericMethod(typeof(GameItem));
            paymentWired = false;
            MethodInfo transpiler = AccessTools.Method(typeof(BarterGuard), nameof(PaymentTranspiler));
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, transpiler));
            // Other transpilers locate the original search before we replace it.
            PatchPayment(harmony, target, new HarmonyMethod(transpiler) { priority = Priority.Last });
            if (!paymentWired)
                throw LocalMods.ReportNotes.Mismatch("Unexpected payment search calls.");
        }

        internal static IEnumerable<CodeInstruction> PaymentTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            paymentWired = false;
            // Read once: the sequence may not be readable a second time after a fault.
            var code = new List<CodeInstruction>(instructions);
            try
            {
                int index = -1, count = 0;
                for (int i = 0; i < code.Count; i++)
                    if (paymentSearch != null && code[i].Calls(paymentSearch))
                    {
                        index = i;
                        count++;
                    }
                if (count != 1)
                {
                    PaymentSearchUnavailable("Unexpected payment search calls.");
                    return code;
                }
                code[index] = new CodeInstruction(code[index])
                {
                    opcode = OpCodes.Call,
                    operand = AccessTools.Method(typeof(BarterGuard), nameof(PaymentSearch))
                };
                paymentWired = true;
                return code;
            }
            catch (Exception error)
            {
                LocalMods.FaultGuard.Count("exchange:payment search", error);
                PaymentSearchUnavailable(error.GetType().Name);
                return code;
            }
        }

        private static void PaymentSearchUnavailable(string reason)
        {
            ExchangeInstalled = false;
            exchangeFailed = true;
            Reject(true, "install", "unit patches unavailable; this kind uses the stack-refusal setting. " + reason);
        }
    }
}

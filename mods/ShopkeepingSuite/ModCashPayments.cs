using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;

namespace ShopkeepingSuite
{
    internal static class ModCashPayments
    {
        // Another prefix can move part of the requested amount through a separate account.
        [HarmonyPriority(Priority.First)]
        internal static void Before(PlayerStore __instance, int __0, out (int Asked, int Cash, long? Accounted) __state)
        {
            __state = default;
            try
            {
                if (__0 != 0 && DirectPayments.Enabled && DirectPayments.IsPlayer(__instance))
                {
                    __state = (__0, DirectPayments.Cash(__instance),
                        CashBalance.WaitingForReserve ? CashBalance.Accounted : null);
                    CashBalance.Depth++;
                }
            }
            catch (Exception error)
            {
                SuiteMod.Fault("mod cash start", error);
            }
        }

        // A nested payment or another prefix can leave cash unchanged. Only on a fault do we need
        // a cash change as evidence: a prefix can throw before the original, the sound can fail after it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void After(PlayerStore __instance, (int Asked, int Cash, long? Accounted) __state,
            bool __runOriginal, Exception __exception)
        {
            if (__state.Asked == 0)
                return;
            try
            {
                if (!__runOriginal || __exception != null && DirectPayments.Cash(__instance) == __state.Cash)
                    return;
                bool fromStation = Shapes.StationWalletPaying;
                if (!fromStation && !FindSource(new StackTrace(1, false), out fromStation))
                    return;
                if (__state.Asked < 0)
                    DirectPayments.Debit(-(long)__state.Asked, fromStation);
                else
                    Ledger.Record(fromStation ? LedgerRules.StationIncome : "OtherIncome", __state.Asked);
                if (__state.Accounted.HasValue)
                    CashBalance.AccountForCash(__state.Accounted.Value,
                        (long)DirectPayments.Cash(__instance) - __state.Cash);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("mod cash", error);
            }
            finally
            {
                CashBalance.Depth--;
            }
        }

        private static bool FindSource(StackTrace stack, out bool station)
        {
            station = false;
            // The balance sample can still count an unnamed move on the cash side.
            MethodBase caller = Caller(stack);
            if (caller == null)
                return false;
            Assembly assembly = caller.DeclaringType.Assembly;
            if (assembly == typeof(PlayerStore).Assembly)
                return !Excluded(caller);
            station = StationReserve.From(assembly);
            // Reserve transfers cancel out when sampled together. The test routine is also left to the sample.
            return !station || Source(caller).Type.Name is not ("BigCash" or "OfficialApi");
        }

        // A lambda names the enclosing method on the callback. An iterator names it on the state machine.
        private static (Type Type, string Name) Source(MethodBase caller)
        {
            Type type = caller.DeclaringType;
            string name = caller.Name;
            while (type.IsNested && type.Name.StartsWith("<", StringComparison.Ordinal))
            {
                if (name == "MoveNext")
                    name = type.Name;
                type = type.DeclaringType;
            }
            if (name.StartsWith("<", StringComparison.Ordinal))
            {
                int end = name.IndexOf('>');
                if (end > 1)
                    name = name.Substring(1, end - 1).TrimStart('<');
            }
            return (type, name);
        }

        // Only the permit has a separate fee event. Other game callers count by default.
        private static bool Excluded(MethodBase caller)
        {
            var (type, name) = Source(caller);
            return type == typeof(StoreClientList) && name == nameof(StoreClientList.CreateBusinessPermit);
        }

        private static readonly Exception missingCaller = new InvalidOperationException(
            "The ledger could not see who moved some money. "
            + "It is counted under Other payments or Other income (PlayerStore.ModCash).");

        // Mono can omit a frame's method. Harmony may still recognise its address.
        private static MethodBase Caller(StackTrace stack)
        {
            bool seenCash = false;
            for (int depth = 0; depth < stack.FrameCount && depth < 16; depth++)
            {
                var frame = stack.GetFrame(depth);
                MethodBase method = frame?.GetMethod();
                if (method?.DeclaringType == null || method.DeclaringType.Assembly.IsDynamic)
                    method = Original(frame, method) ?? method;
                Type type = method?.DeclaringType;
                if (type == typeof(PlayerStore) && method.Name == nameof(PlayerStore.ModCash))
                {
                    seenCash = true;
                    continue;
                }
                if (!seenCash)
                    continue;
                // A method with no declaring type may itself be the caller. Do not name a deeper one.
                if (type == null)
                    break;
                if (type == typeof(ModHelper) && method.Name == nameof(ModHelper.AddCredit))
                    continue;
                if (type.Assembly != typeof(Harmony).Assembly && type.Assembly != typeof(ModCashPayments).Assembly)
                    return method;
            }
            SuiteMod.WarnOnce("cash caller", missingCaller, () => DescribeFrames(stack));
            return null;
        }

        private static string DescribeFrames(StackTrace stack)
        {
            var details = new StringBuilder(" Frames above the finalizer:");
            try
            {
                int count = Math.Min(stack.FrameCount, 8);
                if (count == 0)
                    details.Append(" none");
                for (int index = 0; index < count; index++)
                {
                    StackFrame frame = stack.GetFrame(index);
                    MethodBase method = frame?.GetMethod();
                    MethodBase original = Original(frame, method);
                    string type = method?.DeclaringType?.FullName;
                    string name = method?.Name;
                    details.Append(' ').Append(type ?? "?").Append('.').Append(name ?? "?")
                        .Append(" (Harmony original: ");
                    if (original == null)
                        details.Append("no");
                    else if (type == null || name == null)
                        details.Append(original.DeclaringType?.FullName ?? "?").Append('.')
                            .Append(original.Name ?? "?");
                    else
                        details.Append("yes");
                    details.Append(')');
                }
            }
            catch (Exception)
            {
                details.Append(" (frame unreadable)");
            }
            return details.ToString();
        }

        private static MethodBase Original(StackFrame frame, MethodBase method)
        {
            try
            {
                var original = Harmony.GetOriginalMethodFromStackframe(frame);
                if (original?.DeclaringType != null)
                    return original;
            }
            catch (Exception) { } // Harmony can still know the replacement when it cannot read the frame.
            if (method is MethodInfo replacement)
                try
                {
                    return Harmony.GetOriginalMethod(replacement);
                }
                catch (Exception) { } // A named method in a dynamic assembly may be unpatched.
            return null;
        }
    }
}

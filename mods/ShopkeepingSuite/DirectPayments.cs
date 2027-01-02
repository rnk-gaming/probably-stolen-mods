using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ShopkeepingSuite
{
    // An inspector's dialogue pays before reporting the bribe. Purchases normally debit cash directly,
    // but a replacement can use PayMoney or ModCash and report the item in either order.
    internal sealed class DirectPayments
    {
        [ThreadStatic] private static DirectPayments current;
        private readonly DirectPayments parent = current;
        private List<(long Amount, bool Station)> unmatched;
        private CashBalance.Reading? before;
        private long price, wholesalePurchases, pending;
        private int items;

        internal static bool Open => current != null;

        internal static bool Enabled => !CashBalance.Suspended && Settings.On("direct_payments")
            && Settings.On("enabled") && Settings.On("ledger");

        // Keep game members out of the JIT boundary of the patches and their guards.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static PlayerStore Player() => PlayerStore.HasInstance ? PlayerStore.Instance : null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Cash(PlayerStore store) => store.playerCash;

        internal static bool IsPlayer(PlayerStore store) => store != null && store == Player();

        // A named measurement may itself run inside a dialogue. Its deferred debits are already explained.
        internal static long Pending()
        {
            long sum = 0;
            for (var frame = current; frame != null; frame = frame.parent)
                sum += frame.pending;
            return sum;
        }

        // A buying prefix may complete the transaction itself and skip the original.
        [HarmonyPriority(Priority.First)]
        internal static void Begin(object __instance, out DirectPayments __state)
        {
            __state = null;
            try
            {
                if (!Enabled)
                    return;
                var frame = new DirectPayments();
                if (__instance is NegociationUIManager && Player() is PlayerStore store)
                    frame.before = new CashBalance.Reading(store, adjusted: true);
                current = __state = frame;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("payment start", error);
            }
        }

        // Positive entries are debits, negative ones are amounts already recorded by RunStats.
        // Match exactly one of each, never across callers or nested dialogues.
        // An unrelated debit equal to the price inside a normal purchase would also match.
        private void Match(long amount, bool station = false)
        {
            unmatched ??= new List<(long, bool)>();
            for (int i = 0; i < unmatched.Count; i++)
                if (unmatched[i].Amount == -amount)
                {
                    pending -= Math.Max(0, unmatched[i].Amount);
                    unmatched.RemoveAt(i);
                    return;
                }
            unmatched.Add((amount, station));
            pending += Math.Max(0, amount);
        }

        // The game debits one rounded price, then reports a separately rounded cost for each item.
        // Wait for the finalizer to tell us whether a replacement ran instead.
        internal static bool Wholesale(int amount)
        {
            if (current == null || !current.before.HasValue)
                return false;
            if (current.items == 0)
            {
                var now = new CashBalance.Reading(Player(), adjusted: true);
                current.price = Math.Max(0, -now.ChangeSince(current.before.Value));
            }
            current.items++;
            current.wholesalePurchases += Math.Max(0, amount);
            return true;
        }

        internal static void Recorded(string name, int amount)
        {
            if (current == null)
                return;
            if (amount > 0 && (name == "OnInspectorBribe" || name == "OnItemBought"))
                current.Match(-amount);
        }

        internal static void End(DirectPayments __state, bool __runOriginal)
        {
            if (__state == null || current != __state)
                return;
            try
            {
                __state.Settle(__runOriginal);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("payment end", error);
            }
            finally
            {
                current = __state.parent;
            }
        }

        private void Settle(bool original)
        {
            // The original pays directly. Replacements may pay either directly or through the payment
            // routines. In the latter case a debit beyond the reported price is a separate payment.
            long purchases = 0;
            if (items > 0)
            {
                bool direct = original || price > 0;
                long cost = direct ? price : pending > 0 ? Math.Min(pending, wholesalePurchases) : wholesalePurchases;
                Ledger.Purchases(cost, items);
                if (!direct)
                    purchases = cost;
            }
            if (unmatched == null)
                return;
            long station = 0, other = 0;
            foreach (var debit in unmatched)
            {
                if (debit.Amount <= 0)
                    continue;
                long covered = Math.Min(debit.Amount, purchases);
                purchases -= covered;
                if (debit.Station)
                    station += debit.Amount - covered;
                else
                    other += debit.Amount - covered;
            }
            if (other > 0)
                Record(other, false);
            if (station > 0)
                Record(station, true);
        }

        internal static void Before(PlayerStore __instance, out int? __state)
        {
            __state = null;
            try
            {
                if (!Enabled || !IsPlayer(__instance))
                    return;
                __state = Cash(__instance);
                CashBalance.Depth++;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("direct payment start", error);
            }
        }

        private static void Record(long amount, bool station) =>
            Ledger.Record(station ? LedgerRules.StationPayments : "PayMoney", amount);

        internal static void Debit(long amount, bool station = false)
        {
            if (current == null)
                Record(amount, station);
            else
                current.Match(amount, station);
        }

        // PayMoney subtracts before playing the sound. A later fault must not hide the payment or the exception.
        internal static void After(PlayerStore __instance, int __0, int? __state, bool __runOriginal)
        {
            try
            {
                if (!__runOriginal || __0 == 0 || !__state.HasValue || !Settings.On("direct_payments")
                    || !IsPlayer(__instance))
                    return;
                long spent = (long)__state.Value - Cash(__instance);
                if (__0 < 0)
                {
                    if (spent < 0)
                        Ledger.Record("OtherIncome", Math.Min(-spent, -(long)__0));
                    return;
                }
                if (spent >= __0)
                    Debit(__0);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("direct payment", error);
            }
            finally
            {
                if (__state.HasValue)
                    CashBalance.Depth--;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Stacking
{
    internal sealed partial class UnitSites
    {
        private void Burglary()
        {
            var pick = Method(typeof(PlayerStore).GetMethod("GetRandomBurglaryEligibleItem"), typeof(GameItem), false);
            var steal = Method(typeof(PlayerStore).GetMethod("StealItem"), typeof(void), false, typeof(GameItem));
            var display = Method(typeof(GameItem).GetMethod("GetDisplayName"), typeof(string), false, typeof(bool));
            var value = Method(typeof(GameItem).GetMethod("GetNegociatedValue"), typeof(long), false);
            var roll = Method(typeof(RNG).GetMethod("GetRandomInt", new[] { typeof(int), typeof(int) }),
                typeof(int), true, typeof(int), typeof(int));
            Change(pick, code =>
            {
                var list = code.Single(i => i.operand is MethodInfo m && m.DeclaringType == typeof(Enumerable)
                    && m.Name == "ToList" && m.ReturnType == typeof(List<GameItem>));
                int index = code.IndexOf(list);
                Require(code.FindIndex(i => i.Calls(roll)) > index && code.Count(i => i.Calls(roll)) == 1
                    && code.Count(i => i.Calls(typeof(List<GameItem>).GetProperty("Count").GetMethod)) == 2);
                code.Insert(index + 1, CodeInstruction.Call(typeof(UnitSites), nameof(Tickets)));
            });
            Change(steal, code =>
            {
                Redirect(code.Single(i => i.Calls(value)), nameof(NegotiatedUnit));
                ConsumeAt(code, 1);
            });
            Change(Method(typeof(PlayerStore).GetMethod("HandleInsurance"), typeof(void), false), code =>
            {
                int theft = code.FindIndex(i => i.Calls(steal));
                var names = code.Take(theft).Where(i => i.Calls(display)).ToArray();
                Require(names.Length == 2 && code.Count(i => i.Calls(pick)) == 2
                    && code.Take(theft).Any(i => i.Calls(typeof(NightLog).GetMethod("BurglaryAlarmFailed")))
                    && code.Take(theft).Any(i => i.Calls(typeof(NightLog).GetMethod("BurglaryNoAlarm"))));
                foreach (var name in names)
                    Redirect(name, nameof(StolenName));
            });
        }

        private static List<GameItem> Tickets(List<GameItem> items) => ExpandGoods(items, false);

        private static string StolenName(GameItem item, bool custom)
        {
            string name = item.GetDisplayName(custom);
            return Units(item, Theft) > 1 ? name + " ×1" : name;
        }

        private static long NegotiatedUnit(GameItem item)
        {
            int before = Live(Theft) ? OneUnit.ShowOne(item) : 0;
            try
            { return item.GetNegociatedValue(); }
            finally { OneUnit.RestorePriceCount(item, before); }
        }

        private static List<GameItem> ExpandGoods(List<GameItem> items, bool distinct)
        {
            try
            {
                return items != null && Live(distinct ? Repo : Theft) && Enabled
                    ? UnitCandidate.Expand(items, distinct) : items;
            }
            catch (Exception error)
            {
                Bridge.Fault("listing goods by quantity", error);
                return items;
            }
        }

        // Distinct entries matter when the collector searches for the closest remaining item.
        // Repeating a reference would exclude the rest of a partly selected stack.
        private void Repossession()
        {
            var find = Method(typeof(PlayerStore).GetMethod("FindRepoItems"), typeof(List<GameItem>), false,
                typeof(List<GameItem>), typeof(int));
            var value = GameValue.FindCurrentValueMethod();
            var selectors = Callbacks(find).ToArray();
            Require(value != null && selectors.Length == 3 && selectors.Count(m =>
                Body(m).Any(i => i.Calls(typeof(List<GameItem>).GetMethod("Contains")))) == 1);
            foreach (var selector in selectors.Where(m => m.ReturnType == typeof(long)))
                Change(selector, code => PriceCalls(code, value, 1));
            Require(patches.Count == 2);
            Change(find, code =>
            {
                PriceCalls(code, value, 4);
                Require(code.Count(i => i.opcode == OpCodes.Ret) == 1);
                code.InsertRange(0, new[] { new CodeInstruction(OpCodes.Ldarg_1),
                    CodeInstruction.Call(typeof(UnitSites), nameof(Candidates)),
                    new CodeInstruction(OpCodes.Starg_S, (byte)1) });
                code.Insert(code.Count - 1, CodeInstruction.Call(typeof(UnitSites), nameof(Sources)));
            });
            Change(Method(typeof(PlayerStore).GetMethod("Repo"), typeof(void), false), code =>
            {
                var selection = code.Single(i => i.Calls(find));
                var destroy = typeof(GameItem).GetMethod("Destroy");
                Require(code.Count(i => i.Calls(typeof(GameItem).GetProperty("name").GetMethod)) == 1
                    && code.Count(i => i.Calls(destroy)) == 1);
                code.Insert(code.IndexOf(selection) + 1, CodeInstruction.Call(typeof(UnitSites), nameof(Slip)));
                Redirect(code.First(i => i.Calls(destroy)), nameof(Collect));
            });
        }

        private static void PriceCalls(List<CodeInstruction> code, MethodInfo price, int expected)
        {
            var calls = code.Where(i => i.Calls(price)).ToArray();
            Require(calls.Length == expected);
            foreach (var call in calls)
                Redirect(call, nameof(CurrentPrice));
        }

        private static List<GameItem> Candidates(List<GameItem> items) => ExpandGoods(items, true);

        private static long CurrentPrice(GameItem item, bool retail, bool children, bool events, bool force, long extra)
        {
            int before = 0;
            if (item is UnitCandidate candidate)
            {
                item = candidate.Source;
                before = OneUnit.ShowOne(item);
            }
            try
            { return item.GetCurrentValue(retail, children, events, force, extra); }
            finally { OneUnit.RestorePriceCount(item, before); }
        }

        private static List<GameItem> Sources(List<GameItem> selected)
        {
            for (int i = 0; i < selected.Count; i++)
                if (selected[i] is UnitCandidate candidate)
                    selected[i] = candidate.Source;
            return selected;
        }

        // Only the slip groups the selected units. The game still controls selection, removal
        // order, slip creation and the next due date.
        private static List<GameItem> Slip(List<GameItem> selected)
        {
            try
            {
                if (!Live(Repo) || !Enabled || !selected.Exists(UnitCandidate.IsStack))
                    return selected;
                var grouped = new List<GameItem>();
                foreach (var group in selected.GroupBy(i => i))
                {
                    var item = group.Key;
                    int count = group.Count();
                    grouped.Add(UnitCandidate.IsStack(item)
                        ? new UnitCandidate(item) { name = item.name + " ×" + count, unitCount = count } : item);
                }
                return grouped;
            }
            catch (Exception error)
            {
                Bridge.Fault("listing repossessed goods", error);
                return selected;
            }
        }

        private static void Collect(GameItem item)
        {
            if (item is UnitCandidate line)
                OneUnit.Take(line.Source, line.unitCount);
            else
                Consume(item, Repo);
        }
    }
}

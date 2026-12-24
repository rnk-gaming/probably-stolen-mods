using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal sealed partial class UnitSites
    {
        private static object skipped;

        private void Feed()
        {
            var feed = Method(typeof(HusbandryHelper).GetMethod("TryFeed"), typeof(void), true,
                typeof(GameItem), typeof(GameInventory));
            var night = Method(typeof(HusbandryHelper).GetMethod("OnAnimalItemDayEnd"), typeof(void), true,
                typeof(GameItem), typeof(GameInventory));
            Require(CallsOnce(night, feed));
            Change(feed, code =>
            {
                Require(code.Any(i => i.LoadsConstant("CALORIE_VALUE_TAG"))
                    && code.Any(i => i.LoadsConstant("CANNED_FOOD_TAG")));
                ConsumeAt(code, 1);
            });
        }

        private void Butcher(bool fish)
        {
            var items = typeof(IEnumerable<GameItem>);
            var item = typeof(GameItem);
            var grid = typeof(GameGridInventory);
            var count = typeof(int).MakeByRefType();
            var run = Method(typeof(MachineAutoButcher).GetMethod("Run"), typeof(void), true, item, typeof(bool));
            var page = fish
                ? Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "RunTank"), typeof(void),
                    true, item, items, item, grid, count, count)
                : Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "RunCage"), typeof(void),
                    true, item, items, grid, count);
            var outcome = typeof(MachineAutoButcher).GetNestedType("Outcome", BindingFlags.NonPublic);
            Require(outcome.IsEnum && Enum.IsDefined(outcome, "Skipped"));
            skipped = Enum.Parse(outcome, "Skipped");
            var process = fish
                ? Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "ProcessFish"),
                    outcome, true, item, item, grid, item)
                : Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "ProcessAnimal"),
                    outcome, true, item, item, grid);
            var cut = fish
                ? Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "TryButcherFish"),
                    outcome, true, item, grid, item)
                : Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "TryButcherAnimal"),
                    outcome, true, item, grid);
            var host = Method(typeof(MachineAutoButcher).GetMethod("GetHost"), item, true, item);
            Method(typeof(GameItem).GetMethod("GetSplitItem"), item, false, typeof(int));
            Method(typeof(GameItemElement).GetMethod("IsDestroyed"), typeof(bool), false);
            var complete = fish ? null
                : Method(typeof(HusbandryHelper).GetMethod("CompleteButcher"), typeof(void), true, item);
            var destroy = typeof(GameItem).GetMethod("Destroy");
            var body = Body(page);
            var calls = Body(run);
            CheckKeepers(body);
            var processing = Body(process);
            CheckStorage(fish, processing, cut, outcome);
            Require(calls.Count(i => i.Calls(page)) == 2 && calls.Any(i => i.Calls(host))
                && body.Count(i => i.Calls(process)) == 1 && processing.Any(i => i.Calls(cut))
                && CallsOnce(cut, fish ? destroy : complete) && (fish || CallsOnce(complete, destroy)));
            // Hook the small processing routine before Harmony compiles the caller, which can inline it.
            Wrap(process, Hook(nameof(Select)), Hook(nameof(Release)));
            Wrap(page, Hook(fish ? nameof(Fish) : nameof(Animals)));
        }

        private static void CheckStorage(bool fish, List<CodeInstruction> process, MethodInfo cut, Type outcome)
        {
            var item = typeof(GameItem);
            var grid = typeof(GameGridInventory);
            // The game's scanner needs a literal lookup in each branch.
            var store = fish
                ? AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "TryStoreFish")
                : AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "TryStoreAnimal");
            Method(store, outcome, true, item, grid);
            var fits = Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "FitsTray"),
                typeof(bool), true, grid, item);
            var kill = fish
                ? Method(typeof(AquacultureHelper).GetMethod("OnFishDead"), typeof(void), true, item)
                : Method(typeof(HusbandryHelper).GetMethod("OnAnimalDead"), typeof(void), true, item, typeof(bool));
            var body = Body(store);
            int room = body.FindIndex(i => i.Calls(fits));
            int death = body.FindIndex(i => i.Calls(kill));
            Require(process.Any(i => i.Calls(store)) && room >= 0 && death > room
                && body.FindIndex(i => i.Calls(cut)) > death);
        }

        private static void CheckKeepers(List<CodeInstruction> body)
        {
            var sex = typeof(Func<GameItem, string>);
            var test = typeof(Func<GameItem, bool>);
            var count = typeof(int).MakeByRefType();
            var keep = Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "PickKeepers"),
                typeof(HashSet<GameItem>), true, typeof(List<GameItem>), typeof(int), typeof(int), sex,
                typeof(Func<GameItem, int>), test, test, test);
            var outside = Method(AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "CountProtectedOutside"),
                typeof(void), true, typeof(IEnumerable<GameItem>), typeof(List<GameItem>), sex, typeof(bool),
                count, count);
            Require(body.Any(i => i.Calls(keep)) && body.Any(i => i.Calls(outside))
                && Body(keep).Any(i => i.Calls(typeof(HashSet<GameItem>).GetMethod("Add")))
                && Body(outside).Any(i => i.Calls(typeof(List<GameItem>).GetMethod("Contains"))));
        }

        private static void Animals(GameItem __0, ref IEnumerable<GameItem> __1) => Expand(__0, ref __1, false);
        private static void Fish(GameItem __0, ref IEnumerable<GameItem> __1) => Expand(__0, ref __1, true);

        private static void Expand(GameItem machine, ref IEnumerable<GameItem> items, bool fish)
        {
            try
            {
                if (!Live(fish ? Tank : Cage) || !(items is List<GameItem> list)
                    || !Enabled || MachineAutoButcher.GetHost(machine) != null)
                    return;
                string tag = fish ? "FISH_ITEM_TAG" : "ANIMAL_ITEM_TAG";
                // RunTank moves roe directly, without going through ProcessFish.
                bool Individual(GameItem item) => item.unitCount > 1 && item.IsTag(tag)
                    && (!fish || !(item.IsTag("FISH_ROE_TAG") || item.IsTag("FISH_FRY_TAG")));
                items = UnitCandidate.Expand(list, true, Individual);
            }
            catch (Exception error) { Bridge.Fault("counting Auto Butcher candidates", error); }
        }

        private static bool Select(ref GameItem __1, ref object __result, out UnitCandidate __state)
        {
            __state = null;
            if (!(__1 is UnitCandidate candidate))
                return true;
            GameItem source = candidate.Source;
            __1 = source;
            if (!Available(candidate))
            {
                __result = skipped;
                return false;
            }
            if (source.unitCount <= 1)
                return true;

            int before = source.unitCount;
            GameItem unit = null;
            // GetSplitItem can lower the count before invoking another mod. Do not retry that call.
            __state = candidate;
            try
            {
                unit = OneUnit.Split(source, 1);
            }
            catch
            {
                __state = null;
                candidate.Run.Stopped = true;
                RestGuard.RestoreCount(source, before);
                throw;
            }
            try
            {
                Require(unit != null && !ReferenceEquals(source, unit) && unit.parentInventory == null
                    && unit.identifier == source.identifier && unit.unitCount == 1 && source.unitCount == before - 1
                    && !RestGuard.Gone(unit));
                EngineRules.CopyUnit(source, unit);
                candidate.Split = unit;
                __1 = unit;
                return true;
            }
            catch (Exception error)
            {
                candidate.Run.Stopped = true;
                __result = skipped;
                __state = null;
                Bridge.Fault("splitting Auto Butcher stock", error);
                try
                {
                    if (unit?.parentInventory == null && !ReferenceEquals(unit, source))
                        RestGuard.RestoreSplit(source, unit, before, 0, false, "butchering");
                    else if (ReferenceEquals(unit, source))
                        RestGuard.RestoreCount(source, before);
                    Runtime.Redraw(source);
                }
                catch (Exception fault) { Bridge.Fault("restoring Auto Butcher stock", fault, true); }
                return false;
            }
        }

        private static bool Available(UnitCandidate candidate)
        {
            try
            {
                if (candidate.Run.Stopped || candidate.Handled || RestGuard.Gone(candidate.Source)
                    || !ReferenceEquals(candidate.Source.parentInventory, candidate.Home))
                    return false;
                candidate.Handled = true;
                return true;
            }
            catch (Exception error)
            {
                Bridge.Fault("checking Auto Butcher stock", error);
                candidate.Run.Stopped = true;
                return false;
            }
        }

        private static void Release(UnitCandidate __state)
        {
            var unit = __state?.Split;
            if (unit == null)
                return;
            var source = __state.Source;
            try
            {
                // The game checks room again after killing. If storage and cutting both fail,
                // the dead item needs its own place beside the remaining live stock.
                if (unit.parentInventory == null && unit.unitCount > 0 && !RestGuard.Gone(unit)
                    && (RestGuard.Gone(source) || unit.IsTag("ANIMAL_IS_DEAD_TAG") != source.IsTag("ANIMAL_IS_DEAD_TAG")
                        || unit.IsTag("FISH_IS_DEAD_TAG") != source.IsTag("FISH_IS_DEAD_TAG")))
                {
                    if (RestGuard.PlaceRest(__state.Home, unit, unit.unitCount, out _) == 0)
                        return;
                    __state.Run.Stopped = true;
                    Bridge.Report("butcher full", "no room for the carcass. Returning the unit to its stack.");
                }
            }
            catch (Exception error)
            {
                __state.Run.Stopped = true;
                Bridge.Fault("placing an Auto Butcher carcass", error, true);
            }
            if (!OneUnit.ReturnUnused(source, unit))
                __state.Run.Stopped = true;
        }
    }
}

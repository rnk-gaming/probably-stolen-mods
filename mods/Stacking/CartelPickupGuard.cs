using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // List entries drive the delivery count, average purity and reputation. The game then destroys each
    // listed item still in an inventory. The first destruction removes it, so repeats have no effect.
    internal static class CartelPickupGuard
    {
        internal static Func<(MethodInfo Consume, IEnumerable<TypeInfo> Closures)> FindMembers = () =>
            (AccessTools.DeclaredMethod(typeof(StoreClientListCartel), "ConsumeDust", new[] { typeof(List<GameItem>) }),
                typeof(StoreClientListCartel).GetTypeInfo().DeclaredNestedTypes);
        internal const string Place = "weekly cartel pickup";
        private static Func<object, List<GameItem>> readItems;

        internal static void Reset() => readItems = null;

        internal static void TryInstall() => UnitSites.Install(Place, Prepare);

        private static void Prepare(UnitSites sites)
        {
            if (!TryFindGame(out var target, out var field))
            {
                Bridge.Report("cartel pickup shape",
                    "the weekly cartel pickup has an unexpected shape; its stack count was not patched.");
                return;
            }
            readItems = CachedFieldReader.Instance<object, List<GameItem>>(field);
            // Measure the game's addition as close to it as possible.
            var guard = typeof(CartelPickupGuard);
            sites.Wrap(target, new HarmonyMethod(guard, nameof(Prefix)) { priority = Priority.Last },
                postfix: new HarmonyMethod(guard, nameof(Postfix)) { priority = Priority.First });
        }

        internal static bool TryFindGame(out MethodInfo target, out FieldInfo field)
        {
            var (consume, closures) = FindMembers();
            return TryFind(consume, closures, out target, out field) && CountsEntries(target, field, consume);
        }

        // Check the weekly client's own methods and captured actions once, without constructing a client.
        // If the game starts counting units itself, adding references would pay for the same units twice.
        private static bool CountsEntries(MethodInfo callback, FieldInfo list, MethodInfo consume)
        {
            Type owner = typeof(StoreClientListCartel);
            MethodInfo weekly = AccessTools.DeclaredMethod(owner, "CreateCartelHandlerWeekly", Type.EmptyTypes);
            MethodInfo counters = AccessTools.DeclaredMethod(typeof(EmporiumEntry), "GetCountersItems",
                Type.EmptyTypes);
            PropertyInfo units = typeof(GameItem).GetProperty(nameof(GameItem.unitCount));
            if (!PatchSupport.MethodFits(weekly, typeof(StoreClient), true, true)
                || !PatchSupport.MethodFits(counters, typeof(List<GameItem>), false, true)
                || !MemberShape.Property(units, typeof(int), isStatic: false, publicGetter: true, noIndex: true))
                return false;

            MethodInfo count = typeof(List<GameItem>).GetProperty(nameof(List<GameItem>.Count)).GetMethod;
            var pending = new Stack<MethodInfo>();
            var visited = new HashSet<MethodInfo>();
            pending.Push(weekly);
            bool counted = false, consumed = false;
            while (pending.Count > 0)
            {
                MethodInfo method = pending.Pop();
                if (!visited.Add(method))
                    continue;
                var code = UnitSites.ReadCode(method);
                if (method == callback && !AddsArgument(code, list))
                    return false;
                bool readsCounters = false, collects = false;
                for (int i = 0; i < code.Count; i++)
                {
                    if (!(code[i].operand is MethodInfo member))
                        continue;
                    if (member == units.GetMethod)
                        return false;
                    Type type = member.DeclaringType;
                    if (member == counters || type == owner || type?.DeclaringType == owner)
                        pending.Push(member);
                    else if (HelperCountsUnits(member, units.GetMethod, visited))
                        return false;
                    if (member == counters && code[i].Calls(counters))
                        readsCounters = true;
                    if (readsCounters && member == callback && code[i].opcode == OpCodes.Ldftn)
                        collects = true;
                    if (member == consume || (collects && member == count))
                    {
                        if (i == 0 || !code[i - 1].LoadsField(list) || !code[i].Calls(member))
                            return false;
                        counted |= member == count;
                        consumed |= member == consume;
                    }
                }
            }
            return counted && consumed;
        }

        // The receiver of an item method matters too. The list holds GameItem references,
        // but Destroy dispatches to the concrete inventory element.
        private static bool HelperCountsUnits(MethodInfo method, MethodInfo getter, HashSet<MethodInfo> visited)
        {
            if (method.DeclaringType?.Assembly != typeof(GameItem).Assembly)
                return false;
            if (method == typeof(GameItem).GetMethod(nameof(GameItem.Destroy)))
                method = typeof(GameItemElement).GetMethod(nameof(GameItemElement.Destroy));
            if (!visited.Add(method) || method.IsAbstract)
                return false;
            bool TakesItems(Type type) => typeof(GameItem).IsAssignableFrom(type)
                || typeof(IEnumerable<GameItem>).IsAssignableFrom(type);
            return ((!method.IsStatic && TakesItems(method.DeclaringType))
                || method.GetParameters().Any(p => TakesItems(p.ParameterType)))
                && UnitSites.ReadCode(method).Any(i => i.Calls(getter));
        }

        private static bool AddsArgument(List<CodeInstruction> code, FieldInfo list)
        {
            MethodInfo add = typeof(List<GameItem>).GetMethod(nameof(List<GameItem>.Add));
            int index = code.FindIndex(i => i.Calls(add));
            return index >= 2 && code[index - 2].LoadsField(list) && code[index - 1].IsLdarg(1);
        }

        internal static bool TryFind(MethodInfo consume, IEnumerable<TypeInfo> closures,
            out MethodInfo target, out FieldInfo field)
        {
            target = null;
            field = null;
            if (!PatchSupport.MethodFits(consume, typeof(void), true, false, typeof(List<GameItem>))
                || !consume.IsPrivate)
                return false;

            foreach (TypeInfo closure in closures)
            {
                MethodInfo[] methods = UnitSites.Generated(closure.DeclaredMethods)
                    .Where(method => PatchSupport.MethodFits(method, typeof(void), false, false, typeof(GameItem)))
                    .ToArray();
                if (methods.Length == 0)
                    continue;
                FieldInfo[] fields = closure.DeclaredFields
                    .Where(candidate => MemberShape.Field(candidate, typeof(List<GameItem>))).ToArray();
                if (fields.Length == 0)
                    continue;
                if (target != null || fields.Length != 1 || fields[0].IsStatic || methods.Length != 1)
                    return false;
                target = methods[0];
                field = fields[0];
            }
            return target != null;
        }

        private static void Prefix(object __instance, out (List<GameItem> Items, int Count) __state)
        {
            __state = default;
            try
            {
                if (!UnitSites.Live(Place) || !UnitSites.Enabled)
                    return;
                List<GameItem> items = readItems(__instance);
                if (items != null)
                    __state = (items, items.Count);
            }
            catch (Exception error) { Bridge.Fault("reading the weekly cartel pickup list", error); }
        }

        private static void Postfix(object __instance, GameItem __0, bool __runOriginal,
            (List<GameItem> Items, int Count) __state)
        {
            try
            {
                List<GameItem> items = __state.Items;
                if (!__runOriginal || items == null || ReferenceEquals(__0, null)
                    || items.Count - 1 != __state.Count || !ReferenceEquals(items[__state.Count], __0)
                    || !ReferenceEquals(readItems?.Invoke(__instance), items))
                    return;
                int units = __0.unitCount;
                if (units <= 1)
                    return;

                // Two views of the same stack can pay only once. Undo just the duplicate the game added.
                for (int index = 0; index < __state.Count; index++)
                    if (ReferenceEquals(items[index], __0))
                    {
                        items.RemoveAt(__state.Count);
                        return;
                    }

                var extra = new GameItem[units - 1];
                Array.Fill(extra, __0);
                // Each path ends with one list edit. No inventory mutation or retry marker is needed.
                items.AddRange(extra);
            }
            catch (Exception error) { Bridge.Fault("counting weekly cartel pickup units", error); }
        }
    }
}

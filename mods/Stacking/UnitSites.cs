using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Prepare every change for one operation before connecting any of them. A changed operation
    // must not leave, for example, the price of one gun paired with destruction of the whole pile.
    internal sealed partial class UnitSites
    {
        internal static Func<MethodInfo, List<CodeInstruction>> ReadCode = method =>
            PatchProcessor.ReadMethodBody(method).Select(i => new CodeInstruction(i.Key, i.Value)).ToList();
        internal static Action<Harmony, MethodInfo, HarmonyMethod, HarmonyMethod, HarmonyMethod, HarmonyMethod> Patch =
            (h, target, prefix, postfix, edit, final) => h.Patch(target, prefix, postfix, edit, final);
        private const string Orders = "gunsmith orders";
        private const string Theft = "burglary";
        private const string Repo = "repossession";
        private const string Cage = "Auto Butcher animals";
        private const string Tank = "Auto Butcher fish";
        private static readonly Dictionary<MethodBase, (string Place, Action<List<CodeInstruction>> Edit)> edits =
            new();
        // Missing until attempted, false during installation and after a refusal or later shape change.
        private static readonly Dictionary<string, bool> live = new();
        private readonly string place;
        private UnitSites(string place) => this.place = place;
        private readonly List<(MethodInfo Target, HarmonyMethod Prefix, HarmonyMethod Postfix,
            HarmonyMethod Edit, HarmonyMethod Final)> patches = new();
        private static string connecting;
        internal static bool Live(string place) => live.TryGetValue(place, out bool active) && active;
        internal static bool Enabled => Bridge.Active && (Runtime.Mode == StackMode.Own
            || Runtime.Mode == StackMode.Economy) && Bridge.Switch("enabled");

        internal static void Reset()
        {
            CartelPickupGuard.Reset();
            live.Clear();
            edits.Clear();
        }

        internal static void TryInstall()
        {
            Install("Li's supplies", sites => sites.Li());
            Install(Orders, sites => sites.Guns());
            Install("night feeding", sites => sites.Feed());
            Install(Cage, sites => sites.Butcher(false));
            Install(Tank, sites => sites.Butcher(true));
            Install(Theft, sites => sites.Burglary());
            Install(Repo, sites => sites.Repossession());
            Install("front counter waste", sites => sites.Waste(nameof(EmporiumEntry.ClearFrontInv)));
            Install("unowned front counter waste", sites => sites.Waste(nameof(EmporiumEntry.ClearFrontInvNonOwned)));
            Install("unowned back counter waste", sites => sites.Waste(nameof(EmporiumEntry.ClearBackInvNonOwned)));
            Install("dumped waste", sites => sites.Waste(nameof(EmporiumEntry.TransferAfterhourToInv)));
            Install("revoked permits", sites => sites.Permit());
        }

        internal static void Install(string place, Action<UnitSites> prepare)
        {
            if (!Bridge.Active || !live.TryAdd(place, false))
                return;
            var sites = new UnitSites(place);
            bool cartel = place == CartelPickupGuard.Place;
            Harmony harmony = null;
            try
            {
                // The pickup only reads counts and checks the getter with the rest of its shape.
                if (!cartel)
                {
                    var units = typeof(GameItem).GetProperty(nameof(GameItem.unitCount));
                    Require(MemberShape.Property(units, typeof(int), false, true, true)
                        && units.GetSetMethod() != null);
                }
                prepare(sites);
                if (sites.patches.Count == 0)
                    return;
                harmony = new Harmony(Bridge.HarmonyId);
                connecting = place;
                foreach (var patch in sites.patches)
                    Patch(harmony, patch.Target, patch.Prefix, patch.Postfix, patch.Edit, patch.Final);
                live[place] = true;
                Bridge.Report("installed " + place, "installed " + place + ".");
            }
            catch (Exception error)
            {
                foreach (var patch in sites.patches)
                {
                    edits.Remove(patch.Target);
                    foreach (var hook in new[] { patch.Prefix, patch.Postfix, patch.Final, patch.Edit })
                        if (hook != null)
                            PatchSupport.Remove(harmony, patch.Target, hook.method, cartel
                                ? "removing the cartel pickup " + (hook == patch.Prefix ? "prefix" : "postfix")
                                : "removing " + place, Bridge.Fault);
                }
                ReportNotes.Refused(place + ": " + (error.GetType() == typeof(InvalidOperationException)
                    && error.Message == Changed
                    ? Changed : "patch failed (" + error.GetType().Name + ")"));
                if (cartel)
                    Bridge.Fault("connecting the weekly cartel pickup", error);
                else
                {
                    FaultGuard.Count("units " + place, error);
                    Bridge.Report("units " + place, place + " could not be patched. Check the game version. "
                        + error.Message);
                }
            }
            finally { connecting = null; }
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(UnitSites), name);

        private const string Changed = "The game's method or its use of units has changed.";

        private static void Require(bool fits)
        {
            if (!fits)
                throw new InvalidOperationException(Changed);
        }

        // ReadMethodBody returns variable metadata. Harmony supplies local builders when patching.
        private static int Local(CodeInstruction instruction) =>
            instruction.operand is LocalVariableInfo info ? info.LocalIndex : instruction.LocalIndex();

        private static MethodInfo Method(MethodInfo method, Type result, bool isStatic, params Type[] args)
        {
            Require(PatchSupport.MethodFits(method, result, isStatic, false, args)
                && !method.IsGenericMethod && !method.DeclaringType.IsGenericType);
            return method;
        }

        private static List<CodeInstruction> Body(MethodInfo method)
        {
            var code = ReadCode(method);
            Require(!ReadsUnits(code));
            return code;
        }

        private static bool ReadsUnits(List<CodeInstruction> code)
        {
            var units = typeof(GameItem).GetProperty(nameof(GameItem.unitCount));
            return code.Any(i => i.Calls(units.GetMethod) || i.Calls(units.SetMethod));
        }

        private static bool CallsOnce(MethodInfo caller, MethodInfo target) =>
            Body(caller).Count(i => i.Calls(target)) == 1;

        // Keep the original instruction's labels and exception blocks.
        private static void Redirect(CodeInstruction call, string name)
        {
            call.opcode = OpCodes.Call;
            call.operand = AccessTools.Method(typeof(UnitSites), name);
        }

        internal static IEnumerable<MethodInfo> Generated(IEnumerable<MethodInfo> methods) =>
            methods.Where(m => !m.IsGenericMethod && !m.DeclaringType.IsGenericType
                && m.DeclaringType.IsDefined(typeof(CompilerGeneratedAttribute), false));

        private static IEnumerable<MethodInfo> Callbacks(MethodInfo factory) =>
            Generated(Body(factory).Where(i => i.opcode == OpCodes.Ldftn).Select(i => (MethodInfo)i.operand))
                .Where(m => m.DeclaringType.DeclaringType == factory.DeclaringType);

        internal void Wrap(MethodInfo target, HarmonyMethod prefix, HarmonyMethod final = null,
            HarmonyMethod postfix = null) => patches.Add((target, prefix, postfix, null, final));

        private void Change(MethodInfo target, Action<List<CodeInstruction>> edit)
        {
            edit(Body(target));
            edits.Add(target, (place, edit));
            patches.Add((target, null, null, Hook(nameof(Transpile)), null));
        }

        private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var code = instructions.ToList();
            if (!edits.TryGetValue(original, out var site))
            {
                Require(connecting == null);
                return code;
            }
            // Check the actual stream as well. Another transpiler may have changed our call site.
            try
            {
                Require(!ReadsUnits(code));
                var changed = code.Select(i => new CodeInstruction(i)).ToList();
                site.Edit(changed);
                return changed;
            }
            catch (Exception error) when (connecting != site.Place)
            {
                // Installation failures roll back the group above. A later recompile belongs
                // to somebody else's Patch call and must return their stream intact.
                live[site.Place] = false;
                Bridge.Fault("checking the changed body of " + original.Name + " for " + site.Place, error);
                return code;
            }
        }

        private void ConsumeAt(List<CodeInstruction> code, int expected, int? sourceLocal = null)
        {
            var destroy = Method(typeof(GameItem).GetMethod(nameof(GameItem.Destroy)), typeof(void), false);
            var calls = code.Where(i => i.Calls(destroy)).ToList();
            Require(calls.Count == expected);
            foreach (var call in calls)
            {
                int index = code.IndexOf(call);
                if (sourceLocal.HasValue)
                    Require(index > 0 && code[index - 1].opcode.Name.StartsWith("ldloc")
                        && Local(code[index - 1]) == sourceLocal);
                call.opcode = OpCodes.Ldstr;
                call.operand = place;
                code.Insert(index + 1, CodeInstruction.Call(typeof(UnitSites), nameof(Consume)));
            }
        }

        private static void Consume(GameItem item, string place)
        {
            if (Live(place))
                OneUnit.Take(item, 1);
            else
                item.Destroy();
        }

        private static int Units(GameItem item, string place)
        {
            try
            { return Live(place) && UnitCandidate.IsStack(item) && Enabled ? item.unitCount : 1; }
            catch (Exception error)
            {
                Bridge.Fault("counting units", error);
                return 1;
            }
        }

        // Replace only the increment feeding the very same integer field. The game still chooses
        // whether, when and which counter to update.
        private void Increment(List<CodeInstruction> code, FieldInfo field, CodeInstruction load,
            CodeInstruction current = null)
        {
            Require(MemberShape.Field(field, typeof(int), false));
            int index = code.FindIndex(i => i.StoresField(field));
            bool temporary = index >= 6 && code[index - 6].LoadsField(field)
                && code[index - 5].opcode.Name.StartsWith("stloc") && code[index - 4].IsLdarg(0)
                && code[index - 3].opcode.Name.StartsWith("ldloc")
                && Local(code[index - 5]) == Local(code[index - 3]);
            Require(index >= 3 && (temporary || code[index - 3].LoadsField(field)) && code[index - 2].LoadsConstant(1)
                && code[index - 1].opcode == OpCodes.Add && code.Count(i => i.StoresField(field)) == 1);
            var one = code[index - 2];
            one.opcode = load.opcode;
            one.operand = load.operand;
            code.Insert(index - 1, CodeInstruction.Call(typeof(UnitSites), nameof(Units)));
            code.Insert(index - 1, new CodeInstruction(OpCodes.Ldstr, place));
            if (current != null)
                code.Insert(index - 1, new CodeInstruction(current.opcode, current.operand));
        }
    }
}

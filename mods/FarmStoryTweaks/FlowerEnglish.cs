using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace FarmStoryTweaks
{
    internal sealed class FlowerEnglish
    {
        private const string Owner = "mod.rnk.farm-story-tweaks.flower-english";
        private static readonly Harmony Harmony = new Harmony(Owner);
        private static readonly MethodInfo TranslateCall =
            AccessTools.DeclaredMethod(typeof(FlowerEnglish), nameof(Translate));
        private static readonly MethodInfo RefreshCall =
            AccessTools.DeclaredMethod(typeof(FlowerEnglish), nameof(Refresh));
        private static FlowerEnglish plan;
        private static FlowerEnglish active;

        internal static Func<string[]> ReadRows = FlowerEnglishTable.Read;
        internal static Func<string, Type> FindType = FlowerEnglishShape.Find;
        internal static Action<Harmony, MethodBase, HarmonyMethod> Patch =
            (harmony, target, transpiler) => harmony.Patch(target, transpiler: transpiler);

        private readonly Dictionary<string, string> answers;
        private readonly Func<bool> isEnglish;
        private readonly FlowerEnglishLists lists;
        private readonly List<MethodBase> attempted = new List<MethodBase>();

        private FlowerEnglish(Dictionary<string, string> answers, FlowerEnglishShape shape)
        {
            this.answers = answers;
            isEnglish = shape.IsEnglish;
            lists = new FlowerEnglishLists(shape.Fields, answers);
        }

        internal static void Enable()
        {
            if (active != null)
                return;
            string where = "reading the Flower Spirit translation table";
            try
            {
                Dictionary<string, string> answers = FlowerEnglishTable.Parse(ReadRows());
                if (answers.Count == 0)
                    return;
                if (plan != null)
                    Remove();

                where = "checking the Flower Spirit text API";
                var shape = new FlowerEnglishShape(FindType);
                var prepared = new FlowerEnglish(answers, shape);
                var targets = shape.Methods.Where(prepared.HasText).ToArray();
                where = "installing the Flower Spirit translation";
                plan = prepared;
                var transpiler = new HarmonyMethod(typeof(FlowerEnglish), nameof(Transpile));
                foreach (MethodBase target in targets)
                {
                    // Harmony can register the transpiler before failing to rebuild the method.
                    prepared.attempted.Add(target);
                    Patch(Harmony, target, transpiler);
                }
                active = prepared;
                Refresh();
            }
            catch (Exception error)
            {
                try
                {
                    Remove();
                }
                catch (Exception rollback)
                {
                    error = new AggregateException(error, rollback);
                }
                Faults.ReportWithStack(where, error);
            }
        }

        internal static void Disable() => Faults.Guard("removing the Flower Spirit translation", Remove);

        private static void Remove()
        {
            active = null;
            FlowerEnglish installed = plan;
            if (installed == null)
                return;
            List<Exception> failures = null;
            for (int i = installed.attempted.Count - 1; i >= 0; i--)
            {
                MethodBase target = installed.attempted[i];
                try
                {
                    if (Harmony.GetPatchInfo(target)?.Owners.Contains(Owner) == true)
                        Harmony.Unpatch(target, HarmonyPatchType.Transpiler, Owner);
                    installed.attempted.RemoveAt(i);
                }
                catch (Exception error)
                {
                    (failures ??= new List<Exception>()).Add(error);
                }
            }
            installed.lists.Restore();
            if (failures != null)
                throw new AggregateException(failures);
            plan = null;
        }

        private bool HasText(MethodBase target) => PatchProcessor.ReadMethodBody(target)
            .Any(instruction => CallAfter(instruction.Key, instruction.Value) != null);

        private MethodInfo CallAfter(OpCode opcode, object operand)
        {
            if (opcode == OpCodes.Ldstr && operand is string text && answers.ContainsKey(text))
                return TranslateCall;
            // A list can be read before any literal, so refresh it at the load before it is indexed.
            if (opcode == OpCodes.Ldsfld && operand is FieldInfo field && lists.Contains(field))
                return RefreshCall;
            return null;
        }

        private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                MethodInfo call = plan?.CallAfter(instruction.opcode, instruction.operand);
                yield return instruction;
                if (call != null)
                    yield return new CodeInstruction(OpCodes.Call, call);
            }
        }

        private static void Refresh() => active?.UseEnglish();

        private static string Translate(string text)
        {
            FlowerEnglish current = active;
            return current != null && current.UseEnglish() && current.answers.TryGetValue(text, out string english)
                ? english : text;
        }

        private bool UseEnglish()
        {
            try
            {
                bool english = isEnglish();
                lists.Synchronise(english);
                return english;
            }
            catch (Exception error)
            {
                Faults.Guard("restoring the Flower Spirit lists", lists.Restore);
                Faults.Report("checking the Flower Spirit language", error);
                return false;
            }
        }
    }
}

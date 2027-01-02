using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace LocalMods
{
    [HarmonyPatch]
    internal static class SingleDropEndingPatch
    {
        private static MethodBase TargetMethod() => DropEnding.SingleMethod();
        private static bool Prepare() => DropEnding.PrepareSingle();

        [HarmonyPriority(Priority.First)]
        private static void Prefix(object __instance, bool __0, GameItemElement ___currentItem,
            GameItem ___lastItem, int ___currentRemove, out DropEnding.Drop __state) =>
            __state = DropEnding.Begin(__0, ___currentItem, ___lastItem, ___currentRemove, __instance);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(DropEnding.Drop __state, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Report(__state);
        }

        private static void Finalizer(DropEnding.Drop __state) => DropEnding.End(__state);
    }

    [HarmonyPatch]
    internal static class GroupDropEndingPatch
    {
        private static MethodBase TargetMethod() => DropEnding.GroupMethod();
        private static bool Prepare() => DropEnding.PrepareGroup();

        [HarmonyPriority(Priority.First)]
        private static void Prefix(List<GameItemElement> ___selectedItems, out DropEnding.Drop __state) =>
            __state = DropEnding.BeginGroup(___selectedItems);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(DropEnding.Drop __state, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Report(__state);
        }

        private static void Finalizer(DropEnding.Drop __state) => DropEnding.End(__state);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayHaveValidInventorySlot), new[] { typeof(GameItem) })]
    internal static class UpgradeAdmissionPatch
    {
        private static bool Prepare() => DropEnding.UpgradeReady;

        [HarmonyPriority(Priority.Low)]
        private static void Postfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            if (!__result)
                return;
            var drop = DropEnding.Active;
            if (drop == null)
            {
                if (DropEnding.PreviewAllows(__0, __instance))
                    __result = false;
                return;
            }
            var attempt = DropEnding.Match(__0, __instance);
            if (attempt != null && drop.TargetQueries == 0
                && (drop.Handler == null ? attempt.KeepAtSource : DropEnding.KeepAtSource(drop, attempt)))
                __result = false;
        }
    }

    [HarmonyPatch]
    internal static class UpgradeQueryPatch
    {
        private static bool Prepare() => DropEnding.UpgradeReady;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.MayTarget),
                new[] { typeof(GameItem) });
            yield return AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.CanTarget),
                new[] { typeof(GameItem) });
        }

        private static void Prefix(GameItem __instance, GameItem __0, out DropEnding.Drop __state)
        {
            __state = DropEnding.Match(__instance, __0) == null ? null : DropEnding.Active;
            if (__state != null)
                __state.TargetQueries++;
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(GameItem __instance, GameItem __0, DropEnding.Drop __state)
        {
            var attempt = __state == null ? null : DropEnding.Match(__instance, __0);
            if (attempt != null && attempt.BeforeUse == 0)
                attempt.ObservedUnits = __instance.unitCount;
        }

        private static void Finalizer(DropEnding.Drop __state)
        {
            if (__state != null)
                __state.TargetQueries--;
        }
    }

    [HarmonyPatch]
    internal static class GroupUpgradeAdmissionPatch
    {
        private static MethodBase TargetMethod() => DropEnding.GroupMethod();
        private static bool Prepare() => DropEnding.UpgradeReady && DropEnding.GroupFits();

        [HarmonyPriority(Priority.Last)]
        private static void Prefix()
        {
            DropEnding.ClearPreview();
            var drop = DropEnding.Active;
            if (drop?.Attempts == null)
                return;
            // Later members retain the group's initial answer when earlier ones fill the target.
            foreach (var attempt in drop.Attempts)
                attempt.KeepAtSource = DropEnding.KeepAtSource(drop, attempt);
        }

        [HarmonyPriority(Priority.First)]
        private static void Postfix(bool __runOriginal) => DropEnding.RepeatUpgrades(__runOriginal);
    }

    [HarmonyPatch]
    internal static class SingleUpgradeRepeatPatch
    {
        private static MethodBase TargetMethod() => DropEnding.SingleMethod();
        private static bool Prepare() => DropEnding.UpgradeReady && DropEnding.SingleFits();

        private static void Prefix() => DropEnding.ClearPreview();

        [HarmonyPriority(Priority.First)]
        private static void Postfix(bool __runOriginal) => DropEnding.RepeatUpgrades(__runOriginal);
    }

    internal static partial class DropEnding
    {
        internal static readonly MethodInfo DragMethod = AccessTools.DeclaredMethod(typeof(ItemMouseDragHandler),
            "Drag", new[] { typeof(Vector3) });
        private static readonly Func<GameItem, GameItem, bool> preview = PreviewQuestion();
        private static readonly Lazy<bool> previewReady = new Lazy<bool>(() => preview != null && UpgradeReady
            && Prepare(PreviewFits, "ItemMouseDragHandler.Drag admission preview"));

        [ThreadStatic] private static GameItem draggedSource, previewSource, previewTarget;
        [ThreadStatic] private static bool previewUse, askingPreview;

        static partial void ConfigureUpgradePreview(ref Func<GameItem, GameItem, bool> question);

        private static Func<GameItem, GameItem, bool> PreviewQuestion()
        {
            Func<GameItem, GameItem, bool> question = null;
            ConfigureUpgradePreview(ref question);
            return question;
        }

        internal static bool PreviewReady => previewReady.Value;

        private static bool PreviewFits() => SingleFits() && PrivateMethod(DragMethod, typeof(Vector3))
            && PrivateField(AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "isDragging"), typeof(bool));

        internal static GameItem EnterPreview(GameItem source)
        {
            var previous = draggedSource;
            draggedSource = source;
            return previous;
        }

        internal static bool AskingPreview(GameItem source, GameItem target) => askingPreview
            && ReferenceEquals(previewSource, source) && ReferenceEquals(previewTarget, target);

        internal static bool PreviewAllows(GameItem source, GameItem target)
        {
            if (draggedSource == null || !ReferenceEquals(draggedSource, source) || askingPreview
                || !Enabled() || target == null || source.parentInventory == null)
                return false;
            if (ReferenceEquals(previewSource, source) && ReferenceEquals(previewTarget, target))
                return previewUse;
            previewSource = source;
            previewTarget = target;
            previewUse = false;
            askingPreview = true;
            try
            {
                long before = FaultCount();
                previewUse = preview(source, target) && before == FaultCount();
            }
            catch (Exception)
            {
                // Leave any foreign query error to the game's own targeting branch.
            }
            finally { askingPreview = false; }
            return previewUse;
        }

        internal static void ClearPreview()
        {
            previewSource = previewTarget = null;
            previewUse = false;
        }

        internal static void LeavePreview(GameItem previous, GameItem target)
        {
            draggedSource = previous;
            if (!ReferenceEquals(previewTarget, target))
                ClearPreview();
        }
    }

    [HarmonyPatch]
    internal static class UpgradePreviewDragPatch
    {
        private static MethodBase TargetMethod() => DropEnding.DragMethod;
        private static bool Prepare() => DropEnding.PreviewReady;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(bool ___isDragging, GameItemElement ___currentItem,
            out (bool Entered, GameItem Previous) __state) =>
            __state = (true, DropEnding.EnterPreview(___isDragging ? ___currentItem : null));

        private static void Finalizer(GameItem ___lastItem, Exception __exception,
            (bool Entered, GameItem Previous) __state)
        {
            if (__state.Entered)
                DropEnding.LeavePreview(__state.Previous, __exception == null ? ___lastItem : null);
        }
    }

    internal static partial class DropEnding
    {
        private static readonly Func<GameItem, GameItem, bool> clickPair = ClickPair();
        internal static bool ClickReady => clickPair != null && UpgradeReady;

        static partial void ConfigureUpgradeClick(ref Func<GameItem, GameItem, bool> pair);

        private static Func<GameItem, GameItem, bool> ClickPair()
        {
            Func<GameItem, GameItem, bool> pair = null;
            ConfigureUpgradeClick(ref pair);
            return pair;
        }

        internal static void CaptureUpgradeClick(GameItem source, GameItem target)
        {
            var drop = Active;
            if (drop == null)
                return;
            try
            {
                if (clickPair(source, target))
                    CaptureClick(source, target);
            }
            catch (Exception error) { CaptureFault(drop, error); }
        }
    }

    [HarmonyPatch]
    internal static class UpgradeClickPatch
    {
        private static readonly MethodInfo press = AccessTools.DeclaredMethod(typeof(ItemSelectHandler),
            "OnEventPress", new[] { typeof(ISet<KeyCode>) });
        private static readonly MethodInfo behaviourTarget = AccessTools.DeclaredMethod(typeof(ItemBehaviourManager),
            nameof(ItemBehaviourManager.Target), new[] { typeof(GameItem), typeof(GameItem) });
        private static readonly MethodInfo target = AccessTools.DeclaredMethod(typeof(GameItem),
            nameof(GameItem.Target), new[] { typeof(GameItem) });
        private static bool wired;

        private static MethodBase TargetMethod() => press;
        private static bool Prepare() => DropEnding.ClickReady && DropEnding.Prepare(ClickFits,
            "ItemSelectHandler.OnEventPress");

        private static bool ClickFits() => MemberShape.Method(press, typeof(void), false) && press.IsFamily
            && press.IsVirtual && MemberShape.Method(behaviourTarget, typeof(void), false, true,
                typeof(GameItem), typeof(GameItem));

        [HarmonyPriority(Priority.First)]
        private static void Prefix(out DropEnding.Drop __state) => __state = wired ? DropEnding.Open() : null;

        private static void Finalizer(DropEnding.Drop __state) => DropEnding.End(__state);

        private static void Finish()
        {
            var drop = DropEnding.Active;
            try { DropEnding.RepeatUpgrades(true); }
            finally
            {
                // Cursor and highlight refresh must see ordinary target queries again.
                if (drop != null)
                    drop.Attempts = null;
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            wired = false;
            var code = new List<CodeInstruction>(instructions);
            int open = code.FindIndex(i => i.Calls(behaviourTarget));
            int finish = code.FindIndex(i => i.Calls(target));
            if (!DropEnding.Prepare(() => open >= 0 && finish > open && finish + 1 < code.Count
                && open == code.FindLastIndex(i => i.Calls(behaviourTarget))
                && finish == code.FindLastIndex(i => i.Calls(target)) && code[open].blocks.Count == 0,
                "ItemSelectHandler.OnEventPress use calls"))
                return code;

            // Keep both original calls. Save the operands only to capture the offer before behaviours run.
            var source = generator.DeclareLocal(typeof(GameItem));
            var clicked = generator.DeclareLocal(typeof(GameItem));
            var saveClicked = new CodeInstruction(OpCodes.Stloc, clicked).MoveLabelsFrom(code[open]);
            var close = new CodeInstruction(OpCodes.Call,
                AccessTools.DeclaredMethod(typeof(UpgradeClickPatch), nameof(Finish))).MoveLabelsFrom(code[finish + 1]);
            code.Insert(finish + 1, close);
            code.InsertRange(open, new[]
            {
                saveClicked, new CodeInstruction(OpCodes.Stloc, source),
                new CodeInstruction(OpCodes.Ldloc, source), new CodeInstruction(OpCodes.Ldloc, clicked),
                new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(DropEnding),
                    nameof(DropEnding.CaptureUpgradeClick))),
                new CodeInstruction(OpCodes.Ldloc, source), new CodeInstruction(OpCodes.Ldloc, clicked)
            });
            wired = true;
            return code;
        }
    }
}

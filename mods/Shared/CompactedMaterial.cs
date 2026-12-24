using System;
using System.Threading;

namespace LocalMods
{
    // Compiled into three assemblies. The named thread slot is shared by those copies,
    // so only the outer owner repeats, including when Stacking replaces the source.
    internal static partial class CompactedMaterial
    {
        // Target payment totals are documented in the Machine Upgrades README.
        // Leave room for growth, but stop if broken progress never reaches a target's cap.
        internal const int MaximumUses = 4096;
        // Eight consecutive unconsumed units are enough to stop an accepted no-op,
        // while allowing the game's one-in-five Tinkerer chance.
        private const int MaximumUnchangedUses = 8;
        private static readonly LocalDataStoreSlot active =
            Thread.GetNamedDataSlot("rnk.upgrades.compacted-material.drop");
        internal static Func<GameItem, bool> Gone = item => item == null || item.unitCount < 1
            || item is GameItemElement element && element.IsDestroyed();
        internal static Func<GameItem, bool> TargetGone = item => item == null || item.unitCount < 1
            || item is GameItemElement element && element.IsDestroyed();
        internal static Func<long> FaultCount = () => Storage.Faults;
        internal static Func<GameItem, GameItem, int> Stage = (source, target) => 0;
        internal static Func<bool> NativeRepeat = () => false;
        private static Func<GameItem, GameItem, bool> ready;
        private static Func<bool> repeat;
        private static Func<GameItem, int> count;
        private static Action<GameItem, GameItem> use;
        private static Func<GameItem, GameItem, bool> canUse;
        private static Func<GameItem, MaterialCompactorHelper.Kind> gameKind;
        private static Func<MaterialCompactorHelper.Kind, bool> nativeUse;
        private static Func<GameItem, int[]> progress;
        [ThreadStatic] private static bool askingOther;

        // A target question must see the game and foreign handlers without counting
        // this mod's compacted-material admission as a competing handler.
        internal static bool OtherAllows(GameItem source, GameItem target, Func<GameItem, GameItem, bool> question)
        {
            bool previous = askingOther;
            askingOther = true;
            try
            { return question(source, target); }
            finally { askingOther = previous; }
        }

        // The Furnace also needs progress inside a block; a refused shape keeps the
        // existing item and stack counts, without calling an unchecked game method.
        internal static int ContainedUnits(GameItem item) => installed && Kind(item) != null ? count(item) : 0;

        internal static bool CanTarget(GameItem source, GameItem target)
        {
            if (!installed || source == null || target == null || source == target || Kind(source) == null)
                return false;
            try
            {
                int units = count(source);
                return units > 0 && units <= 20 && !Gone(source) && !TargetGone(target) && ready(source, target);
            }
            catch (Exception error)
            {
                Storage.Fault("checking compacted material target", error);
                return false;
            }
        }

        // Every pack has a merge callback. Only the game's usable kinds also
        // have a source callback that unwraps a unit for the target.
        internal static bool NeedsTargetUse(GameItem source, GameItem target)
        {
            if (!CanTarget(source, target))
                return false;
            var callback = source.onThisTargetItemFunc;
            if (callback == null)
                return true;
            if (callback.GetInvocationList().Length != 1)
                return false;
            // CreateCompacted declares the merge callback on its compiler-generated nested type.
            Type owner = callback.Method.DeclaringType;
            if (owner?.DeclaringType != compactorType || owner?.Name != "<>c")
                return false;
            try
            {
                var kind = gameKind(source);
                if (kind != null)
                    return !nativeUse(kind);
                Storage.Fault("identifying a compacted material kind",
                    new InvalidOperationException("The game's kind lookup returned null."));
                return false;
            }
            catch (Exception error)
            {
                Storage.Fault("checking how a compacted material targets an item", error);
                return false;
            }
        }

        // Outside patch guards: exceptions from the game or another mod must propagate.
        internal static void UseOn(GameItem source, GameItem target) => use(source, target);

        internal static string Kind(GameItem source) => source?.identifier switch
        {
            "compacted_scrap_metal" => "scrap_metal",
            "common_electronic_tray" => "common_electronic",
            "wire_spool" => "wire",
            "compacted_junk" => "junk",
            "screw_box" => "nuts_metal",
            "filament_spool" => "printer_plastic",
            _ => null
        };

        internal sealed class Drop
        {
            internal int Before, Stage, UnchangedUses;
            internal long Faults;
            internal GameItem Target;
            internal bool Repeat, Native;
            internal int[] Progress;
        }

        // Backpacks' outer drag frame must leave the compactor's temporary loose
        // unit to the regular target patch, also with stack_steps off or one unit left.
        internal static bool UsingOn(GameItem target)
        {
            try
            { return target != null && ReferenceEquals(Thread.GetData(active), target); }
            catch (Exception error)
            {
                Storage.Fault("checking compacted upgrade scope", error);
                return false;
            }
        }

        private static void CanUsePostfix(GameItem __0, GameItem __1, ref bool __result)
        {
            try
            {
                if (installed && !askingOther && !__result && __1 != null && __0 != __1
                    && Kind(__0) != null && ready(__0, __1))
                    __result = true;
            }
            catch (Exception error) { Storage.Fault("allowing compacted upgrade material", error); }
        }

        private static void UsePrefix(GameItem __0, GameItem __1, out Drop __state) =>
            __state = Begin(__0, __1, false);

        // These prefixes run after the recipe prefix of every mod that has one, before Stacking
        // separates the source. A recipe keeps ownership even when stack_steps is off.
        private static class NativeUse
        {
            private static void Prefix(GameItem __0, GameItem __1, out Drop __state) =>
                __state = Begin(__0, __1, true);
            private static void Postfix(GameItem __0, GameItem __1, Drop __state, bool __runOriginal)
            {
                if (__runOriginal)
                    UsePostfix(__0, __1, __state);
            }
            private static void Finalizer(Drop __state) => UseFinalizer(__state);
        }

        private static Drop Begin(GameItem source, GameItem target, bool native)
        {
            if (!MayBegin(source, target, native))
                return null;
            try
            {
                int units = count(source);
                if (units < 1 || units > 20)
                    return null;
                var drop = new Drop
                {
                    Before = units,
                    Faults = FaultCount(),
                    Stage = native ? 0 : Stage(source, target),
                    Progress = native ? null : progress?.Invoke(target),
                    Target = target,
                    Repeat = native || repeat(),
                    Native = native
                };
                Thread.SetData(active, target);
                return drop;
            }
            catch (Exception error) { Storage.Fault("starting compacted upgrade drop", error); }
            return null;
        }

        private static bool MayBegin(GameItem source, GameItem target, bool native)
        {
            try
            {
                return installed && Thread.GetData(active) == null && Kind(source) != null && target != null
                    && (native ? NativeRepeat() : ready(source, target));
            }
            catch (Exception error)
            {
                Storage.Fault("starting compacted upgrade drop", error);
                return false;
            }
        }

        private static bool Next(GameItem source, GameItem target, Drop drop, ref int before, bool used = true)
        {
            if (!Continuing(source, target, drop))
                return false;
            // GetCount belongs to the game, just like CanUseUnitOn and UseUnitOn.
            int after = count(source);
            try
            {
                // Tinkerer can raise progress without spending the unit. Any other
                // count change is not a payment we can recognise.
                if (after < 1 || (after != before && after != before - 1)
                    || !drop.Native && !ready(source, target))
                    return false;
                if (drop.Native && used)
                {
                    drop.UnchangedUses = after == before ? drop.UnchangedUses + 1 : 0;
                    if (drop.UnchangedUses >= MaximumUnchangedUses)
                        return false;
                }
                before = after;
                return true;
            }
            catch (Exception error)
            {
                Storage.Fault("checking compacted upgrade progress", error);
                return false;
            }
        }

        private static bool Continuing(GameItem source, GameItem target, Drop drop)
        {
            try
            {
                return installed && FaultCount() == drop.Faults && !Gone(source) && !TargetGone(target)
                    && (drop.Native ? NativeRepeat()
                        : repeat() && Stage(source, target) == drop.Stage && Advanced(target, drop));
            }
            catch (Exception error)
            {
                Storage.Fault("checking compacted upgrade progress", error);
                return false;
            }
        }

        private static bool Advanced(GameItem target, Drop drop)
        {
            if (drop.Progress == null)
                return false;
            int[] after = progress(target);
            if (after == null || after.Length != drop.Progress.Length)
                return false;
            bool raised = false;
            for (int i = 0; i < after.Length; i++)
                raised |= after[i] > drop.Progress[i];
            drop.Progress = after;
            return raised;
        }

        private static void UsePostfix(GameItem __0, GameItem __1, Drop __state)
        {
            if (__state == null || !__state.Repeat)
                return;
            int before = __state.Before;
            for (int i = 1; i < MaximumUses && Next(__0, __1, __state, ref before); i++)
            {
                // Native acceptance belongs to the game. Query outside our guard,
                // then check again for a fault or disappearance during that query.
                // That second check must not count another unchanged use.
                if (__state.Native && (!canUse(__0, __1) || !Next(__0, __1, __state, ref before, false)))
                    break;
                // Outside our guards: game and foreign patch exceptions retain their identity.
                use(__0, __1);
            }
        }

        private static void UseFinalizer(Drop __state)
        {
            try
            {
                if (__state != null && ReferenceEquals(Thread.GetData(active), __state.Target))
                    Thread.SetData(active, null);
            }
            catch (Exception error) { Storage.Fault("ending compacted upgrade drop", error); }
        }
    }
}

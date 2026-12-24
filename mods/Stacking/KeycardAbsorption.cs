using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Disposable Keycards are ACCESS_CARD items. Their target routine calls TryAbsorb synchronously.
    // On success the helper adds one access and destroys the disposable item whatever its count.
    internal static class KeycardAbsorption
    {
        private const string HackedCard = "hacked_blank_keycard";
        private static AccessTools.FieldRef<Dictionary<string, string>> readLockIds;
        private static Action<GameItem, string, int> addCharges;
        [ThreadStatic] private static Absorption current;

        private sealed class Absorption
        {
            internal Absorption Outer;
            internal GameItem Item;
            internal int Count, Take;
            internal bool KeptRemainder;
        }

        internal static void TryInstall()
        {
            readLockIds = null;
            try
            {
                Install(AccessTools.DeclaredMethod(typeof(HackedKeycardHelper), "TryAbsorb",
                        new[] { typeof(GameItem), typeof(GameItem), typeof(string) }),
                    AccessTools.DeclaredMethod(typeof(HackedKeycardHelper), "AddCharges",
                        new[] { typeof(GameItem), typeof(string), typeof(int) }),
                    typeof(HackedKeycardHelper).GetField("KeycardLockIds", BindingFlags.Public | BindingFlags.Static
                        | BindingFlags.DeclaredOnly));
            }
            catch (Exception error) { Bridge.Fault("looking up keycard absorption", error); }
        }

        internal static void Install(MethodInfo absorb, MethodInfo add, FieldInfo ids)
        {
            Harmony harmony = null;
            MethodInfo prefix = null, postfix = null, finalizer = null;
            try
            {
                if (!GameShape.Ready || !PatchSupport.MethodFits(absorb, typeof(bool), true, true,
                        typeof(GameItem), typeof(GameItem), typeof(string))
                    || !PatchSupport.MethodFits(add, typeof(void), true, true,
                        typeof(GameItem), typeof(string), typeof(int))
                    || !MemberShape.Field(ids, typeof(Dictionary<string, string>), true)
                    || !MemberShape.Property(typeof(GameItem).GetProperty("unitCount"), typeof(int),
                        isStatic: false, publicGetter: true, noIndex: true))
                {
                    Bridge.Report("keycard absorption shape", "The game's keycard absorption is laid out differently. "
                        + "Use Disposable Keycards one at a time.");
                    return;
                }

                var read = CachedFieldReader.Static<Dictionary<string, string>>(ids);
                var credit = (Action<GameItem, string, int>)add.CreateDelegate(typeof(Action<GameItem, string, int>));
                harmony = new Harmony(Bridge.HarmonyId);
                prefix = AccessTools.DeclaredMethod(typeof(KeycardAbsorption), nameof(Prefix));
                postfix = AccessTools.DeclaredMethod(typeof(KeycardAbsorption), nameof(Postfix));
                finalizer = AccessTools.DeclaredMethod(typeof(KeycardAbsorption), nameof(Finalizer));
                harmony.Patch(absorb, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix),
                    finalizer: new HarmonyMethod(finalizer));
                readLockIds = read;
                addCharges = credit;
            }
            catch (Exception error)
            {
                PatchSupport.Remove(harmony, absorb, prefix, "removing the keycard absorption prefix", Bridge.Fault);
                PatchSupport.Remove(harmony, absorb, postfix, "removing the keycard absorption postfix", Bridge.Fault);
                PatchSupport.Remove(harmony, absorb, finalizer,
                    "removing the keycard absorption finalizer", Bridge.Fault);
                Bridge.Fault("connecting keycard absorption", error);
            }
        }

        private static bool Listed(GameItem item) => item?.identifier != null && readLockIds != null
            && readLockIds().ContainsKey(item.identifier);

        // Leave the disposable stack intact for TryAbsorb. Other target uses still expose one unit.
        internal static GameItem Disposable(GameItem source, GameItem target)
        {
            try
            {
                if (target?.identifier == HackedCard && Listed(source))
                    return source;
                if (source?.identifier == HackedCard && Listed(target))
                    return target;
            }
            catch (Exception error) { Bridge.Fault("identifying a disposable keycard target use", error); }
            return null;
        }

        private static void Prefix(GameItem __0, out Absorption __state)
        {
            __state = null;
            try
            {
                // In Economy mode we need the guard to stop its snapshot from returning credited cards.
                if (!Runtime.Own && (TargetFrames.Current?.Unknown == true || !NestedUseGuard.On()))
                    return;
                int count = __0?.unitCount ?? 0;
                if (count < 2 || OneUnit.InUse(__0) || !Listed(__0))
                    return;
                int held = WholeStack.Held(__0);
                int take = held == WholeStack.NotDragged ? count : Math.Max(1, Math.Min(held, count));
                __state = new Absorption { Outer = current, Item = __0, Count = count, Take = take };
                current = __state;
            }
            catch (Exception error) { Bridge.Fault("counting disposable keycards", error); }
        }

        internal static bool KeepRemainder(GameItem item)
        {
            Absorption use = current;
            if (use == null || !ReferenceEquals(item, use.Item) || use.Take >= use.Count)
                return false;
            if (use.KeptRemainder)
                return true;
            int remaining = item.unitCount - use.Take;
            if (remaining < 1)
                return false;
            item.unitCount = remaining;
            use.KeptRemainder = true;
            try
            { Runtime.Redraw(item); }
            catch (Exception error) { Bridge.Fault("redrawing the remaining Disposable Keycards", error); }
            return true;
        }

        private static void Postfix(GameItem __0, GameItem __1, string __2, Absorption __state, bool __result,
            bool __runOriginal)
        {
            if (!__runOriginal || !__result || __state == null)
                return;
            try
            {
                int remaining = __0 != null && !RestGuard.Gone(__0) ? Math.Max(0, __0.unitCount) : 0;
                int extra = __state.Count - 1 - remaining;
                if (extra <= 0)
                    return;
                addCharges(__1, __2, extra);
                TargetFrames.ForgetConsumedStack(__0);
            }
            // The game has already spent cards and stored its first access. A retry could spend them again.
            catch (Exception error) { Bridge.Fault("storing the rest of a keycard stack", error, details: true); }
        }

        private static void Finalizer(Absorption __state)
        {
            if (__state != null)
                current = __state.Outer;
        }
    }
}

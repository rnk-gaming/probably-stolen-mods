using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace ScavengingPool
{
    // The core gate and optional late-capture gate are cached for the assembly's lifetime.
    internal static partial class FindProtection
    {
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        internal static MethodInfo Search { get; private set; }
        internal static MethodInfo Loot { get; private set; }
        internal static MethodInfo LateLoot { get; private set; }
        internal static MethodInfo Depart { get; private set; }
        internal static MethodInfo Tick { get; private set; }
        private static bool? shape;
        private static bool? lateCaptureShape;

        private static bool FitsMethod(MethodInfo method, Type result, bool isStatic) =>
            MemberShape.Method(method, result, isStatic);

        internal static bool FitsField(FieldInfo field, Type value) =>
            MemberShape.Field(field, value, false) && field.IsPublic;

        internal static bool FitsProperty(PropertyInfo property, Type value, bool isStatic) =>
            MemberShape.Property(property, value, isStatic, publicGetter: true, noIndex: true);

        internal static bool FitsEvent(EventInfo hook, Type handler) =>
            MemberShape.Event(hook, handler) && hook.GetAddMethod()?.IsStatic == true
            && hook.GetRemoveMethod()?.IsStatic == true;

        // A missing game type can fault when Fits is compiled, before its own guard runs.
        internal static bool SafeFits()
        {
            try
            {
                return Fits();
            }
            catch (Exception)
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool FitsLateCaptureMethod(MethodInfo method) =>
            MemberShape.Method(method, typeof(void), true, true, typeof(List<GameItem>));

        internal static bool SafeLateCaptureFits()
        {
            try
            {
                return SafeFits() && LateCaptureFits();
            }
            catch (Exception error)
            {
                lateCaptureShape = false;
                Pool.Fault("checking late find capture shape", error);
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LateCaptureFits()
        {
            if (lateCaptureShape.HasValue)
                return lateCaptureShape.Value;
            LateLoot = AccessTools.Method(typeof(RunStats), "OnScavengedItems", new[] { typeof(List<GameItem>) });
            lateCaptureShape = FitsLateCaptureMethod(LateLoot);
            if (!lateCaptureShape.Value)
                Pool.Report("late find capture shape",
                    "the game's OnScavengedItems shape differs; only the earlier find capture is used.");
            return lateCaptureShape.Value;
        }

        internal static bool Fits()
        {
            if (shape.HasValue)
                return shape.Value;
            try
            {
                Search = AccessTools.Method(typeof(ScavHelper), "ScavengeDumpingGrounds", Type.EmptyTypes);
                Loot = AccessTools.Method(typeof(ScavHelper), "GetRandomScavengedItem",
                    new[] { typeof(GameItem).MakeByRefType() });
                Depart = AccessTools.Method(typeof(DumpingGroundLocation), "Leave", Type.EmptyTypes);
                Tick = AccessTools.Method(typeof(DumpingGroundLocation), "Tick", Type.EmptyTypes);
                MethodInfo found = AccessTools.Method(typeof(ScavHelper), "MarkBackpackFound",
                    new[] { typeof(GameItem) });
                MethodInfo can = AccessTools.Method(typeof(ScavHelper), "CanScavenge", Type.EmptyTypes);
                bool fits = FitsMethods(found, can) && FitsProperties() && FitsFields();
                // Check both hooks even after a member mismatch, as they share the feature gate.
                fits &= FitsEvent(typeof(ModHook).GetEvent("OnGameLoadedEarly", Any), typeof(Action));
                fits &= FitsEvent(typeof(ModHook).GetEvent("OnNewGameStarted", Any), typeof(Action<string>));
                if (fits)
                {
                    markFound = (Action<GameItem>)Delegate.CreateDelegate(typeof(Action<GameItem>), found);
                    canSearch = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), can);
                }
                else
                    Pool.Report("find protection shape",
                        "the game's scavenge placement shape differs; find protection patches nothing.");
                shape = fits;
                return fits;
            }
            catch (Exception error)
            {
                shape = false;
                Pool.Fault("checking find protection shape", error);
                return false;
            }
        }

        private static bool FitsMethods(MethodInfo found, MethodInfo can) =>
            FitsMethod(Search, typeof(void), true)
            && FitsMethod(Loot, typeof(List<GameItem>), true) && Loot.GetParameters()[0].IsOut
            && FitsMethod(Depart, typeof(void), false)
            && FitsMethod(Tick, typeof(void), false)
            && FitsMethod(AccessTools.Method(typeof(ScavHelper), "ResetScavenging", Type.EmptyTypes),
                typeof(void), true)
            && FitsMethod(can, typeof(bool), true)
            && FitsMethod(AccessTools.Method(typeof(GameItemElement), "IsDestroyed", Type.EmptyTypes),
                typeof(bool), false)
            && FitsMethod(found, typeof(void), true)
            && FitsMethod(AccessTools.Method(typeof(GraphUtils), "TryAcceptAll",
                new[] { typeof(GraphNodeStorage), typeof(GameItem), typeof(int) }), typeof(int), true)
            && FitsMethod(AccessTools.Method(typeof(GraphUtils), "DestroyIfUnplaced",
                new[] { typeof(GameItem), typeof(string) }), typeof(bool), true)
            && FitsMethod(AccessTools.Method(typeof(StoreUIManager), "Notify",
                new[] { typeof(string), typeof(string) }), typeof(void), false);

        private static bool FitsProperties() =>
            FitsProperty(typeof(EmporiumEntry).GetProperty("Instance", Any), typeof(EmporiumEntry), true)
            && FitsProperty(typeof(PlayerStore).GetProperty("HasInstance", Any), typeof(bool), true)
            && FitsProperty(typeof(StoreUIManager).GetProperty("Instance", Any), typeof(StoreUIManager), true)
            && FitsProperty(typeof(GameItem).GetProperty("parentInventory", Any), typeof(GameInventory), false)
            && FitsProperty(typeof(GameItem).GetProperty("unitCount", Any), typeof(int), false)
            && FitsProperty(typeof(GameSlotInventory).GetProperty("childItem", Any), typeof(GameItem), false);

        private static bool FitsFields() =>
            FitsField(typeof(EmporiumEntry).GetField("afterhourInventory", Any), typeof(GameGridInventory))
            && FitsField(typeof(EmporiumEntry).GetField("afterhourPocketSlotInvBackpack", Any),
                typeof(GameSlotInventory))
            && FitsField(typeof(EmporiumEntry).GetField("afterhourPocketSlotInvLeft", Any), typeof(GameSlotInventory))
            && FitsField(typeof(EmporiumEntry).GetField("afterhourPocketSlotInvRight", Any), typeof(GameSlotInventory))
            && FitsField(typeof(PlayerStore).GetField("dumpingGroundSatchelFound", Any), typeof(bool))
            && FitsField(typeof(PlayerStore).GetField("dumpingGroundKidsBackpackFound", Any), typeof(bool));
    }
}

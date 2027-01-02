using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class ShippingBoxes
    {
        private const string BoxId = "se_ship_box_once";
        private const string Nestable = "NESTABLE_DEVICE_TAG";
        private static readonly Type[] PutInArguments = { typeof(GameItem), typeof(GameItem) };
        internal static Func<(Type Phone, MethodInfo Target)> FindShape = ReadShape;
        internal static Action<MethodInfo, HarmonyMethod, HarmonyMethod> Patch = (target, prefix, finalizer) =>
            new Harmony(Bridge.HarmonyId).Patch(target, prefix: prefix, finalizer: finalizer);
        internal static bool Active;
        private static bool installed, shapeSaid;
        private static int installFaultSaid, lendFaultSaid, returnFaultSaid;

        private readonly struct Loan
        {
            internal readonly TagState Tag, Stored, Effective;
            internal readonly Dictionary<string, TagState> EffectiveTags;

            internal Loan(TagState tag, TagState stored, TagState effective, Dictionary<string, TagState> effectiveTags)
            {
                Tag = tag;
                Stored = stored;
                Effective = effective;
                EffectiveTags = effectiveTags;
            }
        }

        // The game's scanner needs the literal external type and member in the same lookup.
        private static (Type Phone, MethodInfo Target) ReadShape()
        {
            Type phone = AccessTools.TypeByName("StationEconomy.Phone");
            if (phone?.Assembly.GetName().Name != "StationEconomy")
                return default;
            return (phone, AccessTools.DeclaredMethod(phone, "PutIn", PutInArguments));
        }

        private static bool Fits(Type phone, MethodInfo target) => FarmStoryGoods.IsStaticClass(phone)
            && target?.IsPrivate == true && target.DeclaringType == phone && target.Name == "PutIn"
            && !target.IsGenericMethod && MemberShape.Method(target, typeof(bool), true, false, PutInArguments);

        internal static void TryInstall()
        {
            if (!Active || installed || installFaultSaid != 0)
                return;

            MethodInfo target = null;
            HarmonyMethod prefix = null;
            HarmonyMethod finalizer = null;
            try
            {
                var shape = FindShape();
                if (shape.Phone == null)
                    return;
                target = shape.Target;
                if (!Fits(shape.Phone, target))
                {
                    RejectShape();
                    return;
                }
                prefix = new HarmonyMethod(typeof(ShippingBoxes), nameof(Prefix));
                finalizer = new HarmonyMethod(typeof(ShippingBoxes), nameof(Finalizer));
                Patch(target, prefix, finalizer);
                installed = true;
                Bridge.Log("[Station Economy Compat] single-use shipping crates take ordered machines and containers, "
                    + "apart from Station Economy's own boxes.");
            }
            catch (AmbiguousMatchException) when (prefix == null)
            {
                Bridge.Guard("reporting the shipping box shape", RejectShape);
            }
            catch (Exception error)
            {
                installed = false;
                if (prefix?.method != null)
                    Bridge.Guard("removing the shipping box prefix", () => Bridge.RemovePatch(target, prefix.method));
                if (finalizer?.method != null)
                    Bridge.Guard("removing the shipping box finalizer",
                        () => Bridge.RemovePatch(target, finalizer.method));
                Bridge.ReportFaultOnce(ref installFaultSaid, "installing the shipping box patch", error);
            }
        }

        private static void RejectShape() => Bridge.SayShape(ref shapeSaid,
            "[Station Economy Compat] Station Economy's Phone.PutIn has changed shape. Shipping boxes are left alone.");

        internal static void Disable()
        {
            Active = false;
            installed = false;
        }

        private static void Prefix(GameItem __0, GameItem __1, out Loan __state)
        {
            __state = default;
            if (!Active || !installed || __0?.identifier != BoxId || __1 == null)
                return;

            try
            {
                if (__1.identifier is BoxId or "se_ship_box" or "se_machine_bay")
                    return;
                if (ContainerHelper.IsNestableDevice(__1))
                    return;
                bool isContainer = __1.IsTag("CONTAINER_TAG") || __1.IsTag("BACKPACK_TAG");
                if (!__1.IsGameItemType("MACHINE") && (!isContainer || ContainerHelper.IsNestingAllowed(__1, __0)))
                    return;

                // Ownership changes rebuild the effective tags from the stored state during PutIn.
                var stored = __1.state.dict;
                var effective = __1.modifiedState.dict;
                stored.TryGetValue(Nestable, out TagState oldStored);
                effective.TryGetValue(Nestable, out TagState oldEffective);
                var tag = (oldStored ?? oldEffective)?.Clone() ?? new TagState(Nestable);
                tag.Enable();
                stored[Nestable] = tag;
                __state = new Loan(tag, oldStored, oldEffective, effective);
                effective[Nestable] = tag;
            }
            catch (Exception error)
            {
                Finalizer(__1, __state);
                __state = default;
                Bridge.ReportFaultOnce(ref lendFaultSaid, "lending a shipping box tag", error);
            }
        }

        private static void Finalizer(GameItem __1, Loan __state)
        {
            if (__state.Tag == null)
                return;

            try
            {
                // Disable the lent tag wherever the same TagState instance is shared.
                __state.Tag.Disable();
                Restore(__1.state.dict, __state.Tag, __state.Stored);
                Restore(__state.EffectiveTags, __state.Tag, __state.Effective);
                var current = __1.modifiedState.dict;
                if (!ReferenceEquals(current, __state.EffectiveTags))
                    Restore(current, __state.Tag, __state.Stored);
            }
            catch (Exception error)
            {
                Bridge.ReportFaultOnce(ref returnFaultSaid, "removing the shipping box tag from " + __1.identifier,
                    error);
            }
        }

        private static void Restore(Dictionary<string, TagState> tags, TagState lent, TagState original)
        {
            if (!tags.TryGetValue(Nestable, out TagState current) || !ReferenceEquals(current, lent))
                return;
            if (original == null)
                tags.Remove(Nestable);
            else
                tags[Nestable] = original;
        }
    }
}

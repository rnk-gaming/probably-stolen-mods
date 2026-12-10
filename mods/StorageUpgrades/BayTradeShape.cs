using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class BayTrade
    {
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        private static readonly Lazy<bool> barterShape = new Lazy<bool>(BarterMetadataFits);
        private static MethodInfo acceptTarget;
        private static bool modern;

        internal static bool SelectMethods(MethodInfo tryAccept, MethodInfo canPay,
            MethodInfo oldAccept, MethodInfo oldCan, out MethodInfo accept, out MethodInfo can)
        {
            accept = tryAccept;
            can = canPay;
            if (accept != null || can != null)
                return Method(accept, typeof(bool), typeof(bool)) && Method(can, typeof(bool), typeof(bool));
            accept = oldAccept;
            can = oldCan;
            return Method(accept, typeof(void)) && Method(can, typeof(bool));
        }

        private static bool Method(MethodInfo method, Type result, params Type[] args)
            => MemberShape.Method(method, result, false, true, args);

        private static bool Member(FieldInfo field, PropertyInfo property, Type expected, bool isStatic = false)
        {
            if (field != null)
                return field.IsPublic && MemberShape.Field(field, expected, isStatic);
            return MemberShape.Property(property, expected, isStatic, publicGetter: true);
        }

        internal static bool Fits()
        {
            try
            { return BarterFits(); }
            catch (TypeLoadException) { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool BarterFits()
            => barterShape.Value;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool BarterMetadataFits()
        {
            FieldInfo exchange = typeof(PlayerStore).GetField("exchangeManager", PublicInstance);
            bool fits = SelectMethods(
                AccessTools.Method(typeof(ExchangeBarter), "TryAccept"),
                AccessTools.Method(typeof(ExchangeBarter), "CanPay"),
                AccessTools.Method(typeof(ExchangeBarter), "Accept", Type.EmptyTypes),
                AccessTools.Method(typeof(ExchangeBarter), "CanAccept", Type.EmptyTypes),
                out MethodInfo accept, out MethodInfo can)
                && Member(typeof(ExchangeBarter).GetField("identifier", PublicInstance), null, typeof(string))
                && Member(typeof(ExchangeBarter).GetField("onAccept", PublicInstance), null,
                    typeof(Action<List<GameItem>>))
                && Member(AccessTools.Field(typeof(EmporiumEntry), "Instance"),
                    AccessTools.Property(typeof(EmporiumEntry), "Instance"), typeof(EmporiumEntry), true)
                && Member(AccessTools.Field(typeof(EmporiumEntry), "trashcan"),
                    AccessTools.Property(typeof(EmporiumEntry), "trashcan"), typeof(GameItem))
                && Member(AccessTools.Field(typeof(PlayerStore), "Instance"),
                    AccessTools.Property(typeof(PlayerStore), "Instance"), typeof(PlayerStore), true)
                && Member(exchange, null, typeof(ExchangeManager))
                && Member(typeof(ExchangeManager).GetField("itemsBuffer", PublicInstance), null,
                    typeof(List<GameItem>));
            if (fits)
            {
                acceptTarget = accept;
                modern = accept.GetParameters().Length == 1;
                if (modern)
                    Hooks.CanPay = (Func<ExchangeBarter, bool, bool>)can.CreateDelegate(
                        typeof(Func<ExchangeBarter, bool, bool>));
            }
            return fits;
        }
    }
}

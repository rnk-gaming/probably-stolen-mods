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
            MethodInfo accept = AccessTools.Method(typeof(ExchangeBarter), "Accept", Type.EmptyTypes);
            bool fits = Method(accept, typeof(void))
                && Method(AccessTools.Method(typeof(ExchangeBarter), "CanAccept", Type.EmptyTypes), typeof(bool))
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
                acceptTarget = accept;
            return fits;
        }
    }
}

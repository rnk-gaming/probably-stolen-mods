using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Independent shape checks and installation for exchange and counter barters.
    internal static partial class BarterGuard
    {
        internal static Func<MemberInfo[]> FindExchange = ExchangeMembers;

        private static MemberInfo[] ExchangeMembers()
        {
            MethodInfo can = AccessTools.Method(typeof(ExchangeBarter), "CanPay");
            MethodInfo take = AccessTools.Method(typeof(ExchangeBarter), "TryAccept");
            bool modern = can != null || take != null;
            if (modern && !(Method(can, typeof(bool), true, typeof(bool))
                && Method(take, typeof(bool), true, typeof(bool))))
                return null;
            return new MemberInfo[]
            {
            modern ? can : AccessTools.Method(typeof(ExchangeBarter), "IsRequiredItemPresent", Type.EmptyTypes),
            modern ? take : AccessTools.Method(typeof(ExchangeBarter), "Accept", Type.EmptyTypes),
            AccessTools.Field(typeof(ExchangeBarter), "conditions"),
            AccessTools.Field(typeof(ExchangeBarter), "currentBarterCounter"),
            AccessTools.Field(typeof(ExchangeBarter), "onAccept"), ValidMethod(),
            AccessTools.Property(typeof(EmporiumEntry), "trashcan"), ChildrenMethod(), SplitMethod()
            };
        }
        internal static Func<MemberInfo[]> FindOffer = () => new MemberInfo[]
        {
            AccessTools.Method(typeof(BarterOffer), "IsConditionAcceptabled", Type.EmptyTypes),
            AccessTools.Method(typeof(BarterOffer), "OnBarterAccepted", Type.EmptyTypes),
            AccessTools.Field(typeof(BarterOffer), "conditions"),
            AccessTools.Field(typeof(BarterOffer), "isFreeReward"), ValidMethod(),
            AccessTools.Method(typeof(EmporiumEntry), "GetOwnedItemsBack", Type.EmptyTypes),
            AccessTools.Method(typeof(PlayerStore), "OnItemsSold", new[] { typeof(List<GameItem>) }), SplitMethod()
        };
        internal static Action<Harmony, MethodInfo, HarmonyMethod, HarmonyMethod, HarmonyMethod> Patch =
            (h, m, pre, post, final) => h.Patch(m, prefix: pre, postfix: post, finalizer: final);

        private static MethodInfo ValidMethod() =>
            AccessTools.Method(typeof(BarterCondition), "IsItemValid", new[] { typeof(GameItem) });
        private static MethodInfo SplitMethod() =>
            AccessTools.Method(typeof(GameItem), "GetSplitItem", new[] { typeof(int) });
        private static MethodInfo ChildrenMethod() => AccessTools.Method(typeof(GraphUtils), "FindAllChildrenType");
        private static bool Method(MemberInfo member, Type result, bool isPublic, params Type[] types) =>
            member is MethodInfo method && !method.IsGenericMethod && method.DeclaringType?.IsGenericType != true
            && PatchSupport.MethodFits(method, result, false, isPublic, types);
        private static bool Field(MemberInfo member, Type type) => member is FieldInfo f && f.IsPublic && !f.IsStatic
            && !f.IsInitOnly && !f.IsLiteral && f.FieldType == type;
        private static bool Trash(MemberInfo member) => member is PropertyInfo p && p.PropertyType == typeof(GameItem)
            && p.GetIndexParameters().Length == 0 && Method(p.GetGetMethod(), typeof(GameItem), true);

        private static bool Children(MemberInfo member)
        {
            if (!(member is MethodInfo m) || !m.IsPublic || !m.IsStatic
                || !m.IsGenericMethodDefinition || m.GetGenericArguments().Length != 1)
                return false;
            try
            {
                m = m.MakeGenericMethod(typeof(GameItem));
                ParameterInfo[] p = m.GetParameters();
                return m.ReturnType == typeof(List<GameItem>) && p.Length == 3
                    && p[0].ParameterType == typeof(GraphNodeStorage)
                    && p[1].ParameterType == typeof(Func<GameItem, bool>)
                    && p[2].ParameterType == typeof(Func<GameItem, bool>)
                    && p[1].IsOptional && p[2].IsOptional && p[1].DefaultValue == null && p[2].DefaultValue == null;
            }
            catch (Exception) { return false; }
        }

        internal static bool ExchangeFits(MemberInfo[] m) => m != null && m.Length == 9
            && ((Method(m[0], typeof(bool), true) && Method(m[1], typeof(void), true)) || ModernExchangeFits(m))
            && Field(m[2], typeof(List<BarterCondition>)) && Field(m[3], typeof(int))
            && Field(m[4], typeof(Action<List<GameItem>>)) && Method(m[5], typeof(bool), true, typeof(GameItem))
            && Trash(m[6]) && Children(m[7]) && Method(m[8], typeof(GameItem), true, typeof(int));
        private static bool ModernExchangeFits(MemberInfo[] m) =>
            Method(m[0], typeof(bool), true, typeof(bool)) && Method(m[1], typeof(bool), true, typeof(bool));
        internal static bool OfferFits(MemberInfo[] m) => m != null && m.Length == 8
            && Method(m[0], typeof(bool), true) && Method(m[1], typeof(void), true)
            && Field(m[2], typeof(List<BarterCondition>)) && Field(m[3], typeof(bool))
            && Method(m[4], typeof(bool), true, typeof(GameItem)) && Method(m[5], typeof(List<GameItem>), false)
            && Method(m[6], typeof(void), false, typeof(List<GameItem>))
            && Method(m[7], typeof(GameItem), true, typeof(int));

        internal static void TryInstall()
        {
            try
            {
                if (!Bridge.Active || (Runtime.Mode != StackMode.Own && Runtime.Mode != StackMode.Economy))
                    return;
                Install(true);
                Install(false);
            }
            catch (Exception error)
            {
                Reject(true, "start", "installation failed. " + error.GetType().Name, error);
            }
        }

        private static void Install(bool exchange)
        {
            var patches = new List<KeyValuePair<MethodInfo, MethodInfo>>();
            Harmony harmony = null;
            try
            {
                if (exchange ? ExchangeInstalled || exchangeFailed : OfferInstalled || offerFailed)
                    return;
                MemberInfo[] members = exchange ? FindExchange() : FindOffer();
                if (!(exchange ? ExchangeFits(members) : OfferFits(members)))
                    throw LocalMods.ReportNotes.Mismatch("Unexpected game shape.");
                harmony = new Harmony(Bridge.HarmonyId);
                if (exchange && ModernExchangeFits(members))
                {
                    InstallModern(harmony, members, patches);
                    ExchangeInstalled = true;
                    return;
                }
                MethodInfo can = exchange ? AccessTools.Method(typeof(BarterGuard), nameof(ExchangeCan))
                    : AccessTools.Method(typeof(BarterGuard), nameof(OfferCan));
                MethodInfo take = exchange ? AccessTools.Method(typeof(BarterGuard), nameof(ExchangeTake))
                    : AccessTools.Method(typeof(BarterGuard), nameof(OfferTake));
                MethodInfo canTarget = (MethodInfo)members[0], takeTarget = (MethodInfo)members[1];
                // A patch adapter can apply a patch and then throw; record it beforehand.
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(canTarget, can));
                Patch(harmony, canTarget, null, new HarmonyMethod(can), null);
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(takeTarget, take));
                Patch(harmony, takeTarget, new HarmonyMethod(take) { priority = Priority.Last }, null, null);
                if (exchange)
                    ExchangeInstalled = true;
                else
                    OfferInstalled = true;
            }
            catch (Exception error)
            {
                if (exchange)
                {
                    ExchangeInstalled = false;
                    exchangeFailed = true;
                }
                else
                {
                    OfferInstalled = false;
                    offerFailed = true;
                }
                foreach (var patch in patches)
                    try
                    {
                        harmony?.Unpatch(patch.Key, patch.Value);
                    }
                    catch (Exception) { }
                Reject(exchange, "install", "unit patches unavailable; this kind uses the stack-refusal setting. "
                    + error.GetType().Name, error);
            }
        }
    }
}

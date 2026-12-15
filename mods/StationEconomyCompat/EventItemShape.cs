using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal sealed class EventItemShape
    {
        internal Type Crises, Economy, Loot;
        internal MethodInfo Have, Take, Loose, Split;
        internal PropertyInfo Units, Parent, Instance, Front, Main, Back;
    }

    internal static partial class EventItemPatches
    {
        internal static EventItemShape ReadShape(Type crises)
        {
            Type economy = AccessTools.TypeByName("StationEconomy.Economy");
            Type loot = AccessTools.TypeByName("StationEconomy.LootRules");
            return new EventItemShape
            {
                Crises = crises,
                Economy = economy,
                Loot = loot,
                // Literal targets let the game's scanner identify the external calls.
                Have = AccessTools.Method("StationEconomy.Crises5:Have", new[] { typeof(Func<GameItem, bool>) }),
                Take = economy == null ? null : AccessTools.Method("StationEconomy.Crises5:Take", new[]
                {
                    economy, typeof(Func<GameItem, bool>), typeof(int), typeof(List<string>),
                    typeof(double).MakeByRefType()
                }),
                Loose = AccessTools.DeclaredMethod(loot, "Loose", new[] { typeof(GameItem) }),
                Split = AccessTools.DeclaredMethod(typeof(GameItem), "GetSplitItem", new[] { typeof(int) }),
                Units = AccessTools.Property(typeof(GameItem), "unitCount"),
                Parent = AccessTools.Property(typeof(GameItem), "parentInventory"),
                Instance = AccessTools.Property(typeof(EmporiumEntry), "Instance"),
                Front = AccessTools.Property(typeof(EmporiumEntry), "frontInvinvElement"),
                Main = AccessTools.Property(typeof(EmporiumEntry), "invElement"),
                Back = AccessTools.Property(typeof(EmporiumEntry), "backInvinvElement")
            };
        }

        private static bool Class(Type type) => type != null && type.IsClass && !type.ContainsGenericParameters;

        private static bool MethodFits(MethodInfo method, Type owner, string name, Type result,
            bool isStatic, bool publicly, params Type[] arguments) =>
            method != null && method.DeclaringType == owner && method.Name == name
            && (publicly ? method.IsPublic : method.IsAssembly) && !method.IsAbstract
            && !method.IsGenericMethod && MemberShape.Method(method, result, isStatic)
            && PatchShape.ParametersFit(method, arguments);

        private static bool PropertyFits(PropertyInfo property, Type owner, string name, Type result,
            bool isStatic = false) => property != null && property.Name == name
            && property.DeclaringType.IsAssignableFrom(owner)
            && MemberShape.Property(property, result, isStatic, publicGetter: true, noIndex: true)
            && !property.GetGetMethod().ContainsGenericParameters;

        internal static bool Fits(EventItemShape s) => s != null
            && Class(s.Crises) && Class(s.Economy) && Class(s.Loot)
            && MethodFits(s.Have, s.Crises, "Have", typeof(int), true, false, typeof(Func<GameItem, bool>))
            && MethodFits(s.Take, s.Crises, "Take", typeof(int), true, false, s.Economy,
                typeof(Func<GameItem, bool>), typeof(int), typeof(List<string>), typeof(double).MakeByRefType())
            && s.Take.GetParameters()[4].IsOut
            && MethodFits(s.Loose, s.Loot, "Loose", typeof(bool), true, true, typeof(GameItem))
            && MethodFits(s.Split, typeof(GameItem), "GetSplitItem", typeof(GameItem), false, true, typeof(int))
            && PropertyFits(s.Units, typeof(GameItem), "unitCount", typeof(int))
            && PropertyFits(s.Parent, typeof(GameItem), "parentInventory", typeof(GameInventory))
            && PropertyFits(s.Instance, typeof(EmporiumEntry), "Instance", typeof(EmporiumEntry), true)
            && PropertyFits(s.Front, typeof(EmporiumEntry), "frontInvinvElement", typeof(GameGridInventory))
            && PropertyFits(s.Main, typeof(EmporiumEntry), "invElement", typeof(GameGridInventory))
            && PropertyFits(s.Back, typeof(EmporiumEntry), "backInvinvElement", typeof(GameGridInventory));
    }
}

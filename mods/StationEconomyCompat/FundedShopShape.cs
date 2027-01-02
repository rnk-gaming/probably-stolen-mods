using System;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static partial class FundedShopFounding
    {
        internal sealed class Shape
        {
            internal Type Economy, Pitch, Firm, Defs;
            internal MethodInfo Found, Scale, FirmById;
            internal FieldInfo Sav, Alive, Job, N, FirmWorker, Owner, Need, Done, NextFirmId, Founder;
            internal PropertyInfo PopK, RegFee;
        }

        // Literal names also let the game's scanner identify the external members.
        internal static Shape ReadShape()
        {
            Type economy = AccessTools.TypeByName("StationEconomy.Economy");
            Type pitch = AccessTools.TypeByName("StationEconomy.Pitch");
            Type firm = AccessTools.TypeByName("StationEconomy.Firm");
            Type defs = AccessTools.TypeByName("StationEconomy.Defs");
            return new Shape
            {
                Economy = economy,
                Pitch = pitch,
                Firm = firm,
                Defs = defs,
                Found = economy == null || pitch == null ? null
                    : AccessTools.Method(economy, "PitFound", new[] { pitch, typeof(int), typeof(bool) }),
                Scale = AccessTools.Method(economy, "ToSim", new[] { typeof(double) }),
                FirmById = AccessTools.Method(economy, "FirmById", new[] { typeof(int) }),
                NextFirmId = AccessTools.Field(economy, "NextFirmId"),
                Founder = AccessTools.Field(firm, "Founder"),
                Sav = AccessTools.Field(economy, "Sav"),
                Alive = AccessTools.Field(economy, "Alive"),
                Job = AccessTools.Field(economy, "Job"),
                N = AccessTools.Field(economy, "N"),
                FirmWorker = AccessTools.Field(defs, "J_FIRMW"),
                Owner = AccessTools.Field(pitch, "Owner"),
                Need = AccessTools.Field(pitch, "Need"),
                Done = AccessTools.Field(pitch, "Done"),
                PopK = AccessTools.Property(economy, "PopK"),
                RegFee = AccessTools.Property(economy, "RegFee")
            };
        }

        private static bool Class(Type type) => type != null && type.IsClass && !type.ContainsGenericParameters;

        private static bool FieldFits(FieldInfo field, Type owner, string name, Type type, bool isStatic = false) =>
            field != null && field.DeclaringType == owner && field.Name == name && field.IsPublic
            && field.IsStatic == isStatic && field.FieldType == type;

        private static bool MethodFits(MethodInfo method, Type owner, string name, Type result,
            bool isStatic, params Type[] args)
        {
            if (method == null || method.DeclaringType != owner || method.Name != name || !method.IsPublic
                || method.IsStatic != isStatic || method.IsAbstract || method.IsGenericMethod
                || method.ContainsGenericParameters || method.ReturnType != result)
                return false;
            return PatchShape.ParametersFit(method, args);
        }

        private static bool DoublePropertyFits(PropertyInfo property, Type owner, string name) =>
            property != null && property.DeclaringType == owner && property.Name == name
            && property.PropertyType == typeof(double)
            && MethodFits(property.GetGetMethod(), owner, "get_" + name, typeof(double), false);

        internal static bool Fits(Shape s) => s != null && Class(s.Economy)
            && !(s.Economy.IsAbstract && s.Economy.IsSealed)
            && Class(s.Pitch) && Class(s.Firm) && Class(s.Defs)
            && MethodFits(s.Found, s.Economy, "PitFound", s.Firm, false, s.Pitch, typeof(int), typeof(bool))
            && MethodFits(s.Scale, s.Economy, "ToSim", typeof(double), false, typeof(double))
            && MethodFits(s.FirmById, s.Economy, "FirmById", s.Firm, false, typeof(int))
            && FieldFits(s.Sav, s.Economy, "Sav", typeof(float[]))
            && FieldFits(s.Alive, s.Economy, "Alive", typeof(bool[]))
            && FieldFits(s.Job, s.Economy, "Job", typeof(byte[])) && FieldFits(s.N, s.Economy, "N", typeof(int))
            && FieldFits(s.NextFirmId, s.Economy, "NextFirmId", typeof(int))
            && FieldFits(s.Founder, s.Firm, "Founder", typeof(int))
            && FieldFits(s.FirmWorker, s.Defs, "J_FIRMW", typeof(int), true)
            && FieldFits(s.Owner, s.Pitch, "Owner", typeof(int)) && FieldFits(s.Need, s.Pitch, "Need", typeof(double))
            && FieldFits(s.Done, s.Pitch, "Done", typeof(bool))
            && DoublePropertyFits(s.PopK, s.Economy, "PopK") && DoublePropertyFits(s.RegFee, s.Economy, "RegFee");
    }
}

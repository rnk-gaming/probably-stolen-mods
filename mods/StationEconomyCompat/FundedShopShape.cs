using System;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static partial class FundedShopFounding
    {
        internal sealed class Shape
        {
            internal Type Economy, Pitch, Firm, Defs, Phone;
            internal MethodInfo Found, Scale, Toast, FirmById;
            internal FieldInfo Sav, Alive, Job, N, FirmWorker, Owner, Need, Done, NextFirmId, Founder;
            internal PropertyInfo PopK;
        }

        // Literal names also let the game's scanner identify the external members.
        internal static Shape ReadShape()
        {
            Type economy = AccessTools.TypeByName("StationEconomy.Economy");
            Type pitch = AccessTools.TypeByName("StationEconomy.Pitch");
            Type firm = AccessTools.TypeByName("StationEconomy.Firm");
            Type defs = AccessTools.TypeByName("StationEconomy.Defs");
            Type phone = AccessTools.TypeByName("StationEconomy.PhoneUI");
            return new Shape
            {
                Economy = economy,
                Pitch = pitch,
                Firm = firm,
                Defs = defs,
                Phone = phone,
                Found = economy == null || pitch == null ? null
                    : AccessTools.Method(economy, "PitFound", new[] { pitch, typeof(int), typeof(bool) }),
                Scale = AccessTools.Method(economy, "ToSim", new[] { typeof(double) }),
                FirmById = AccessTools.Method(economy, "FirmById", new[] { typeof(int) }),
                Toast = AccessTools.Method(phone, "Toast", new[] { typeof(string), typeof(int), typeof(Action) }),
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
                PopK = AccessTools.Property(economy, "PopK")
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

        internal static bool Fits(Shape s) => s != null && Class(s.Economy)
            && !(s.Economy.IsAbstract && s.Economy.IsSealed)
            && Class(s.Pitch) && Class(s.Firm) && Class(s.Defs) && Class(s.Phone)
            && MethodFits(s.Found, s.Economy, "PitFound", s.Firm, false, s.Pitch, typeof(int), typeof(bool))
            && MethodFits(s.Scale, s.Economy, "ToSim", typeof(double), false, typeof(double))
            && MethodFits(s.FirmById, s.Economy, "FirmById", s.Firm, false, typeof(int))
            && MethodFits(s.Toast, s.Phone, "Toast", typeof(void), true, typeof(string), typeof(int), typeof(Action))
            && FieldFits(s.Sav, s.Economy, "Sav", typeof(float[]))
            && FieldFits(s.Alive, s.Economy, "Alive", typeof(bool[]))
            && FieldFits(s.Job, s.Economy, "Job", typeof(byte[])) && FieldFits(s.N, s.Economy, "N", typeof(int))
            && FieldFits(s.NextFirmId, s.Economy, "NextFirmId", typeof(int))
            && FieldFits(s.Founder, s.Firm, "Founder", typeof(int))
            && FieldFits(s.FirmWorker, s.Defs, "J_FIRMW", typeof(int), true)
            && FieldFits(s.Owner, s.Pitch, "Owner", typeof(int)) && FieldFits(s.Need, s.Pitch, "Need", typeof(double))
            && FieldFits(s.Done, s.Pitch, "Done", typeof(bool)) && s.PopK != null && s.PopK.DeclaringType == s.Economy
            && s.PopK.Name == "PopK" && s.PopK.PropertyType == typeof(double) && s.PopK.GetIndexParameters().Length == 0
            && MethodFits(s.PopK.GetGetMethod(), s.Economy, "get_PopK", typeof(double), false);
    }
}

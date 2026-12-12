using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static class BulkStackUse
    {
        internal static bool Active, shapeSaid;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.BulkMaterials == null || StationEconomyCompatMod.BulkMaterials.Value;
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.StackUse");
        internal static Func<FieldInfo> FindIds = () =>
            AccessTools.Field(AccessTools.TypeByName("StationEconomy.StackUse"), "BulkIds");
        private static readonly string[] OriginalIds =
        {
            "metal_ingot", "scrap_metal", "common_electronic", "rare_electronic", "hypertech_electronic"
        };
        private static readonly string[] Materials = { "wire", "printer_plastic", "nuts_metal" };
        private static readonly bool[] added = new bool[Materials.Length];
        private static HashSet<string> ids;

        private static bool Fits(Type type, FieldInfo field) =>
            type.IsClass && !type.ContainsGenericParameters
            && field != null && field.DeclaringType == type && field.IsPrivate && field.IsStatic && field.IsInitOnly
            && field.FieldType == typeof(HashSet<string>);

        private static void SayShape() => Bridge.SayShape(ref shapeSaid,
            "[Station Economy Compat] Station Economy's bulk stack use has changed shape; this part is left off.");

        internal static void TryInstall()
        {
            try
            {
                if (!Active || !On() || ids != null)
                    return;
                Type type = FindType();
                if (type == null)
                {
                    if (Bridge.FindPhone() != null)
                        Bridge.SayShape(ref shapeSaid,
                            "[Station Economy Compat] Station Economy's bulk stack use was not found; "
                            + "this part is left off.");
                    return; // Otherwise not loaded yet: another asset/game hook retries.
                }
                FieldInfo field = FindIds();
                if (!Fits(type, field) || !(field.GetValue(null) is HashSet<string> found))
                {
                    SayShape();
                    return;
                }
                // Extra ids can belong to a later Station Economy build. Keep their ownership.
                foreach (string id in OriginalIds)
                    if (!found.Contains(id))
                    {
                        SayShape();
                        return;
                    }
                ids = found;
                for (int i = 0; i < Materials.Length; i++)
                    added[i] = ids.Add(Materials[i]);
                Bridge.Log("[Station Economy Compat] a stack of Wire, 3D Printing Filament or Metal Screws "
                    + "fills a spool or box in one drop.");
            }
            catch (Exception error)
            {
                Restore();
                Bridge.Fault("adding bulk stack materials", error);
            }
        }

        internal static void SettingChanged(bool value)
        {
            if (value)
                TryInstall();
            else
                Restore();
        }

        private static void Restore()
        {
            if (ids == null)
                return;
            bool pending = false;
            for (int i = 0; i < Materials.Length; i++)
            {
                if (!added[i])
                    continue;
                try
                {
                    ids.Remove(Materials[i]);
                    added[i] = false;
                }
                catch (Exception error)
                {
                    pending = true;
                    Bridge.Fault("restoring bulk stack materials", error);
                }
            }
            if (!pending)
                ids = null;
        }

        internal static void Disable()
        {
            Active = false;
            Restore();
        }
    }
}

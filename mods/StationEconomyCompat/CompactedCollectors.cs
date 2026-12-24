using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class CompactedCollectors
    {
        internal static Func<string, GameItem> LooseItem = id => new LooseMaterial(id);
        internal static Func<(Type Collector, FieldInfo Accept, FieldInfo[] Fields)?> FindShape = ReadShape;
        private static bool shapeSaid;
        private static int probeFaultSaid;

        private static (Type Collector, FieldInfo Accept, FieldInfo[] Fields)? ReadShape()
        {
            if (Bridge.FindPhone() == null)
                return null;
            Type collect = AccessTools.TypeByName("StationEconomy.Collect");
            Type collector = AccessTools.TypeByName("StationEconomy.Collector");
            return (collector, collector == null ? null : AccessTools.DeclaredField(collector, "Accept"),
                collect?.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly));
        }

        internal static void TryInstall()
        {
            if (!CompactedGoods.Active)
                return;
            try
            {
                if (FindShape() is { } shape)
                    Install(shape.Collector, shape.Accept, shape.Fields);
            }
            catch (Exception error) { Bridge.Fault("installing compacted material collector rules", error); }
        }

        internal static void Install(Type collector, FieldInfo accept, FieldInfo[] fields)
        {
            FieldInfo scrap = fields == null ? null : Array.Find(fields, field => field.Name == "Scrap");
            if (collector == null || !collector.IsClass || !MemberShape.Field(scrap, collector, true)
                || !scrap.IsInitOnly || !MemberShape.Field(accept, typeof(Func<GameItem, bool>), false)
                || !accept.IsPublic || accept.IsInitOnly)
            {
                Bridge.SayShape(ref shapeSaid, "[Station Economy Compat] Station Economy's collector rules have "
                    + "changed shape. Their compacted material support is off.");
                return;
            }

            foreach (FieldInfo field in fields)
                if (field.FieldType == collector)
                    Wrap(accept, field);
        }

        private static void Wrap(FieldInfo accept, FieldInfo field)
        {
            try
            {
                object collector = field.GetValue(null);
                if (collector != null && accept.GetValue(collector) is Func<GameItem, bool> original
                    && !(original.Target is Rule))
                    accept.SetValue(collector, (Func<GameItem, bool>)new Rule(original).Accept);
            }
            catch (Exception error) { Bridge.Fault("wrapping collector " + field.Name, error); }
        }

        private sealed class Rule
        {
            private readonly Func<GameItem, bool> original;
            internal Rule(Func<GameItem, bool> original) => this.original = original;

            // A visit keeps the delegate it received, including when this mod is later disabled.
            internal bool Accept(GameItem item)
            {
                if (original(item))
                    return true;
                try
                {
                    if (CompactedGoods.Active && item?.identifier is string id
                        && CompactedMaterialKinds.LooseUnits.TryGetValue(id, out string unit))
                    {
                        GameItem loose = LooseItem(unit);
                        loose.state = item.state;
                        loose.modifiedState = item.modifiedState;
                        return original(loose);
                    }
                }
                catch (Exception error)
                {
                    Bridge.ReportFaultOnce(ref probeFaultSaid, "checking a collector's loose material", error);
                }
                return false;
            }
        }

        // An identifier query needs no inventory, rendered item or directory factory.
        internal sealed class LooseMaterial : GameItem
        {
            internal LooseMaterial(string id) : base(id) { }
            public override void Destroy() { }
            public override void Validate() { }
        }
    }
}

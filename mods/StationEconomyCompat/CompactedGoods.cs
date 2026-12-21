using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class CompactedGoods
    {
        private const string ShapeChanged = "Station Economy's compacted material classifier API has changed shape";
        internal static Func<Shape> FindShape = ReadShape;
        internal static bool Active;
        private static bool attempted, shapeSaid;
        private static int installFaultSaid, lookupFaultSaid;

        internal sealed class Shape
        {
            internal Type Extension, Market;
            internal MethodInfo Register, GoodOfId;
            internal FieldInfo Goods, Name;
        }

        // Literal type names tell the game's scanner which external API is used.
        private static Shape ReadShape()
        {
            Type extension = AccessTools.TypeByName("StationEconomy.ExtBridge");
            Type market = AccessTools.TypeByName("StationEconomy.Market");
            FieldInfo goods = market == null ? null : AccessTools.DeclaredField(market, "Goods");
            return new Shape
            {
                Extension = extension,
                Market = market,
                Register = extension == null ? null : AccessTools.DeclaredMethod(extension,
                    "RegisterClassifier", new[] { typeof(Func<GameItem, string>) }),
                GoodOfId = market == null ? null : AccessTools.DeclaredMethod(market,
                    "GoodOfId", new[] { typeof(string) }),
                Goods = goods,
                Name = AccessTools.Field(AccessTools.TypeByName("StationEconomy.Good"), "Name")
                    ?? AccessTools.Field(AccessTools.TypeByName("StationEconomy.Market+Good"), "Name")
            };
        }

        internal static void TryInstall()
        {
            if (!Active || attempted)
                return;
            try
            {
                if (Bridge.FindPhone() != null)
                    Install();
            }
            catch (Exception error)
            {
                ReportFault(ref installFaultSaid, "registering compacted materials with Station Economy", error);
            }
        }

        private static void Install()
        {
            Shape shape;
            try
            {
                shape = FindShape();
            }
            catch (AmbiguousMatchException error)
            {
                attempted = true;
                ReportFault(ref installFaultSaid, "reading the compacted material classifier shape", error);
                return;
            }
            if (!Fits(shape))
            {
                RejectShape();
                return;
            }

            var readIndex = (Func<string, int>)shape.GoodOfId.CreateDelegate(typeof(Func<string, int>));
            var lookup = new MarketLookup(readIndex, shape.Goods, shape.Name);
            var add = (Func<Func<GameItem, string>, bool>)shape.Register.CreateDelegate(
                typeof(Func<Func<GameItem, string>, bool>));
            attempted = true;
            if (add(item => Classify(item, lookup)))
                Bridge.Log("[Station Economy Compat] compacted materials registered with Station Economy.");
            else
                SayLeftOff("Station Economy refused the compacted material classifier");
        }

        private static bool Fits(Shape shape)
        {
            Type extension = shape.Extension;
            return extension != null && extension.IsVisible && extension.IsClass && extension.IsAbstract
                && extension.IsSealed && !extension.ContainsGenericParameters
                && MemberShape.DeclaredMethod(shape.Register, extension, "RegisterClassifier",
                    true, typeof(bool), typeof(Func<GameItem, string>))
                && MemberShape.DeclaredMethod(shape.GoodOfId, shape.Market, "GoodOfId",
                    true, typeof(int), typeof(string))
                && shape.Goods != null && shape.Goods.DeclaringType == shape.Market
                && shape.Goods.IsPublic && shape.Goods.IsStatic
                && shape.Goods.FieldType.IsArray && shape.Goods.FieldType.GetArrayRank() == 1
                && shape.Name?.IsPublic == true && MemberShape.Field(shape.Name, typeof(string), false)
                && shape.Name.DeclaringType.IsAssignableFrom(shape.Goods.FieldType.GetElementType());
        }

        private static void SayLeftOff(string reason) =>
            Bridge.SayShape(ref shapeSaid, "[Station Economy Compat] " + reason + "; this part is left off.");

        private static void RejectShape()
        {
            attempted = true;
            SayLeftOff(ShapeChanged);
        }

        private static void ReportFault(ref int reported, string where, Exception error)
        {
            if (Interlocked.Exchange(ref reported, 1) != 0)
                return;
            try
            {
                Bridge.Log("[Station Economy Compat] a fault in " + where + ". " + error.ToString());
            }
            catch (Exception)
            {
                // Reporting must not let a fault escape into Station Economy.
            }
        }

        private static string Classify(GameItem item, MarketLookup lookup)
        {
            // The extension keeps its delegate even while this mod is disabled.
            if (!Active || item == null)
                return null;
            try
            {
                if (item.identifier is string identifier
                    && CompactedMaterialKinds.LooseUnits.TryGetValue(identifier, out string unit))
                    return lookup.NameOf(unit);
            }
            catch (Exception error)
            {
                ReportFault(ref lookupFaultSaid, "classifying a compacted material", error);
            }
            return null;
        }

        private sealed class MarketLookup
        {
            private readonly Func<string, int> readIndex;
            private readonly FieldInfo goods, name;
            private string[] names;

            internal MarketLookup(Func<string, int> readIndex, FieldInfo goods, FieldInfo name)
            {
                this.readIndex = readIndex;
                this.goods = goods;
                this.name = name;
            }

            internal string NameOf(string unit)
            {
                // Station Economy can change the index for a unit during play.
                int index = readIndex(unit);
                string[] cached = Volatile.Read(ref names);
                if (index < 0 || (cached != null && index >= cached.Length))
                    return null;
                string known = cached == null ? null : Volatile.Read(ref cached[index]);
                return known ?? ReadName(index, cached);
            }

            private string ReadName(int index, string[] cached)
            {
                // Only a successful field read is kept, so an unavailable name can be tried again.
                if (!(goods.GetValue(null) is Array table) || index >= table.Length)
                    return null;
                object good = table.GetValue(table.GetLowerBound(0) + index);
                if (good == null || !(name.GetValue(good) is string result))
                    return null;
                if (cached == null)
                {
                    var empty = new string[table.Length];
                    cached = Interlocked.CompareExchange(ref names, empty, null) ?? empty;
                }
                Volatile.Write(ref cached[index], result);
                return result;
            }
        }
    }
}

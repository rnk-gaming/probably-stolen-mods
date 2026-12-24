using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal sealed class PriceMarket
    {
        internal static Func<bool> Running = () => ModHelper.IsModRunning("suoer.stationeconomy");
        internal static Func<Type> Resolve = () => AccessTools.TypeByName("StationEconomy.Market");
        internal static Func<MethodInfo> Method = ()
            => AccessTools.Method(AccessTools.TypeByName("StationEconomy.Market"), "ValueFactor", new[] {
            typeof(GameItem) });
        internal static Func<MethodInfo> CollectorMethod = () =>
            AccessTools.Method(AccessTools.TypeByName("StationEconomy.Clients"), "CurrentCollector", Type.EmptyTypes);
        internal static Func<GameItem, double> Bind(Type type, MethodInfo method)
        {
            if (type == null || !type.IsClass || !type.IsAbstract || !type.IsSealed || !(type.IsPublic
            || type.IsNestedPublic) || type.ContainsGenericParameters)
                throw new InvalidOperationException("Station Economy's Market type differs");
            if (method == null || method.Name != "ValueFactor" || method.DeclaringType != type || !method.IsPublic
                || !method.IsStatic || method.ReturnType != typeof(double) || method.ContainsGenericParameters
                || !method.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(GameItem) }))
                throw new InvalidOperationException("Station Economy's ValueFactor shape differs");
            return (Func<GameItem, double>)Delegate.CreateDelegate(typeof(Func<GameItem, double>), method);
        }

        private bool checkedRunning, bound, failed;
        private Func<GameItem, double> reader;
        private bool collectorChecked;
        private Func<object> collector;
        private sealed class Cached
        {
            internal float At, ValidAt = float.NegativeInfinity;
            internal (double Factor, bool HasCollector) Reading = (1, false);
            internal bool SampleFault;
        }

        private ConditionalWeakTable<GameItem, Cached> cache = new ConditionalWeakTable<GameItem, Cached>();
        internal bool Ready()
        {
            if (failed)
                return false;
            try
            {
                if (!checkedRunning)
                {
                    checkedRunning = true;
                    if (!Running())
                        return false;
                    Type type = Resolve();
                    reader = Bind(type, Method());
                    bound = true;
                }

                return bound;
            }
            catch (Exception error)
            {
                Fault(error);
                return false;
            }
        }

        private void Fault(Exception error)
        {
            failed = true;
            reader = null;
            ClearCache();
            SuiteMod.Fault("price market", error);
        }

        private bool HasCollector()
        {
            try
            {
                if (!collectorChecked)
                {
                    collectorChecked = true;
                    MethodInfo method = CollectorMethod();
                    Type result = method?.ReturnType;
                    if (result == null || result.IsValueType || !typeof(object).IsAssignableFrom(result)
                        || !MemberShape.Method(method, result, true, false))
                        throw new InvalidOperationException("Station Economy's CurrentCollector shape differs");
                    collector = (Func<object>)method.CreateDelegate(typeof(Func<object>));
                }

                return collector?.Invoke() != null;
            }
            catch (Exception error)
            {
                collector = null;
                SuiteMod.Fault("price collector", error);
                return false;
            }
        }

        private static bool Retained(Cached value, float now) => now >= value.ValidAt && now - value.ValidAt < 60f;
        internal float ValidUntil(GameItem item) => cache.TryGetValue(item, out Cached value) ? value.ValidAt + 60f
            : float.PositiveInfinity;
        private void ReadFactor(GameItem item, Cached value, float now)
        {
            double factor = reader(item);
            if (PriceRules.ValidFactor(factor))
            {
                value.Reading = (factor, HasCollector());
                value.ValidAt = now;
            }
        }

        // The item display uses 1 for unknown. An average must exclude unknown readings.
        internal double ReadSample(GameItem item, float now)
        {
            if (failed || item == null)
                return double.NaN;
            Cached value = null;
            try
            {
                if (!Ready())
                    return double.NaN;
                bool recent = cache.TryGetValue(item, out value) && now >= value.At && now - value.At < 1f;
                if (!recent)
                {
                    if (value == null || now < value.At)
                        value = new Cached();
                    // Remember failed attempts too, without latching the ordinary reader off.
                    value.At = now;
                    value.SampleFault = true;
                    cache.Remove(item);
                    cache.Add(item, value);
                    ReadFactor(item, value, now);
                    value.SampleFault = false;
                }

                return !value.SampleFault && Retained(value, now) ? value.Reading.Factor : double.NaN;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("price sign market", error);
                return double.NaN;
            }
        }

        internal (double Factor, bool HasCollector) Read(GameItem item, float now)
        {
            if (failed || item == null)
                return (1, false);
            try
            {
                if (!Ready())
                    return (1, false);
                bool recent = cache.TryGetValue(item, out Cached value) && now >= value.At && now - value.At < 1f;
                if (!recent)
                {
                    if (value == null || now < value.At)
                        value = new Cached();
                    ReadFactor(item, value, now);
                    value.At = now;
                    value.SampleFault = false;
                    cache.Remove(item);
                    cache.Add(item, value);
                }

                return Retained(value, now) ? value.Reading : (1, false);
            }
            catch (Exception error)
            {
                Fault(error);
                return (1, false);
            }
        }

        internal void ClearCache()
        {
            cache = new ConditionalWeakTable<GameItem, Cached>();
            // A load may be the first point at which the loader knows the optional mod.
            // A shape/read fault, however, keeps this adapter off for the session.
            if (!bound && !failed)
                checkedRunning = false;
        }
    }
}

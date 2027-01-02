using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal sealed class OptionalFaction
    {
        // name is the existing log scope; only nameKey supplies the player-facing name.
        private readonly string id, name, nameKey;
        private readonly float interval;
        private readonly Func<Func<double?>> bind;
        private bool bound, failed;
        private Func<double?> reader;
        private StandingView cached;
        private float nextRead = float.NegativeInfinity;
        internal OptionalFaction(string id, string name, string nameKey, float interval, Func<Func<double?>> bind)
        {
            this.id = id;
            this.name = name;
            this.nameKey = nameKey;
            this.interval = interval;
            this.bind = bind;
        }

        internal void ClearCache()
        {
            cached = null;
            nextRead = float.NegativeInfinity;
        }

        internal StandingView Read()
        {
            if (failed || !SuiteRuntime.HasRun())
                return null;
            string stage = " shape";
            try
            {
                if (!bound)
                {
                    reader = bind();
                    bound = true;
                }

                if (reader == null)
                    return null; // Not installed: no warning.
                stage = " read";
                float now = SuiteRuntime.Clock();
                if (interval > 0 && now < nextRead)
                    return cached;
                nextRead = now + interval;
                double? value = reader();
                if (value.HasValue && !LedgerRules.Finite(value.Value))
                    throw new InvalidOperationException("non-finite standing");
                cached = value.HasValue ? new StandingView
                {
                    Id = id,
                    Faction = TextTable.Get(nameKey),
                    Value = value.Value
                }

                : null;
                return cached;
            }
            catch (Exception error)
            {
                failed = true;
                cached = null;
                SuiteMod.Fault(name + " standing" + stage, error);
                return null;
            }
        }
    }

    internal static class OptionalStanding
    {
        internal static Func<PropertyInfo> ScavengerExact = ()
        => AccessTools.Property(AccessTools.TypeByName("DumpingGroundMap.Reputation"), "ExactPoints");
        internal static Func<PropertyInfo> ScavengerStore = ()
            => AccessTools.Property(AccessTools.TypeByName("DumpingGroundMap.Reputation"), "HasStore");
        internal static Func<MethodInfo> ForgeData = () => AccessTools.Method(typeof(ModHelper), "GetModData",
            new[] { typeof(string), typeof(string), typeof(string) });
        internal static Func<string, string, Type> Resolve = ResolveType;
        private static Type ResolveType(string assembly, string name)
        {
            Assembly loaded = SuiteMod.LoadedAssembly(assembly);
            if (loaded == null)
                return null;
            // Literal names also let the game's scanner see the bounded set of optional types.
            Type type = name switch
            {
                "DumpingGroundMap.Reputation" => loaded.GetType("DumpingGroundMap.Reputation", false),
                "DumpingGroundMap.PerkCatalog" => loaded.GetType("DumpingGroundMap.PerkCatalog", false),
                "DumpingGroundMap.PerkDefinition" => loaded.GetType("DumpingGroundMap.PerkDefinition", false),
                "ModuleForge.GameAdapter.ForgeCommissions"
                    => loaded.GetType("ModuleForge.GameAdapter.ForgeCommissions", false),
                "ModuleForge.GameAdapter.ForgeReputation"
                    => loaded.GetType("ModuleForge.GameAdapter.ForgeReputation", false),
                _ => null
            };
            if (type == null)
                throw new InvalidOperationException("the optional mod's type is missing");
            return type;
        }

        internal static OptionalFaction Scavengers = ScavengerReader(), Dsi = ForgeReader();
        private static Lazy<Func<int[], List<StandingStep>>> scavengerPerks = new(BindScavengerPerks);

        // The harness replaces the resolver, never loads a Workshop assembly.
        internal static void ResetForTests()
        {
            Scavengers = ScavengerReader();
            Dsi = ForgeReader();
            scavengerPerks = new(BindScavengerPerks);
        }

        private static void Require(bool condition)
        {
            if (!condition)
                throw new InvalidOperationException("the optional mod is laid out differently");
        }

        private static void StaticClass(Type type) => Require(type != null && type.IsClass && type.IsAbstract
            && type.IsSealed && !type.ContainsGenericParameters);
        private static MethodInfo Getter(Type type, PropertyInfo property, Type returns, bool isStatic = true)
        {
            MethodInfo get = property?.GetGetMethod(true);
            Require(MemberShape.Property(property, returns, noIndex: true) && property.DeclaringType == type
                && MemberShape.Method(get, returns, isStatic, requirePublic: false));
            return get;
        }

        private static FieldInfo ReadonlyField(Type type, FieldInfo field, Type value, bool isStatic)
        {
            Require(MemberShape.Field(field, value, isStatic) && field.DeclaringType == type
                && field.IsAssembly && field.IsInitOnly);
            return field;
        }

        internal static List<StandingStep> ScavengerPerks(int[] scores) => scavengerPerks.Value?.Invoke(scores);

        private static Func<int[], List<StandingStep>> BindScavengerPerks()
        {
            const string assembly = "DumpingGroundMap";
            Type catalogue = Resolve(assembly, "DumpingGroundMap.PerkCatalog");
            if (catalogue == null)
                return null;
            StaticClass(catalogue);
            Require(catalogue.FullName == "DumpingGroundMap.PerkCatalog" && catalogue.IsNotPublic);
            Type definition = Resolve(assembly, "DumpingGroundMap.PerkDefinition");
            Require(definition != null && definition.FullName == "DumpingGroundMap.PerkDefinition"
                && definition.Assembly == catalogue.Assembly && definition.IsNotPublic && definition.IsClass
                && definition.IsSealed && !definition.IsAbstract && !definition.ContainsGenericParameters);
            // The scanner requires literal lookup types. Check that each member belongs to the resolved assembly.
            FieldInfo all = ReadonlyField(catalogue,
                AccessTools.Field(AccessTools.TypeByName("DumpingGroundMap.PerkCatalog"), "All"),
                definition.MakeArrayType(), isStatic: true);
            FieldInfo threshold = ReadonlyField(definition,
                AccessTools.Field(AccessTools.TypeByName("DumpingGroundMap.PerkDefinition"), "Threshold"),
                typeof(int), isStatic: false);
            MethodInfo name = Getter(definition,
                AccessTools.Property(AccessTools.TypeByName("DumpingGroundMap.PerkDefinition"), "Name"),
                typeof(string), isStatic: false);
            MethodInfo description = Getter(definition,
                AccessTools.Property(AccessTools.TypeByName("DumpingGroundMap.PerkDefinition"), "Description"),
                typeof(string), isStatic: false);
            Require(name.IsAssembly && description.IsAssembly);
            return scores =>
            {
                var byThreshold = ((Array)all.GetValue(null)).Cast<object>()
                    .ToDictionary(perk => (int)threshold.GetValue(perk));
                return scores.Select(score =>
                {
                    object perk = byThreshold[score];
                    return new StandingStep
                    {
                        Threshold = score,
                        Name = StandingRules.Clean((string)name.Invoke(perk, null)),
                        Description = StandingRules.Clean((string)description.Invoke(perk, null))
                    };
                }).ToList();
            };
        }

        private static OptionalFaction ScavengerReader() => new OptionalFaction("mod:scavengers", "Scavengers",
            TextKeys.FactionScavengers, 0, () =>
        {
            Type type = Resolve("DumpingGroundMap", "DumpingGroundMap.Reputation");
            if (type == null)
                return null;
            StaticClass(type);
            Require(type.FullName == "DumpingGroundMap.Reputation");
            MethodInfo exact = Getter(type, ScavengerExact(), typeof(float));
            MethodInfo store = Getter(type, ScavengerStore(), typeof(bool));
            var readExact = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), exact);
            var hasStore = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), store);
            return () => hasStore() ? (double?)readExact() : null;
        });
        private static OptionalFaction ForgeReader() => new OptionalFaction("mod:dsi", "DSI", TextKeys.FactionDsi,
            3, () =>
        {
            Type type = Resolve("ModuleForge", "ModuleForge.GameAdapter.ForgeCommissions");
            if (type == null)
                return null;
            StaticClass(type);
            Require(type.FullName == "ModuleForge.GameAdapter.ForgeCommissions");
            MethodInfo read = ForgeData();
            Require(PaperWindow.Method(read, typeof(string), true, typeof(string), typeof(string), typeof(string)));
            ParameterInfo fallback = read.GetParameters()[2];
            Require(fallback.IsOptional && fallback.DefaultValue == null);
            var readData = (Func<string, string, string, string>)Delegate.CreateDelegate(typeof(Func<string, string,
                string, string>), read);
            return () =>
            {
                string text = readData("local.moduleforge", "commissions.v1", null);
                return string.IsNullOrEmpty(text) ? (double?)null : CommissionText.Reputation(text);
            };
        });
    }
}

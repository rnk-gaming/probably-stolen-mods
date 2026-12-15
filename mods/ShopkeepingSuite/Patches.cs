using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
        BindingFlags.Static | BindingFlags.FlattenHierarchy;
        internal const BindingFlags DragFlags = BindingFlags.Instance | BindingFlags.NonPublic;
        internal const string Owner = "mod.rnk.shopkeeping-suite";
        internal static readonly List<string> Unavailable = new List<string>();
        internal static Func<Target, MethodInfo> Lookup = target => target.Method;
        internal static Func<string, MemberInfo, MemberInfo> HandsMember = (name, member) => member;
        internal static Func<FieldInfo> ReputationListField = () => typeof(PlayerStore).GetField("storeReputations",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Func<FieldInfo> ReputationIdField = () => typeof(StoreReputation).GetField("factionId",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Func<FieldInfo> InspectionPanel = () => typeof(InspectionUIManager).GetField("panel",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Func<FieldInfo> InspectionItem = ()
            => typeof(InspectionUIManager).GetField("currentInspectingItem",
            BindingFlags.Public | BindingFlags.Instance);
        internal static MethodInfo ServiceFind = typeof(StoreService).GetMethod("FindServiceByID",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        internal static FieldInfo ServiceDisplayName = typeof(StoreService).GetField("displayName",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Action<Target> Install = target => new Harmony(Owner).Patch(target.Method, prefix
            : target.Prefix ? new HarmonyMethod(target.Patch) : null, postfix: target.Prefix ? null
            : new HarmonyMethod(target.Patch));
        internal static void Unpatch() => new Harmony(Owner).UnpatchAll(Owner);
        private static Target M(string feature, string name, MethodInfo method, Type returns, bool isStatic,
            MethodInfo patch, params Type[] args) => new Target
            {
                Feature = feature,
                Name = name,
                Method = method,
                Returns = returns,
                Static = isStatic,
                Patch = patch,
                Arguments = args
            };
        internal static string Missing(Target target)
        {
            MethodInfo method = Lookup(target);
            if (method == null)
                return target.Name + " missing";
            if (target.SearchTraversal)
            {
                if (!method.IsPublic)
                    return target.Name + " visibility";
                if (target.Name == "GraphUtils.FindChildrenType")
                {
                    if (!method.IsGenericMethod || method.IsGenericMethodDefinition
                    || method.GetGenericArguments().Length != 1 || method.GetGenericArguments()[0] != typeof(GameItem))
                        return target.Name + " generic shape";
                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length != 3 || parameters[0].IsOptional || !parameters[1].IsOptional
                        || !parameters[2].IsOptional || parameters[1].DefaultValue != null
                        || parameters[2].DefaultValue != null)
                        return target.Name + " optional filters";
                }
            }

            if ((target.Feature == "certificate_first" || target.Feature == "price_data"
                || target.Feature == "counterfeit_check" || target.Feature == "appraisal_fill"
                || target.Feature == "reputation_feed" || target.Feature == "tooltip_transmitter"
                || target.Feature == "chip_data"
                || target.Feature == "standing_data"
                    || target.Feature == "service_names") && !method.IsPublic)
                return target.Name + " visibility";
            if (method.ContainsGenericParameters)
                return target.Name + " generic parameters";
            if (method.ReturnType != target.Returns)
                return target.Name + " return type";
            if (method.IsStatic != target.Static)
                return target.Name + " static/instance";
            if (!MemberShape.Parameters(method, target.Arguments))
                return target.Name + " parameters";
            return null;
        }

        internal static string MissingField(FieldInfo field, Type expected, bool isStatic) => field == null
            ? "field missing" : !MemberShape.Field(field, expected) ? "field type" : field.IsStatic != isStatic
            ? "field static/instance" : null;
        private static void Reject(string feature, string difference)
        {
            if (difference == null || Settings.Disabled.Contains(feature))
                return;
            Settings.Disabled.Add(feature);
            Unavailable.Add(feature + ": " + difference);
            try
            {
                SuiteMod.Log("[Shopkeeping Suite] " + feature + " unavailable: " + difference);
            }
            catch (Exception)
            {
            }

            string[] affected = FeatureDependencies.TryGetValue(feature, out var keys) ? keys : Array.Empty<string>();
            foreach (string key in affected)
                Settings.Disabled.Add(key);
        }

        private static void F(string feature, string name, FieldInfo field, Type expected, bool isStatic = false)
        {
            string missing = MissingField(field, expected, isStatic);
            if (missing != null)
                Reject(feature, name + " " + missing);
        }

        private static void P(string feature, string name, PropertyInfo property, Type expected, bool isStatic = false)
        {
            if (!MemberShape.Property(property, expected, isStatic))
                Reject(feature, name + " property type/getter/static");
        }

        private static void S(string feature, string name, FieldInfo field, PropertyInfo property, Type expected)
        {
            if (field != null)
                F(feature, name, field, expected, true);
            else
                P(feature, name, property, expected, true);
        }

        private static void CheckSearch(Target target, string difference)
        {
            if (difference == null)
                return;
            InspectionSearch.Available = false;
            if (target.Name == "GraphUtils.FindChildrenType")
                Reject("mark_wanted_inside", difference);
            // This optional extension must leave the old own-tags aid available.
            SuiteMod.Fault("inspection traversal unavailable; using the item's own tags only",
                new InvalidOperationException(difference));
        }

        internal static void Apply()
        {
            InspectionSearch.Available = true;
            InspectionSearch.Reset();
            WantedInside.Available = true;
            WantedInside.Reset();
            Settings.Disabled.Clear();
            Unavailable.Clear();
            VerifyFields();
            FillShapes.Enable();
            try
            {
                Marks.BindDrag();
            }
            catch (Exception error)
            {
                Reject("mark_same_kind", error.Message);
            }

            List<Target> targets = Targets();
            foreach (Target target in Helpers().Concat(targets))
            {
                try
                {
                    if (target.SearchTraversal)
                        CheckSearch(target, Missing(target));
                    else
                        Reject(target.Feature, Missing(target));
                }
                catch (Exception error)
                {
                    if (target.SearchTraversal)
                        CheckSearch(target, target.Name + ": " + error.Message);
                    else
                        Reject(target.Feature, target.Name + ": " + error.Message);
                }
            }

            try
            {
                SuiteWindow.BindServiceNames();
            }
            catch (Exception error)
            {
                Reject("service_names", error.Message);
            }

            foreach (Target target in targets)
            {
                if (Settings.Disabled.Contains(target.Feature))
                    continue;
                try
                {
                    Install(target);
                }
                catch (Exception error)
                {
                    Reject(target.Feature, target.Name + " patch failed: " + error.Message);
                }
            }
        }

        private static readonly Dictionary<string, string[]> FeatureDependencies = new Dictionary<string, string[]>
        {
            ["marks_data"] = new[]
            {
                "mark_same_kind",
                "mark_risk",
                "mark_inspection",
                "mark_wanted",
                "mark_wanted_inside",
                "mark_price"
            },
            ["price_data"] = new[]
            {
                "mark_price",
                "tooltip_price"
            },
            ["risk_data"] = new[]
            {
                "mark_risk",
                "tooltip_risk",
                "mark_inspection"
            },
            ["ownership_data"] = new[]
            {
                "mark_same_kind",
                "mark_risk",
                "mark_inspection",
                "mark_wanted",
                "mark_wanted_inside",
                "tooltip_wanted",
                "tooltip_risk",
                "tooltip_appraisal",
                "appraisal_fill",
                "wanted_data"
            },
            ["runtime"] = new[]
            {
                "marks_data",
                "mark_same_kind",
                "mark_risk",
                "mark_inspection",
                "mark_wanted",
                "mark_wanted_inside",
                "mark_price",
                "tooltip_price",
                "window",
                "reputation_feed",
                "tablet_feed"
            },
            ["location_data"] = new[]
            {
                "marks_data",
                "mark_same_kind",
                "mark_risk",
                "mark_inspection",
                "mark_wanted",
                "mark_wanted_inside",
                "mark_price",
                "tooltip_price",
                "tooltip_wanted",
                "tooltip_risk",
                "tooltip_appraisal",
                "appraisal_fill",
                "customer_data"
            },
            ["customer_data"] = new[]
            {
                "mark_wanted",
                "mark_wanted_inside",
                "tooltip_wanted",
                "mark_inspection",
                "tooltip_appraisal",
                "appraisal_fill"
            },
            ["wanted_data"] = new[]
            {
                "mark_wanted",
                "mark_wanted_inside",
                "tooltip_wanted"
            },
            ["shop_data"] = new[]
            {
                "mark_same_kind",
                "mark_wanted",
                "mark_wanted_inside",
                "mark_inspection",
                "mark_price",
                "wanted_data"
            },
            ["ledger_data"] = new[]
            {
                "ledger"
            }
        };
    }
}

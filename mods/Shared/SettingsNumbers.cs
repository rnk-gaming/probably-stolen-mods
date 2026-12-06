using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace LocalMods
{
    internal static class SettingsNumberRules
    {
        internal static bool Qualifies(Type type, bool hasRange) =>
            hasRange && (type == typeof(int) || type == typeof(float));

        internal static string Number(float value, bool whole)
        {
            if (!whole)
            {
                string number = value.ToString("0.##", CultureInfo.InvariantCulture);
                return number == "-0" ? "0" : number;
            }
            // Mathf.RoundToInt uses the nearest even integer at a midpoint; integer zero has no sign.
            double rounded = Math.Round((double)value, MidpointRounding.ToEven);
            return (rounded == 0 ? 0 : rounded).ToString("0", CultureInfo.InvariantCulture);
        }

        internal static string Prefix(string text, string modId, string key, out string suffix)
        {
            string link = " <link=\"modcfg:" + modId + ":" + key + "\"><sprite name=\"info\" tint=1></link>";
            bool linked = text.EndsWith(link, StringComparison.Ordinal);
            suffix = linked ? link : "";
            return (linked ? text.Substring(0, text.Length - link.Length) : text) + ": ";
        }
    }

    // Compiled into each consumer: its state and Harmony owner belong to that mod alone.
    internal static class SettingsNumbers
    {
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly ConditionalWeakTable<CustomUIWindow, object> bound =
            new ConditionalWeakTable<CustomUIWindow, object>();
        private static string modId, owner;
        private static Action<string, Exception> reporter;
        private static Action<Harmony, MethodInfo, MethodInfo> remove = (harmony, target, patch) =>
            harmony.Unpatch(target, patch);
        private static bool installed, active, shapeChecked;
        private static int generation;
        private static MethodInfo target, postfix;
        internal static Func<MethodInfo> FindOpen = () => typeof(ModConfigWindow).GetMethod("Open",
            new[] { typeof(LoadedMod) });
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch = (harmony, method, hook) =>
            harmony.Patch(method, postfix: hook);
        internal static Action<CustomUIWindow> BindWindow = Bind;
        private static readonly Action<string, Exception> fault = Fault;

        private static void Fault(string where, Exception error) =>
            FaultGuard.Report(reported, where, (place, failure) =>
                reporter?.Invoke("settings numbers " + place, failure), error);

        internal static void Install(string id, string harmonyId, Action<string, Exception> report,
            Action<Harmony, MethodInfo, MethodInfo> removePatch = null)
        {
            FaultGuard.Run("registration", () =>
            {
                if (modId != null)
                    return;
                modId = id;
                owner = harmonyId;
                reporter = report;
                if (removePatch != null)
                    remove = removePatch;
                Enable();
            }, fault);
        }

        internal static void Enable() => FaultGuard.Run("installation", InstallCore, fault);

        private static void InstallCore()
        {
            if (modId == null)
                return;
            if (installed)
            {
                active = true;
                return;
            }
            if (!CheckShape())
                return;
            var harmony = new Harmony(owner);
            try
            {
                Patch(harmony, target, new HarmonyMethod(postfix));
                installed = true;
                active = true;
            }
            catch
            {
                FaultGuard.Run("removing incomplete patch", () => remove(harmony, target, postfix), fault);
                throw;
            }
        }

        private static bool CheckShape()
        {
            if (shapeChecked)
                return target != null;
            shapeChecked = true;
            MethodInfo found = FindOpen();
            if (!Fits(found))
            {
                Fault("shape", new InvalidOperationException("Settings window API changed; numbers were not patched."));
                return false;
            }
            target = found;
            postfix = typeof(SettingsNumbers).GetMethod(nameof(AfterOpen),
                BindingFlags.NonPublic | BindingFlags.Static);
            return true;
        }

        internal static void Disable() => FaultGuard.Run("removal", () =>
        {
            active = false;
            generation++;
            if (installed)
            {
                remove(new Harmony(owner), target, postfix);
                installed = false;
            }
        }, fault);

        internal static bool Fits(MethodInfo open) => FaultGuard.Run("shape", () =>
            MemberShape.DeclaredMethod(open, typeof(ModConfigWindow), "Open", true,
                typeof(CustomUIWindow), typeof(LoadedMod)) && ConfigFits() && WindowFits(), false, fault);

        private static bool Property(PropertyInfo property, Type value) =>
            MemberShape.Property(property, value, false, true, true);

        private static bool ConfigFits() =>
            MemberShape.Field(typeof(LoadedMod).GetField("Manifest"), typeof(ModManifest), false)
            && MemberShape.Field(typeof(ModManifest).GetField("ID"), typeof(string), false)
            && MemberShape.Method(typeof(ModConfig).GetMethod("Find", new[] { typeof(string) }),
                typeof(ModConfig), true, true, typeof(string))
            && Property(typeof(ModConfig).GetProperty("Entries"), typeof(IReadOnlyList<ConfigEntry>))
            && Property(typeof(ConfigEntry).GetProperty("Key"), typeof(string))
            && Property(typeof(ConfigEntry).GetProperty("HasRange"), typeof(bool))
            && Property(typeof(ConfigEntry).GetProperty("ValueType"), typeof(Type));

        private static bool WindowFits() =>
            Property(typeof(CustomUIWindow).GetProperty("IsAlive"), typeof(bool))
            && MemberShape.Method(typeof(CustomUIWindow).GetMethod("Get", new[] { typeof(string) }),
                typeof(CustomUIElement), false, true, typeof(string))
            && Property(typeof(CustomUIElement).GetProperty("IsAlive"), typeof(bool))
            && MemberShape.Method(typeof(CustomUIElement).GetMethod("GetText", Type.EmptyTypes),
                typeof(string), false, true)
            && MemberShape.Method(typeof(CustomUIElement).GetMethod("SetText", new[] { typeof(string) }),
                typeof(CustomUIElement), false, true, typeof(string))
            && MemberShape.Method(typeof(CustomUIElement).GetMethod("GetFloat", Type.EmptyTypes),
                typeof(float), false, true)
            && MemberShape.Method(typeof(CustomUIElement).GetMethod("OnSlider", new[] { typeof(Action<float>) }),
                typeof(CustomUIElement), false, true, typeof(Action<float>))
            && MemberShape.Method(typeof(CustomUIElement).GetMethod("OnClick", new[] { typeof(Action) }),
                typeof(CustomUIElement), false, true, typeof(Action));

        private static void AfterOpen(LoadedMod __0, CustomUIWindow __result) =>
            FaultGuard.Run("opening", () =>
            {
                if (!active || __0?.Manifest?.ID != modId || __result == null)
                    return;
                BindWindow(__result);
            }, fault);

        // Keep wrapper API resolution inside the guard in AfterOpen on a changed game build.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Bind(CustomUIWindow window)
        {
            if (!window.IsAlive || bound.TryGetValue(window, out _))
                return;
            ModConfig config = ModConfig.Find(modId);
            if (config == null)
                return;
            // A second postfix must not take a numbered label as its original text.
            bound.Add(window, new object());
            var rows = new List<Row>();
            foreach (ConfigEntry entry in config.Entries)
            {
                if (SettingsNumberRules.Qualifies(entry.ValueType, entry.HasRange))
                    FaultGuard.Run("binding " + entry.Key, () => Add(window, entry, rows), fault);
            }
            Action refresh = () => FaultGuard.Run("buttons", () =>
            {
                foreach (Row row in rows)
                    row.Refresh();
            }, fault);
            // These ids are built by the game, after the ranged entries. Our listeners run after its own.
            BindButton(window, "reset", refresh);
            BindButton(window, "apply", refresh);
        }

        private static void BindButton(CustomUIWindow window, string key, Action refresh) =>
            FaultGuard.Run("binding buttons", () =>
            {
                var button = window.Get(key)
                    ?? throw new InvalidOperationException("Settings button " + key + " is missing.");
                button.OnClick(refresh);
            }, fault);

        private static void Add(CustomUIWindow window, ConfigEntry entry, List<Row> rows)
        {
            var row = new Row(window, entry.Key, entry.ValueType == typeof(int));
            rows.Add(row);
            row.Refresh();
            row.Slider.OnSlider(row.Changed);
        }

        private sealed class Row
        {
            internal readonly CustomUIElement Slider;
            private readonly CustomUIWindow window;
            private readonly CustomUIElement label;
            private readonly string prefix, suffix, location;
            private readonly bool whole;
            private readonly int born = generation;

            internal Row(CustomUIWindow window, string key, bool whole)
            {
                this.window = window;
                this.whole = whole;
                location = "label " + key;
                Slider = window.Get(key);
                label = window.Get("label_" + key);
                prefix = SettingsNumberRules.Prefix(label.GetText(), modId, key, out suffix);
            }

            internal void Changed(float value) => Refresh();

            internal void Refresh()
            {
                try
                {
                    if (active && born == generation && window.IsAlive && Slider.IsAlive && label.IsAlive)
                        label.SetText(prefix + SettingsNumberRules.Number(Slider.GetFloat(), whole) + suffix);
                }
                catch (Exception error)
                {
                    Fault(location, error);
                }
            }
        }
    }
}

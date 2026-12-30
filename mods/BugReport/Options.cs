using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace BugReport
{
    internal static class Options
    {
        private const string Id = ReportMod.Id;
        private const string Section = "report";
        private static ConfigEntry<string> binding;
        private static Harmony harmony;
        private static GameOptionRegistry.Section own;
        internal const KeyCode DefaultKey = KeyCode.F11;
        internal static KeyCode Key { get; private set; } = DefaultKey;

        internal static string Shortcut(KeyCode key) => ReportText.Get(TextKeys.Shortcut, KeyBindHelper.KeyName(key));

        internal static void KeyBinding()
        {
            binding = ModConfig.For(Id).Define("open_key", DefaultKey.ToString(), TextTable.Early(TextKeys.Title),
                TextTable.Later(TextKeys.Key));
            ReadKey(binding.Value);
            binding.OnChanged += ReadKey;
            ModHelper.AddGameOptionKeyBind(Id, ModHelper.OPTION_SECTION_KEYBIND, "open_key",
                TextTable.Later(TextKeys.Key), () => Key,
                key => ReportMod.Guard("saving key", () => SaveKey(key, binding.Set)),
                TextTable.Later(TextKeys.KeyTip));
        }

        private static bool Valid(KeyCode key) => key != KeyCode.None && key != KeyCode.LeftControl &&
            key != KeyCode.RightControl && Enum.IsDefined(typeof(KeyCode), key);

        internal static void SaveKey(KeyCode key, Action<string> save)
        {
            if (Valid(key))
                save(key.ToString());
        }

        internal static void ReadKey(string value) => ReportMod.Guard("reading key", () =>
        {
            if (Enum.TryParse(value, out KeyCode key) && Valid(key))
                Key = key;
        });

        internal static MethodInfo Target() => typeof(GameOptionUIManager).GetMethod("BuildSection",
            BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null,
            new[] { typeof(CustomUIBuilder), typeof(GameOptionRegistry.Section) }, null);

        internal static bool Suitable(MethodInfo method) =>
            MemberShape.Method(method, typeof(void), false, false, typeof(CustomUIBuilder),
                typeof(GameOptionRegistry.Section)) && method.IsPrivate
            && method.DeclaringType == typeof(GameOptionUIManager)
            && MemberShape.Method(typeof(CustomUIBuilder).GetMethod("AddHeader"), typeof(CustomUIBuilder), false,
                true, typeof(string), typeof(string))
            && MemberShape.Method(typeof(CustomUIBuilder).GetMethod("AddButton"), typeof(CustomUIBuilder), false,
                true, typeof(string), typeof(Action), typeof(string));

        internal static void Install()
        {
            ModHelper.AddGameOptionSection(Id, Section, TextTable.Later(TextKeys.Title));
            try
            {
                own = GameOptionRegistry.FindSection(ModHelper.GameOptionId(Id, Section));
                MethodInfo method = Target();
                if (own == null || !Suitable(method))
                    throw new MissingMethodException("Options layout changed.");
                harmony = new Harmony(Id + ".options");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Options), nameof(AddButton)));
            }
            catch (Exception error)
            {
                own = null;
                ReportMod.Fault("Options button, using Apply instead", error);
                ModHelper.AddGameOptionToggle(Id, Section, "open", TextTable.Later(TextKeys.Open), () => false,
                    value =>
                    {
                        if (value)
                            ReportWindow.Open();
                    }, TextTable.Later(TextKeys.Apply));
            }
        }

        // BuildSection skips empty sections. Supply our heading too, leaving all game rows alone.
        private static void AddButton(CustomUIBuilder __0, GameOptionRegistry.Section __1)
        {
            if (own == null || __1 != own || !ReportMod.Active)
                return;
            try
            {
                __0.AddHeader(TextTable.Get(TextKeys.Title)).AddButton(TextTable.Get(TextKeys.Open), ReportWindow.Open);
            }
            catch (Exception error) { ReportMod.Fault("drawing Options button", error); }
        }

        internal static void Unpatch()
        {
            own = null;
            if (binding != null)
                binding.OnChanged -= ReadKey;
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }
    }
}

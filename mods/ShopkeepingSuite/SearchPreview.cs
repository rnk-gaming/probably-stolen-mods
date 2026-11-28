using System;
using LocalMods;

namespace ShopkeepingSuite
{
    internal sealed class PreviewState
    {
        internal bool On;
    }

    internal static class SearchPreview
    {
        // Marks read this field; no save lookup or lamp dependency on the item path.
        internal static bool Value;
        internal static bool LoadComplete;
        internal static object Token;
        internal static readonly SaveRecord<PreviewState> Record = CreateRecord();
        internal static Action Changed = () =>
        {
            Marks.RequestAll();
            SuiteWindow.Dirty = true;
        };

        private static SaveRecord<PreviewState> CreateRecord() => new SaveRecord<PreviewState>(SuiteMod.Id, 1,
            () => new PreviewState(), Decode, state => state.On ? "1" : "0", SuiteMod.Fault)
        {
            LoadFinished = () => LoadComplete,
            Get = (mod, key) => ModHelper.GetModData(mod, "search_preview_v1", null),
            Set = (mod, key, value) => ModHelper.SetModData(mod, "search_preview_v1", value)
        };

        private static PreviewState Decode(string text)
        {
            if (text != "0" && text != "1")
                throw new FormatException("Unreadable search preview state; preserving it.");
            return new PreviewState { On = text == "1" };
        }

        internal static void Loading()
        {
            SuiteMod.Guard("preparing search preview load", () =>
            {
                Value = false;
                LoadComplete = false;
                Token = new object();
                Record.BeginRun(Token);
                InspectionLamp.Reset();
            });
        }

        internal static void Loaded()
        {
            SuiteMod.Guard("loading search preview", () =>
            {
                if (Token == null)
                    Loading();
                LoadComplete = true;
                Value = Record.ReadRun(Token) && Record.State.On;
                Changed();
            });
        }

        internal static void Toggle()
        {
            SuiteMod.Guard("switching search preview", () =>
            {
                if (!Settings.On("enabled") || !LoadComplete || !Record.ReadRun(Token))
                    return;
                bool previous = Record.State.On;
                Record.State.On = !previous;
                if (!Record.WriteRun(Token))
                {
                    Record.State.On = previous;
                    return;
                }
                Value = Record.State.On;
                Changed();
            });
        }

        internal static bool ButtonVisible => Settings.On("enabled") && Settings.On("search_preview_button");
        internal static string ButtonLabel => TextTable.Get(Value ? TextKeys.SearchPreviewOn
            : TextKeys.SearchPreviewOff);
        internal static void AddButton(Action<string, Action> add)
        {
            if (ButtonVisible)
                add(ButtonLabel, Toggle);
        }
    }
}

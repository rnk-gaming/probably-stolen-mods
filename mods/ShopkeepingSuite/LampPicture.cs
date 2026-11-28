using System;

namespace ShopkeepingSuite
{
    internal sealed class LampPicture
    {
        internal static Func<string, bool> Exists = name
            => RenderHandler.TryLoadFromAtlas(InspectionLamp.Atlas, name) != null;
        private static string preview, warning;

        internal static bool Configure()
        {
            bool off = Exists("black_lamp"), first = Exists("black_lamp_on_alt_1"),
                second = Exists("black_lamp_on_alt_2");
            preview = first ? "black_lamp_on_alt_1" : second ? "black_lamp_on_alt_2" : "black_lamp";
            warning = second ? "black_lamp_on_alt_2" : preview;
            if (!off)
                SuiteMod.Fault("Inspection Lamp pictures", new InvalidOperationException(
                    "Unlit picture is missing; lamp unavailable. Search marks and window button still work."));
            else if (!first || !second)
                SuiteMod.Fault("Inspection Lamp pictures", new InvalidOperationException(
                    "A lit picture is missing; using " + preview + " for both lights. Read the tooltip for meaning."));
            return off;
        }

        internal static string Key(bool on, bool warn) => warn ? warning : on ? preview : "black_lamp";
        internal static Func<GameItem, string, string, GameItem> Initialise = (item, atlas, name)
            => item.SetSpriteAndShape(atlas, name);
        internal static Func<GameItem, string, string, GameItem> Change = (item, atlas, name)
            => item.SetSpriteQuick(atlas, name);
        private readonly GameItem item;
        internal string Shown;
        internal Action Validate = () => { };

        internal LampPicture(GameItem item) => this.item = item;

        internal bool Set(string name)
        {
            string previous = Shown;
            try
            {
                var apply = Shown == null ? Initialise : Change;
                if (apply(item, InspectionLamp.Atlas, name) == null)
                    throw new InvalidOperationException("Sprite could not be loaded: " + name);
                Validate();
                Shown = name;
                return true;
            }
            catch (Exception error)
            {
                Shown = null;
                if (previous != null)
                {
                    try
                    {
                        if (Change(item, InspectionLamp.Atlas, previous) == null)
                            throw new InvalidOperationException("The previous lamp picture could not be restored.");
                        Validate();
                        Shown = previous;
                    }
                    catch (Exception) { }
                }
                SuiteMod.Fault("Inspection Lamp picture change failed; read its tooltip for meaning", error);
                return false;
            }
        }
    }
}

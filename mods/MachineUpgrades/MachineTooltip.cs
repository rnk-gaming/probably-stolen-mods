using System;
using System.Collections.Generic;
using LocalMods;

namespace MachineUpgrades
{
    // Every player text is a row in dist/Localization/en.csv.
    internal static class TextKeys
    {
        internal const string OptionsTitle = "options_title";
        internal const string Section = "section_machine_upgrades";
        internal const string StackSteps = "option_stack_steps";
        internal const string StackStepsTip = "option_stack_steps_desc";
        internal const string Storage = "effect_storage";
        internal const string Efficiency = "effect_efficiency";
        internal const string Quality = "effect_quality";
        internal const string Performance = "effect_performance";
        internal const string Batches = "effect_batches";
        internal const string Output = "effect_output";
        // {0} effect, {1} material, {2} level, {3} highest level, {4} what the level gives.
        internal const string TrackRows = "tooltip_track_rows";
        internal const string TrackPerNight = "tooltip_track_per_night";
        internal const string TrackTimes = "tooltip_track_times";
        internal const string TrackPercent = "tooltip_track_percent";
        internal const string StorageRows = "tooltip_storage_rows";
        internal const string StorageRowsPower = "tooltip_storage_rows_power";
        internal const string SpareMachine = "tooltip_spare_machine";
        internal const string Hydroponic = "tooltip_hydroponic";
    }

    internal static partial class Upgrades
    {
        // Material names follow the game's current language, including language changes.
        internal static Func<string, string> MaterialName = key => LocHelper.GetLocalizedItem(key);
        private static readonly Func<GameItem, bool> ReadsPower = HasPower;

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!IsUpgradeable(item))
                return;
            builder.AddLine(" ");
            builder.AddLine(LocHelper.GetLocalizedMechanic("mech_fridge_tooltip_upgrade_header"), true,
                RenderHandler.ColorPalette.LightCyan);
            foreach (string line in TooltipLines(item, ReadsPower))
                builder.AddLine(line, true, RenderHandler.ColorPalette.LightCyan);
        }

        // Stage the complete block before adding lines: a failed lookup must leave only
        // the header, as it does when the game's tooltip hook reports a fault.
        internal static List<string> TooltipLines(GameItem item, Func<GameItem, bool> hasPower)
        {
            Track[] tracks = Machines[item.identifier];
            var lines = new List<string>(tracks.Length + 3);
            foreach (Track track in tracks)
                lines.Add(TrackLine(track, Level(item, track), MaterialName(track.MaterialName)));
            if (FindTrack(item, Effect.Storage) != null)
                lines.Add(TextTable.Get(hasPower(item) ? TextKeys.StorageRowsPower : TextKeys.StorageRows));
            if (FindTrack(item, Effect.Batches) != null || FindTrack(item, Effect.Output) != null)
                lines.Add(TextTable.Get(TextKeys.SpareMachine));
            if (item.identifier == Hydroponic)
                lines.Add(TextTable.Get(TextKeys.Hydroponic));
            return lines;
        }

        internal static string TrackLine(Track track, int level, string material)
        {
            string effect = TextTable.Get(Label(track.Effect));
            switch (track.Effect)
            {
                case Effect.Storage:
                    return TextTable.Get(TextKeys.TrackRows, effect, material, level, track.Max, level);
                case Effect.Batches:
                    return TextTable.Get(TextKeys.TrackPerNight, effect, material, level, track.Max, 1 + level);
                case Effect.Output:
                    return TextTable.Get(TextKeys.TrackTimes, effect, material, level, track.Max, 1 + level);
                default:
                    return TextTable.Get(TextKeys.TrackPercent, effect, material, level, track.Max,
                        level * track.PerStep);
            }
        }

        internal static string Label(Effect effect) => effect switch
        {
            Effect.Storage => TextKeys.Storage,
            Effect.Efficiency => TextKeys.Efficiency,
            Effect.Quality => TextKeys.Quality,
            Effect.Performance => TextKeys.Performance,
            Effect.Batches => TextKeys.Batches,
            _ => TextKeys.Output,
        };
    }
}

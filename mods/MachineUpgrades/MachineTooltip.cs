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
        internal const string NativeSteps = "option_native_compacted_steps";
        internal const string NativeStepsTip = "option_native_compacted_steps_desc";
        internal const string CageBars = "option_cage_reinforced_bars";
        internal const string CageBarsTip = "option_cage_reinforced_bars_desc";
        internal const string ReinforcedBars = "effect_reinforced_bars";
        internal const string CageTrack = "tooltip_cage_track";
        internal const string CageSaved = "tooltip_cage_saved";
        internal const string CageNext = "tooltip_cage_next";
        internal const string CageWear0 = "tooltip_cage_wear_0";
        internal const string CageWear1 = "tooltip_cage_wear_1";
        internal const string CageWear2 = "tooltip_cage_wear_2";
        internal const string CageWear3 = "tooltip_cage_wear_3";
        internal static readonly string[] CageWear =
            { CageWear0, CageWear1, CageWear2, CageWear3 };
        internal const string Storage = "effect_storage";
        internal const string Efficiency = "effect_efficiency";
        internal const string Quality = "effect_quality";
        internal const string Performance = "effect_performance";
        internal const string Batches = "effect_batches";
        internal const string Output = "effect_output";
        internal const string Charging = "effect_charging";
        internal const string Cycles = "effect_cycles";
        internal const string PrintCost = "printer_print_cost";
        internal const string PrintButton = "printer_print_button";
        internal const string PrintKeycardButton = "printer_print_keycard_button";
        internal const string Capacity = "effect_capacity";
        internal const string FilterWear = "effect_filter_wear";
        internal const string FilterTrack = "tooltip_filter_wear_track";
        internal const string FilterNext = "tooltip_filter_wear_next";
        internal const string FilterLimit = "tooltip_filter_wear_limit";
        internal const string FilterUsual = "tooltip_filter_wear_usual";
        internal const string FilterRasHelp = "tooltip_filter_wear_ras_help";
        internal const string FilterPurifierHelp = "tooltip_filter_wear_purifier_help";
        internal const string FilterUnavailable = "refusal_filter_wear_unavailable";
        internal const string FilterHighest = "refusal_filter_wear_highest";
        internal const string FilterNeeds = "refusal_filter_wear_needs";
        internal const string FilterDonorExpansion = "refusal_filter_wear_donor_expansion";
        internal const string FilterDonorContents = "refusal_filter_wear_donor_contents";
        internal const string FilterRasDonorContents = "refusal_filter_wear_ras_donor_contents";
        internal const string FilterPress = "refusal_filter_wear_press";
        internal const string PrinterTrack = "tooltip_printer_track";
        internal const string PrinterRecipe = "tooltip_printer_recipe";
        internal const string PrintOption = "option_bottle_print";
        internal const string PrintOptionTip = "option_bottle_print_desc";
        internal const string TrackRuns = "tooltip_track_runs";
        internal const string TrackCharge = "tooltip_track_charge";
        internal const string PowerBlocCharge = "tooltip_powerbloc_charge";
        internal const string PowerBlocNext = "tooltip_powerbloc_next";
        internal const string PowerBlocTier = "tooltip_powerbloc_tier";
        internal const string PowerBlocLastStep = "tooltip_powerbloc_last_step";
        internal const string Recharger = "tooltip_recharger";
        internal const string Projector = "tooltip_projector";
        internal const string Dna = "tooltip_dna";
        internal const string Alarm = "tooltip_alarm";
        internal const string AmmoPress = "tooltip_ammo_press";
        // {0} effect, {1} material, {2} level, {3} highest level, {4} what the level gives.
        internal const string TrackRows = "tooltip_track_rows";
        internal const string TrackPerNight = "tooltip_track_per_night";
        internal const string TrackTimes = "tooltip_track_times";
        internal const string TrackPercent = "tooltip_track_percent";
        internal const string StorageRows = "tooltip_storage_rows";
        internal const string StorageRowsPower = "tooltip_storage_rows_power";
        internal const string SpareMachine = "tooltip_spare_machine";
        internal const string SpareEmptyMachine = "tooltip_spare_empty_machine";
        internal const string Hydroponic = "tooltip_hydroponic";
        internal const string Recycler = "tooltip_recycler";
    }

    internal static partial class Upgrades
    {
        // Material names follow the game's current language, including language changes.
        internal static Func<string, string> MaterialName = key => LocHelper.GetLocalizedItem(key);
        internal static Func<string, string> MechanicName = key => LocHelper.GetLocalizedMechanic(key);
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
            if (item.identifier == PowerBloc)
                return PowerBlocLines(tracks[0], Level(item, tracks[0]));
            if (item.identifier == BottlePrinter)
                return PrinterLines(item, tracks[0]);
            if (item.identifier == Ras)
                return FilterWearLines(tracks[0], Level(item, tracks[0]));
            var lines = new List<string>(tracks.Length + 3);
            string spare = null;
            int attractiveness = 0;
            foreach (Track track in tracks)
            {
                if (!track.Available)
                    continue;
                int level = Level(item, track);
                if (item.identifier == Recycler && track.Effect == Effect.Storage)
                    level = Math.Min(level, track.Max);
                if (track.Effect == Effect.ReinforcedBars && !CageWear.Available && level == 0)
                    continue;
                string material = MaterialName(track.MaterialName);
                if (track.Material == item.identifier)
                    spare = material;
                if (item.identifier == Projector)
                {
                    int bonus = level * track.PerStep;
                    if (track.Effect == Effect.Quality)
                        attractiveness += bonus / 2;
                    if (track.Effect == Effect.Performance)
                        attractiveness += bonus / 4;
                }
                lines.Add(TrackLine(track, level, material));
                if (track.Effect == Effect.ReinforcedBars && CageWear.Active && level < track.Max)
                    lines.Add(TextTable.Get(TextKeys.CageNext, material));
            }
            var options = OptionsFor(item.identifier);
            Track storage = FindTrack(item, Effect.Storage);
            if (options.StorageHelp)
                lines.Add(TextTable.Get(options.Help));
            else if (storage != null)
                lines.Add(TextTable.Get(!options.KeepGameStats && hasPower(item)
                    ? TextKeys.StorageRowsPower : TextKeys.StorageRows));
            if (spare != null)
                lines.Add(options.HasModuleGrid ? TextTable.Get(TextKeys.SpareMachine)
                    : TextTable.Get(TextKeys.SpareEmptyMachine, spare));
            if (!options.StorageHelp && options.Help != null)
                lines.Add(item.identifier == Projector ? TextTable.Get(options.Help, attractiveness)
                    : TextTable.Get(options.Help));
            return lines;
        }

        private static List<string> PrinterLines(GameItem item, Track track)
        {
            int step = PrinterStep(item);
            var (width, height) = PrinterOutput.Size(step);
            GridShape live = PrinterPanel.LiveShape(item);
            var lines = new List<string>(BottlePrint.Recipes.Length + 1)
            {
                TextTable.Get(TextKeys.PrinterTrack, TextTable.Get(Label(track.Effect)),
                    MaterialName(track.MaterialName), step, PrinterLimit,
                    Math.Max(width, live?.width ?? 0), Math.Max(height, live?.height ?? 0))
            };
            foreach (BottlePrint recipe in BottlePrint.Recipes)
                if (recipe.Enabled)
                    lines.Add(TextTable.Get(TextKeys.PrinterRecipe, recipe.Name, recipe.Cost, recipe.Step));
            return lines;
        }

        private static List<string> PowerBlocLines(Track track, int level)
        {
            level = Math.Min(level, track.Max);
            int bonus = track.BonusAt(level);
            var lines = new List<string>(track.Tiers.Length + 2)
            {
                TextTable.Get(TextKeys.PowerBlocCharge, TextTable.Get(TextKeys.Output), level, track.Max,
                    bonus, 2 + bonus, 4 + bonus),
            };
            TrackTier next = track.NextTier(level);
            int first = 1;
            foreach (TrackTier tier in track.Tiers)
            {
                string material = MaterialName(tier.MaterialName);
                if (tier == next)
                    lines.Insert(1, TextTable.Get(TextKeys.PowerBlocNext, material, tier.PerStep));
                int last = first + tier.Steps - 1;
                lines.Add(tier.Steps == 1
                    ? TextTable.Get(TextKeys.PowerBlocLastStep, first, material, tier.PerStep)
                    : TextTable.Get(TextKeys.PowerBlocTier, first, last, material, tier.PerStep));
                first = last + 1;
            }
            return lines;
        }

        private static List<string> FilterWearLines(Track track, int level)
        {
            level = Math.Min(level, track.Max);
            var lines = new List<string>(3)
            {
                TextTable.Get(TextKeys.FilterTrack, TextTable.Get(TextKeys.FilterWear), level, track.Max,
                    level == 0 ? TextTable.Get(TextKeys.FilterUsual)
                        : TextTable.Get(TextKeys.FilterLimit, RasFilterPatch.DailyLimit(track, level))),
            };
            TrackTier next = track.NextTier(level);
            if (next != null)
            {
                lines.Add(TextTable.Get(TextKeys.FilterNext, MaterialName(next.MaterialName),
                    TextTable.Get(TextKeys.FilterLimit, RasFilterPatch.DailyLimit(track, level + 1))));
                lines.Add(TextTable.Get(next.Material == Ras ? TextKeys.FilterRasHelp : TextKeys.FilterPurifierHelp));
            }
            return lines;
        }

        internal static string TrackLine(Track track, int level, string material)
        {
            string effect = TextTable.Get(Label(track.Effect));
            switch (track.Effect)
            {
                case Effect.ReinforcedBars:
                    level = StorageRules.Clamp(level, 0, track.Max);
                    return TextTable.Get(TextKeys.CageTrack, effect, level, track.Max,
                        TextTable.Get(!CageWear.Active && level > 0
                            ? TextKeys.CageSaved : TextKeys.CageWear[level]));
                case Effect.Storage:
                    return TextTable.Get(TextKeys.TrackRows, effect, material, level, track.Max,
                        level * track.RowsPerStep);
                case Effect.Charging:
                    return TextTable.Get(TextKeys.TrackCharge, effect, material, level, track.Max,
                        level * track.PerStep);
                case Effect.Cycles:
                    return TextTable.Get(TextKeys.TrackRuns, effect, material, level, track.Max, track.BonusAt(level));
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
            Effect.Charging => TextKeys.Charging,
            Effect.Cycles => TextKeys.Cycles,
            Effect.Capacity => TextKeys.Capacity,
            Effect.FilterWear => TextKeys.FilterWear,
            Effect.ReinforcedBars => TextKeys.ReinforcedBars,
            _ => TextKeys.Output,
        };
    }
}

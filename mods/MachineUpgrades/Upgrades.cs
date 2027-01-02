using System;
using LocalMods;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        private const string MaxEnergyTag = "power_source_item_max_energy";
        private const string EnergyValuePercentTag = "POWER_SOURCE_ITEM_VALUE_PERCENT_INT";
        private static ConfigEntry<bool> stackSteps;
        private static ConfigEntry<bool> nativeSteps;
        internal static Func<bool> StackSteps = () => stackSteps == null || stackSteps.Value;
        internal static Func<bool> NativeSteps = () => nativeSteps == null || nativeSteps.Value;
        internal static Func<GameItem, GameItem, bool> Owns =
            (source, target) => GeneralHelper.IsItemOwned(source, target);
        internal static Action<GameItem> Update = RecomputeStats;
        internal static Action Sound = PlaySound;
        private static readonly Func<GameItem, GameItem, bool> Ready = CanApply;
        private static readonly Func<GameItem, GameItem, bool> PaidStep = ApplyPaidStep;

        internal static void Configure(string id)
        {
            stackSteps = ModConfig.For(id).Define("stack_steps", true, TextTable.Early(TextKeys.Section),
                TextTable.Later(TextKeys.StackSteps), TextTable.Later(TextKeys.StackStepsTip));
            nativeSteps = ModConfig.For(id).Define("native_compacted_steps", true, TextTable.Early(TextKeys.Section),
                TextTable.Later(TextKeys.NativeSteps), TextTable.Later(TextKeys.NativeStepsTip));
            CageWear.Configure(id);
            foreach (BottlePrint recipe in BottlePrint.Recipes)
                recipe.Configure(id);
        }

        internal static bool IsUpgradeable(GameItem item) =>
            item?.identifier != null && Machines.ContainsKey(item.identifier)
            && (OptionsFor(item.identifier).Available?.Invoke() ?? true);

        internal static Track FindTrack(GameItem machine, Effect effect)
        {
            if (!IsUpgradeable(machine))
                return null;
            Track track = FindDefinedTrack(machine.identifier, effect);
            return track?.Available == true ? track : null;
        }

        private static Track FindDefinedTrack(string id, Effect effect)
        {
            if (!Machines.TryGetValue(id, out Track[] tracks))
                return null;
            foreach (Track track in tracks)
                if (track.Effect == effect)
                    return track;
            return null;
        }

        internal static Track FindTrack(GameItem material, GameItem machine)
            => FindMaterialTrack(material?.identifier, machine);

        private static Track FindMaterialTrack(string material, GameItem machine)
        {
            if (material == null || !IsUpgradeable(machine))
                return null;
            Track first = null;
            foreach (Track track in Machines[machine.identifier])
            {
                if (!track.Available)
                    continue;
                if (track.Tiers != null)
                {
                    if (track.NextTier(Level(machine, track))?.Material == material)
                        return track;
                    continue;
                }
                if (track.Material != material)
                    continue;
                if (first == null)
                    first = track;
                if (Level(machine, track) < track.Max)
                    return track;
            }
            return first;
        }

        internal static int Level(GameItem machine, Track track)
        {
            if (machine == null || track == null)
                return 0;
            return Math.Max(0, Storage.Read(machine, track.Tag));
        }

        internal static int Level(GameItem machine, Effect effect) => Level(machine, FindTrack(machine, effect));

        // Integrated Farm sets its plots' stats itself, so upgrades would have no effect.
        internal static bool InIntegratedFarm(GameItem machine)
        {
            GameItem current = machine;
            for (int depth = 0; depth < 8 && current != null; depth++)
            {
                GameItem parent = current.parentInventory?.GetParentItem();
                if (parent == null)
                    return false;
                if (parent.identifier == IntegratedFarm)
                    return true;
                current = parent;
            }
            return false;
        }

        // The donor's upgrade levels are lost and its value moves. A module bay expansion blocks payment.
        private static bool HasModuleExpansion(GameItem machine) =>
            machine.GetTagReadonly("MODULE_UPGRADE_STAGE_INT").GetInt() > 0;

        private static bool RequiresEmptyDonor(Track track, GameItem target) =>
            track.Material == target.identifier || track.Effect == Effect.FilterWear;

        private static bool HasGutterflowPress(GameItem machine, Track track) =>
            track.Effect == Effect.FilterWear && machine.identifier == WaterPurifier
            && GutterflowPressHelper.IsInstalled(machine);

        private static bool DonorEmpty(GameItem machine, Track track)
        {
            // The RAS is sold with a tank that the game does not let the player remove.
            GameItem tank = track.Effect == Effect.FilterWear && machine.identifier == Ras
                ? MachineRAS.GetWaterSlot(machine)?.childItem : null;
            if (tank != null && (tank.identifier != "ras_water_tank" || !tank.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)
                || !WaterHelper.IsEmpty(tank)))
                return false;
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(machine))
            {
                if (child != null && child != machine && child != tank && !InstructionNote(machine, child, track))
                    return false;
            }
            return true;
        }

        private static bool InstructionNote(GameItem donor, GameItem child, Track track) =>
            child.identifier == "postit" && (track.Effect != Effect.FilterWear
                || donor.identifier == WaterPurifier && child.unitValue == 0 && child.IsTag("IMPORTANT_TAG")
                && child.IsGameItemType("DOCUMENT"));

        internal static bool Pair(GameItem source, GameItem target) =>
            source != null && target != null && source != target && FindTrack(source, target) != null;

        internal static bool ClickPair(GameItem source, GameItem target)
        {
            var track = FindTrack(source, target) ?? FindMaterialTrack(CompactedMaterial.Kind(source), target);
            return track != null && (track.Effect != Effect.ReinforcedBars || CageWear.Active);
        }

        internal static bool CanApply(GameItem source, GameItem target)
            => CanApplyMaterial(source, target, source?.identifier);

        internal static bool CanApplyCompacted(GameItem source, GameItem target) => MachineUpgradesMod.Running
            && CanApplyMaterial(source, target, CompactedMaterial.Kind(source));

        internal static int[] CompactedProgress(GameItem target)
        {
            int total = 0;
            if (IsUpgradeable(target))
                foreach (Track track in Machines[target.identifier])
                    if (track.Available)
                        total += Level(target, track);
            return new[] { total };
        }

        private static bool CanApplyMaterial(GameItem source, GameItem target, string material)
        {
            if (source == null || target == null || source == target)
                return false;
            Track track = FindMaterialTrack(material, target);
            if (track == null)
                return false;
            int level = Level(target, track);
            if (level >= track.Max)
                return false;
            if (track.Effect == Effect.Storage && target.identifier == Recycler
                && !RecyclerCanAddRow(target, track, level + 1))
                return false;
            if (track.Effect == Effect.Capacity && (BottlePrinterCreatedPatch.NativeCount(target) < 9
                || BottlePrinterCreatedPatch.GameCanUpgrade(target)
                || PrinterStep(target) >= PrinterLimit))
                return false;
            if (track.Effect == Effect.ReinforcedBars
                && (!CageWear.Active || Storage.Read(source, "CURRENT_USE_COUNT_INT") < 1))
                return false;
            if (GameMaster.current != null && GameMaster.current.InCombat())
                return false;
            if (!Owns(source, target))
                return false;
            if (InIntegratedFarm(target))
                return false;
            if (RequiresEmptyDonor(track, target)
                && (HasModuleExpansion(source) || HasGutterflowPress(source, track) || !DonorEmpty(source, track)))
                return false;
            return true;
        }

        internal const int PrinterLimit = 16;

        // A save from another printer mod can already have more than nine native steps.
        internal static int PrinterStep(GameItem printer)
        {
            int native = StorageRules.Clamp(BottlePrinterCreatedPatch.NativeCount(printer), 0, PrinterLimit);
            return Math.Min(PrinterLimit, native + SavedPrinterSteps(printer));
        }

        internal static int SavedPrinterSteps(GameItem printer)
        {
            Track track = Machines[BottlePrinter][0];
            return Math.Min(track.Max, Level(printer, track));
        }

        internal static bool CanApplySafely(GameItem source, GameItem target)
        {
            try
            {
                return CanApply(source, target);
            }
            catch (Exception error)
            {
                Storage.Fault("machine targeting", error);
                return false;
            }
        }

        internal static void Apply(GameItem source, GameItem target)
        {
            Track track = FindTrack(source, target);
            if (track == null)
                return;
            int level = Level(target, track) + 1;
            long value = target.unitValue;
            bool stored = false;
            try
            {
                Storage.Write(target, track.Tag, level);
                stored = true;
                target.unitValue += MaterialValue(source, track);
                bool keepGameStats = OptionsFor(target.identifier).KeepGameStats;
                if (track.Effect is Effect.Storage or Effect.Capacity)
                {
                    ApplyStorage(target);
                    if (!keepGameStats && HasPower(target))
                        ApplyBasePower(target);
                }
                if (!keepGameStats)
                    Update(target);
            }
            catch (Exception error)
            {
                if (stored && track.Effect is Effect.Storage or Effect.Capacity)
                    // A grid may already have grown. Keep its saved level and pay;
                    // never shrink a live inventory after validation fails.
                    Storage.Fault("machine storage refresh", error);
                else
                {
                    Storage.Write(target, track.Tag, level - 1);
                    target.unitValue = value;
                    throw;
                }
            }

            Material.UseOne(source);
            Storage.Guard("machine upgrade sound", Sound);
        }

        private static long MaterialValue(GameItem source, Track track)
        {
            long value = source.unitValue;
            if (!track.FullChargeValue)
                return value;
            // The game's battery value uses current energy. PowerBloc upgrades count the cell at capacity.
            long energy = source.GetTagReadonly(MaxEnergyTag).GetInt();
            if (source.IsTag(EnergyValuePercentTag))
                energy = energy * source.GetTagReadonly(EnergyValuePercentTag).GetInt() / 100;
            return value + source.unitBaseValue + energy;
        }

        internal static bool ApplyStep(GameItem source, GameItem target) =>
            Material.Paying(source) ? ApplyPaidStep(source, target) : Material.Step(source, target, Ready, PaidStep);

        private static bool ApplyPaidStep(GameItem source, GameItem target)
        {
            try
            {
                if (!CanApply(source, target))
                    return false;
                Apply(source, target);
                return true;
            }
            catch (Exception error)
            {
                Storage.Fault("machine upgrade", error);
                return false;
            }
        }

        private static void PlaySound()
        {
            // Destroyed Unity objects compare equal to null; ?. would still access them.
            EmporiumAudioPlayer player = EmporiumAudioPlayer.Instance;
            if (player != null && player.ratchet != null)
                player.ratchet.Play();
        }
    }
}

using System;
using LocalMods;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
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
        }

        internal static bool IsUpgradeable(GameItem item) =>
            item?.identifier != null && Machines.ContainsKey(item.identifier)
            && (item.identifier != Recycler || RecyclerCreatedStorageRestorePatch.Available)
            && (item.identifier != Deconstructor || DeconstructorCreatedStorageRestorePatch.Available);

        internal static Track FindTrack(GameItem machine, Effect effect)
        {
            if (!IsUpgradeable(machine))
                return null;
            foreach (Track track in Machines[machine.identifier])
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

        // A donor must be empty except for its instruction note, and have no vanilla bay
        // expansion that consuming it would lose. Its own upgrades may be lost; its value moves.
        private static bool IsSpareMachine(GameItem machine)
        {
            if (machine.GetTagReadonly("MODULE_UPGRADE_STAGE_INT").GetInt() > 0)
                return false;
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(machine))
            {
                if (child != null && child != machine && child.identifier != "postit")
                    return false;
            }
            return true;
        }

        internal static bool Pair(GameItem source, GameItem target) =>
            source != null && target != null && source != target && FindTrack(source, target) != null;

        internal static bool CanApply(GameItem source, GameItem target)
            => CanApplyMaterial(source, target, source?.identifier);

        internal static bool CanApplyCompacted(GameItem source, GameItem target) => MachineUpgradesMod.Running
            && CanApplyMaterial(source, target, CompactedMaterial.Kind(source));

        internal static int[] CompactedProgress(GameItem target)
        {
            int total = 0;
            if (IsUpgradeable(target))
                foreach (Track track in Machines[target.identifier])
                    total += Level(target, track);
            return new[] { total };
        }

        private static bool CanApplyMaterial(GameItem source, GameItem target, string material)
        {
            if (source == null || target == null || source == target)
                return false;
            Track track = FindMaterialTrack(material, target);
            if (track == null || Level(target, track) >= track.Max)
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
            if (track.UsesDonorMachine && !IsSpareMachine(source))
                return false;
            return true;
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
                target.unitValue += source.unitValue;
                if (track.Effect == Effect.Storage)
                {
                    ApplyStorage(target);
                    if (HasPower(target))
                        ApplyBasePower(target);
                }
                Update(target);
            }
            catch (Exception error)
            {
                if (track.Effect == Effect.Storage && stored)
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

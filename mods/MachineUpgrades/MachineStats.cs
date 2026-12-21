namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        // Powered machines carry this tag; the Chem Finisher has no energy draw.
        internal static bool HasPower(GameItem machine) => machine != null && machine.IsTag("machinery");

        // The module bay is body storage 1 on machines with stat upgrades. Run the same
        // sequence as the game when a module is added or removed.
        internal static void RecomputeStats(GameItem machine)
        {
            if (!HasPower(machine))
                return;
            if (MachineHelper.GetBodyStorage(machine, 1) is GameGridInventory modules)
            {
                ModuleHelper.ComputeModuleEffect(modules.childItems, machine);
                ModuleHelper.ApplyBasicModuleEffect(modules, null, machine);
            }
            MachineryHelper.UpdatePowerUsageProcessTypeMachine(machine);
        }

        // The game overwrites these totals when summing modules, so bonuses cannot pile up.
        internal static void AddBonus(GameItem machine)
        {
            if (!IsUpgradeable(machine) || InIntegratedFarm(machine))
                return;
            foreach (Track track in Machines[machine.identifier])
            {
                int bonus = Level(machine, track) * track.PerStep;
                if (bonus <= 0)
                    continue;
                string tag = track.Effect switch
                {
                    Effect.Efficiency => "TOTAL_PERCENTAGE_POWER_BONUS_INT",
                    Effect.Quality => "TOTAL_PERCENTAGE_QUALITY_BONUS_INT",
                    Effect.Performance => "TOTAL_PERCENTAGE_PERFORMANCE_BONUS_INT",
                    _ => null,
                };
                if (tag != null)
                    AddStatBonus(machine, tag, bonus);
            }
        }

        // Capture only an actual stat write, not every zero-level or storage track.
        private static void AddStatBonus(GameItem machine, string tag, int bonus) =>
            machine.ModifyTag(tag, state => state.Enable().SetInt(state.GetInt() + bonus));

        // A negative draw charges the battery. Keep at least 1 on our machines;
        // Low Power Mode sets 0 through a different path and remains unaffected.
        internal static void ClampPower(GameItem machine)
        {
            if (!IsUpgradeable(machine) || !HasPower(machine) || OptionsFor(machine.identifier).KeepGameStats)
                return;
            if (machine.GetTagReadonly("machinery_drawn_power").GetInt() < 1)
                machine.ModifyTag("machinery_drawn_power", tag => tag.Enable().SetInt(1));
        }
    }
}

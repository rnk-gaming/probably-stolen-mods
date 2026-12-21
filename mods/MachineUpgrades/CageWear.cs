using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace MachineUpgrades
{
    internal static class CageWear
    {
        internal const string Health = "CAGE_HEALTH_TAG", Maximum = "CAGE_MAX_HEALTH_TAG";
        internal const string Remainder = "MACHINE_UPGRADES_CAGE_WEAR_THIRDS_INT";
        private const string CageName = "husbandry_cage_name";
        private static ConfigEntry<bool> reinforcedBars;
        internal static Func<bool> Enabled = () => reinforcedBars == null || reinforcedBars.Value;
        internal static bool Available;
        internal static bool Active => Available && MachineUpgradesMod.Running && Enabled();
        private static readonly ConditionalWeakTable<GameItem, Cycle> attached =
            new ConditionalWeakTable<GameItem, Cycle>();

        internal static void Configure(string id) =>
            reinforcedBars = ModConfig.For(id).Define("cage_reinforced_bars", true,
                TextTable.Early(TextKeys.Section), SettingLabel, SettingTip);

        private static string SettingLabel() =>
            TextTable.Get(TextKeys.CageBars, Upgrades.MechanicName(CageName));

        private static string SettingTip() => TextTable.Get(TextKeys.CageBarsTip,
            Upgrades.MechanicName(CageName), Upgrades.MaterialName("item_module_extractor_name"));

        internal static void Attach(GameItem cage)
        {
            if (cage == null || !Available || attached.TryGetValue(cage, out _))
                return;
            var cycle = new Cycle(cage.onCycleEndSlotItemFunc);
            attached.Add(cage, cycle);
            try
            {
                cage.onCycleEndSlotItemFunc = cycle.Run;
            }
            catch
            {
                attached.Remove(cage);
                throw;
            }
        }

        // Keep fractional loss, rather than rounding each night's refund independently.
        internal static (int Health, int Remainder) Share(int before, int after, int maximum, int steps, int remainder)
        {
            steps = StorageRules.Clamp(steps, 0, 3);
            long loss = Math.Max(0L, (long)before - after);
            long thirds = loss * (3 - steps) + StorageRules.Clamp(remainder, 0, 2);
            int ceiling = maximum > 0 && maximum >= after ? Math.Min(before, maximum) : before;
            int health = (int)Math.Max(after, Math.Min(ceiling, (long)before - thirds / 3));
            return (health, (int)(thirds % 3));
        }

        private sealed class Cycle
        {
            private readonly Action<GameItem, GameInventory, SlotMarker> original;

            internal Cycle(Action<GameItem, GameInventory, SlotMarker> original)
            {
                this.original = original;
            }

            internal void Run(GameItem item, GameInventory inventory, SlotMarker slot)
            {
                int before = 0, steps = 0;
                bool ready = false;
                try
                {
                    if (Active)
                    {
                        steps = StorageRules.Clamp(Upgrades.Level(item, Effect.ReinforcedBars), 0, 3);
                        if (steps > 0)
                        {
                            before = Storage.Read(item, Health);
                            ready = true;
                        }
                    }
                }
                catch (Exception error) { Storage.Fault("reading cage wear", error); }
                // The game's routine and every earlier delegate keep their own exceptions.
                original?.Invoke(item, inventory, slot);
                if (!ready)
                    return;
                try
                {
                    Refund(item, before, steps);
                }
                catch (Exception error) { Storage.Fault("reducing cage wear", error); }
            }

            private static void Refund(GameItem item, int before, int steps)
            {
                int after = Storage.Read(item, Health);
                if (after >= before)
                    return;
                var share = Share(before, after, Storage.Read(item, Maximum), steps, Storage.Read(item, Remainder));
                Storage.Write(item, Health, share.Health);
                Storage.Write(item, Remainder, share.Remainder);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LocalMods;

namespace MachineUpgrades
{
    internal static class MachineCharging
    {
        private static readonly ConditionalWeakTable<GameItem, object> attached = new();
        private static readonly object attachment = new object();
        internal static Func<bool> PowerOn = () => PlayerStore.Instance?.isPowerOn == true;
        internal static Func<GameItem, bool> InStash = item => HiddenStashHelper.IsInStash(item);
        internal static Func<GameItem, IEnumerable<GameItem>> Adjacent = item => item.FindAdjacentType<GameItem>();
        internal static Action<GameItem, int> Battery = (item, n) => PowerHelper.ChargeBattery(item, n);
        internal static Action<GameItem, int> Machine = (item, n) => MachineHelper.RechargeMachineBattery(item, n);

        // The directory gives the item its id later. Keep all existing callbacks in their original order.
        internal static void AttachRecharger(GameItem item)
        {
            if (item == null || attached.TryGetValue(item, out _))
                return;
            Upgrades.Attach(item);
            if (RechargerCreatedStorageRestorePatch.PictureAvailable)
                RechargerPicture.Attach(item);
            if (RechargerCreatedStorageRestorePatch.ChargingAvailable)
                item.onCycleEndSlotItemFunc += ChargeGrid;
            attached.Add(item, attachment);
        }

        internal static void AttachPowerBloc(GameItem item)
        {
            if (item == null || attached.TryGetValue(item, out _))
                return;
            item.onCycleEndEarlySlotItemFunc += ChargeNeighbours;
            attached.Add(item, attachment);
        }

        // The game's callback has already applied its own doubling. Only our level read belongs
        // inside the guard. A game error in a charge must stop the loop and reach its caller.
        private static int Extra(GameItem item, string id, Effect effect)
        {
            if (!MachineUpgradesMod.Running || item?.identifier != id)
                return 0;
            int amount;
            try
            {
                Track track = Upgrades.FindTrack(item, effect);
                if (track == null)
                    return 0;
                amount = track.BonusAt(Upgrades.Level(item, track));
            }
            catch (Exception error)
            {
                Storage.Fault("reading " + id + " charging level", error);
                return 0;
            }
            return amount > 0 && PowerOn() && !InStash(item) ? amount : 0;
        }

        private static void ChargeGrid(GameItem item, GameInventory inventory, SlotMarker slot)
        {
            int amount = Extra(item, Upgrades.Recharger, Effect.Charging);
            if (amount == 0 || !(MachineHelper.GetBodyStorage(item, 0) is GameGridInventory grid))
                return;
            List<GameItem> cells = grid.childItems;
            if (cells == null)
                return;
            // Battery() starts changing the game state and may change the source list.
            // Charge each item in the snapshot once and let a game exception reach its caller.
            foreach (GameItem cell in cells.ToArray())
                if (cell != null && cell.IsTag("power_source_item"))
                    Battery(cell, amount);
        }

        private static void ChargeNeighbours(GameItem item, GameInventory inventory, SlotMarker slot)
        {
            int amount = Extra(item, Upgrades.PowerBloc, Effect.Output);
            if (amount == 0)
                return;
            IEnumerable<GameItem> neighbours = Adjacent(item);
            if (neighbours == null)
                return;
            foreach (GameItem neighbour in neighbours.ToArray())
            {
                if (neighbour == null)
                    continue;
                if (neighbour.IsTag("power_source_item"))
                    Battery(neighbour, amount);
                else if (neighbour.IsTag("MACHINE_RECHARGABLE_TAG"))
                    Machine(neighbour, amount);
            }
        }
    }
}

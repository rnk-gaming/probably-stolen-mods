using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoBottler
{
    internal sealed partial class BottlingAttempt
    {
        private readonly BottlerGame game;
        private GameItem bottle, pendingPrint;
        private readonly bool night, printing;
        private readonly List<Portion> portions = new List<Portion>();
        private readonly List<(GameItem Item, GameInventory Grid)> moved = new List<(GameItem, GameInventory)>();
        private GameItem tank;
        private GameInventory contents;
        private YeastReturns usedYeast;
        private bool needsWater, mayHaveOpenedDialog;

        internal bool Changed { get; private set; }
        internal bool Started { get; private set; }
        internal bool Printed { get; private set; }
        private int Energy => BottlerRun.BaseDraw + (printing ? BottlerRun.PrintDraw : 0);

        internal BottlingAttempt(BottlerGame game, GameItem bottle, bool night)
        {
            this.game = game;
            this.bottle = bottle;
            printing = bottle == null;
            this.night = night;
        }

        internal Stop Fill()
        {
            var faults = new List<Exception>();
            var stop = Stop.Fault;
            try
            {
                stop = Prepare();
                if (stop != Stop.None)
                    return stop;

                // Making a bottle or drawing power is the first write, depending on the source.
                Changed = true;
                stop = FillPreparedBottle();
            }
            catch (Exception error)
            {
                faults.Add(error);
            }
            if (Changed)
                Settle(faults);
            if (faults.Count != 0)
                throw new BottlingFaults(faults);
            return stop;
        }

        internal Stop Prepare()
        {
            if (!printing && game.Home(bottle) != game.Bottles)
                return Stop.Refused;
            var candidate = printing ? game.PrintSample : bottle;
            var stop = CheckBottle(candidate, out var grid);
            if (stop != Stop.None)
                return printing ? Stop.Refused : stop;
            if (!printing)
                contents = grid;
            else if (!game.FitsBottles(candidate))
                return Stop.EmptyBottlesFull;
            stop = CheckSupplies(candidate);
            return stop == Stop.None ? BottlingStock.Plan(game, portions) : stop;
        }

        private Stop FillPreparedBottle()
        {
            if (printing)
            {
                var stop = PlacePrint();
                if (stop != Stop.None)
                    return stop;
            }

            game.DrawPower(Energy);
            if (needsWater)
                game.Pour(tank, bottle);
            return StartBottle();
        }

        private Stop PlacePrint()
        {
            pendingPrint = game.MakeBottle();
            if (CheckBottle(pendingPrint, out var grid) != Stop.None)
                throw new InvalidOperationException("The Wine Bottle factory did not make an owned, empty bottle.");
            var stop = CheckSupplies(pendingPrint);
            if (stop != Stop.None)
                return stop;

            // Fermentation patches inspect the inventory holding the bottle.
            if (!game.Move(game.Bottles, pendingPrint))
                return Stop.EmptyBottlesFull;
            if (game.Home(pendingPrint) != game.Bottles)
                throw new InvalidOperationException("The printed bottle did not enter Empty bottles.");
            bottle = pendingPrint;
            contents = grid;
            pendingPrint = null;
            Printed = true;
            return Stop.None;
        }

        private Stop CheckBottle(GameItem candidate, out GameInventory grid)
        {
            grid = null;
            if (candidate == null || !game.EmptyBottle(candidate))
                return Stop.Refused;
            grid = game.BottleGrid(candidate);
            if (grid == null)
                return Stop.Refused;
            if (game.Items(grid).Count != 0)
                return Stop.BottleHasIngredients;
            return game.Units(candidate) == 1 ? Stop.None : Stop.Refused;
        }

        private Stop CheckSupplies(GameItem candidate)
        {
            if (!game.FitsOutput(candidate))
                return Stop.OutputFull;
            if (!game.HasPower(Energy))
                return Stop.NoPower;
            tank = game.Tank;
            int missing = BottlerRun.FillVolume - game.Volume(candidate);
            needsWater = missing > 0;
            if (needsWater && (tank == null || !game.Owned(tank) || game.Volume(tank) < missing))
                return Stop.NoWater;
            return Stop.None;
        }

        private Stop StartBottle()
        {
            if (game.Volume(bottle) < BottlerRun.FermentVolume)
                return Stop.NoWater;
            foreach (var portion in portions)
                for (int i = 0; i < portion.Count; i++)
                    if (!FeedUnit(portion))
                        return Stop.Refused;

            var loaded = game.Items(contents).ToArray();
            if (!BottlingStock.Matches(game, portions, loaded))
                return Stop.Refused;
            if (game.Volume(bottle) < BottlerRun.FermentVolume)
                return Stop.NoWater;
            usedYeast = new YeastReturns(game, bottle, loaded);
            mayHaveOpenedDialog = night && !game.DialogOpen;
            bool accepted = game.Ferment(bottle);
            if (accepted)
                mayHaveOpenedDialog = false;
            Started = game.State(bottle) == 1;
            return accepted && Started ? Stop.None : Stop.Refused;
        }

        private bool FeedUnit(Portion portion)
        {
            GameItem unit = portion.Source;
            int count = game.Units(unit);
            if (count <= 0 || game.Home(unit) != portion.Grid)
                return false;
            if (count > 1)
                unit = Split(game, portion.Source, portion.Grid, count, 1);
            if (unit == null)
                return false;
            moved.Add((unit, portion.Grid));
            if (game.Units(unit) != 1 || !game.Owned(unit) || game.Id(unit) != portion.Key.Id
                || game.IsYeast(unit) != portion.Key.Yeast || game.Condition(unit) != game.Condition(portion.Source))
                return false;
            return game.Move(contents, unit);
        }

        internal static GameItem Split(BottlerGame game, GameItem source, GameInventory grid, int before, int count)
        {
            try
            {
                var unit = game.Split(source, count);
                if (unit == null && game.Home(source) == grid)
                    game.RestoreCount(source, before);
                return unit;
            }
            catch (Exception error)
            {
                var faults = new List<Exception> { error };
                Recover(faults, () =>
                {
                    if (game.Home(source) == grid && game.Units(source) == before - count)
                        game.RestoreCount(source, before);
                });
                if (faults.Count > 1)
                    throw new BottlingFaults(faults);
                throw;
            }
        }
    }
}

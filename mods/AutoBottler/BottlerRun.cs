using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using LocalMods;

[assembly: InternalsVisibleTo("Harness")]

namespace AutoBottler
{
    internal enum Stop
    {
        None, NoBottles, EmptyBottlesFull, OutputFull, NoPower, NoWater, NoIngredients, Refused, Fault,
        BottleHasIngredients, NoYeast, PrinterCannotPrint
    }

    internal readonly struct RunResult
    {
        internal readonly int Started;
        internal readonly Stop Reason;
        internal readonly int Skipped;
        internal readonly int Printed;
        internal readonly bool StoppedAfterWrite;

        internal RunResult(int started, Stop reason, int skipped = 0, int printed = 0, bool stoppedAfterWrite = false)
        {
            Started = started;
            Reason = reason;
            Skipped = skipped;
            Printed = printed;
            StoppedAfterWrite = stoppedAfterWrite;
        }
    }

    internal abstract class BottlerGame
    {
        internal abstract GameItem Tank { get; }
        internal abstract GameInventory Recipe { get; }
        internal abstract GameInventory Ingredients { get; }
        internal abstract GameInventory Yeast { get; }
        internal abstract GameInventory Bottles { get; }
        internal abstract GameInventory Output { get; }
        internal abstract GameInventory Shop { get; }
        internal abstract Stop PrinterStop { get; }
        internal abstract GameItem PrintSample { get; }
        internal abstract GameItem MakeBottle();
        internal abstract GameInventory BottleGrid(GameItem bottle);
        internal abstract IReadOnlyList<GameItem> Items(GameInventory inventory);
        internal abstract bool EmptyBottle(GameItem item);
        internal abstract bool IsYeast(GameItem item);
        internal abstract bool CanFerment(GameItem item);
        internal abstract bool Owned(GameItem item);
        internal abstract (int X, int Y) Position(GameItem item);
        internal abstract int State(GameItem item);
        internal abstract int Condition(GameItem item);
        internal abstract bool Exists(GameItem item);
        internal abstract GameInventory Home(GameItem item);
        internal abstract string Id(GameItem item);
        internal abstract int Units(GameItem item);
        internal abstract bool FitsBottles(GameItem bottle);
        internal abstract bool FitsOutput(GameItem bottle);
        internal abstract bool HasPower(int energy);
        internal abstract void DrawPower(int energy);
        internal abstract int Volume(GameItem container);
        internal abstract void Pour(GameItem from, GameItem to);
        internal abstract GameItem Split(GameItem item, int count);
        internal abstract void RestoreCount(GameItem item, int count);
        protected abstract bool TryMove(GameInventory destination, GameItem item);
        protected abstract void Overflow(GameItem item);
        internal abstract void Destroy(GameItem item);
        internal abstract bool Ferment(GameItem bottle);
        internal abstract bool DialogOpen { get; }
        internal abstract void CloseDialog();

        internal bool DiscardIfSpent(GameItem item)
        {
            if (!Exists(item))
                return true;
            if (Units(item) >= 1)
                return false;
            Destroy(item);
            return true;
        }

        internal bool Move(GameInventory destination, GameItem item)
        {
            if (DiscardIfSpent(item))
                return false;
            bool placed = false;
            Transfer(item, () => placed = TryMove(destination, item));
            return placed;
        }

        protected virtual bool ReturnToSource(GameInventory source, GameItem item) => Move(source, item);

        internal void Recover(GameItem item, GameInventory source)
        {
            if (DiscardIfSpent(item))
                return;
            var faults = new List<Exception>();
            bool placed = false;
            BottlingAttempt.Recover(faults, () => placed = source != null && ReturnToSource(source, item));
            if (!placed)
                BottlingAttempt.Recover(faults, () =>
                {
                    if (!DiscardIfSpent(item) && Home(item) == null)
                        Transfer(item, () => Overflow(item));
                });
            if (faults.Count == 1)
                ExceptionDispatchInfo.Capture(faults[0]).Throw();
            if (faults.Count > 1)
                throw new BottlingFaults(faults);
        }

        private void Transfer(GameItem item, Action move)
        {
            try
            {
                move();
            }
            catch (Exception error)
            {
                var faults = new List<Exception> { error };
                BottlingAttempt.Recover(faults, () => DiscardIfSpent(item));
                if (faults.Count > 1)
                    throw new BottlingFaults(faults);
                throw;
            }
            DiscardIfSpent(item);
        }
    }

    internal sealed class BottlerRun
    {
        // The game stores liquid in microlitres.
        internal const int FillVolume = 750_000;
        internal const int FermentVolume = 749_000;
        internal const int BaseDraw = 1;
        internal const int PrintDraw = 14;
        private readonly BottlerGame game;
        private readonly Action<Exception> report;
        internal bool IsRunning { get; private set; }

        internal BottlerRun(BottlerGame game, Action<Exception> report)
        {
            this.game = game;
            this.report = report;
        }

        private IEnumerable<BottlingAttempt> Attempts(bool night)
        {
            foreach (var attempt in StoredAttempts(night))
                yield return attempt;
            while (game.PrinterStop == Stop.None)
                yield return new BottlingAttempt(game, null, night);
        }

        private IEnumerable<BottlingAttempt> StoredAttempts(bool night) =>
            game.Items(game.Bottles).Where(game.EmptyBottle).ToArray()
                .Select(bottle => new BottlingAttempt(game, bottle, night));

        internal bool CanStart() => Readiness().Reason == Stop.None;

        internal (Stop Reason, Stop Printer) Readiness()
        {
            if (game.PrintSample == null)
                return (Stop.Fault, Stop.NoBottles);
            var printer = game.PrinterStop;
            foreach (var attempt in StoredAttempts(false))
            {
                var reason = attempt.Prepare();
                if (reason != Stop.BottleHasIngredients)
                    return (reason, printer);
            }
            var stop = printer == Stop.None ? new BottlingAttempt(game, null, false).Prepare() : printer;
            return (stop, printer);
        }

        internal RunResult Run(bool night, Func<bool> canRun = null, Action<RunResult> publish = null)
        {
            if (IsRunning)
                return new RunResult(0, Stop.None);
            IsRunning = true;
            BottlingAttempt attempt = null;
            int started = 0;
            int skipped = 0;
            int printed = 0;
            bool stoppedAfterWrite = false;
            try
            {
                if (canRun?.Invoke() == false)
                    return default;
                if (game.PrintSample == null)
                {
                    var fault = new RunResult(0, Stop.Fault);
                    publish?.Invoke(fault);
                    return fault;
                }
                var stop = Stop.None;
                foreach (var next in Attempts(night))
                {
                    attempt = next;
                    var reason = attempt.Fill();
                    if (attempt.Started)
                        started++;
                    if (attempt.Printed)
                        printed++;
                    attempt = null;
                    if (reason == Stop.BottleHasIngredients)
                        skipped++;
                    else if (reason != Stop.None)
                    {
                        stop = reason;
                        stoppedAfterWrite = next.Changed;
                        break;
                    }
                }
                var result = new RunResult(started, stop == Stop.None ? game.PrinterStop : stop, skipped, printed,
                    stoppedAfterWrite);
                publish?.Invoke(result);
                return result;
            }
            catch (Exception error)
            {
                // Both callbacks must contain faults. The game's unguarded night loop would
                // otherwise stop cycling every item after this machine. Log after recovery.
                Report(error);
                var result = new RunResult(started + (attempt?.Started == true ? 1 : 0), Stop.Fault, skipped,
                    printed + (attempt?.Printed == true ? 1 : 0), stoppedAfterWrite || attempt?.Changed == true);
                if (publish != null)
                    FaultGuard.Run("updating bottling status", result, publish, (_, failure) => Report(failure));
                return result;
            }
            finally
            {
                IsRunning = false;
            }
        }

        private void Report(Exception error)
        {
            if (error is BottlingFaults group)
            {
                foreach (var failure in group.InnerExceptions)
                    Report(failure);
                return;
            }
            FaultGuard.Run("reporting bottling fault", error, report, null);
        }
    }
}

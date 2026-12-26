using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;
using TMPro;
using UnityEngine;

namespace AutoBottler
{
    internal sealed partial class BottlerInventory
    {
        private const int ControlWidth = 90, FallbackCharacterWidth = 6;

        internal void Attach(Sprite dark)
        {
            var run = new BottlerRun(this, BottlerMod.RunFault);
            RunResult last = default;
            var status = new MachineryText("");
            var text = status.handler?.GetComponentInChildren<TMP_Text>(true);
            BottlerLamps picture = null;
            bool CanRun() => picture != null && BottlerMod.Enabled && Owned(machine);
            void Start(bool night)
            {
                if (run.IsRunning || picture == null)
                    return;
                last = run.Run(night, CanRun);
                picture.AfterRun(night, last);
            }
            var button = new MachineryButton(TextTable.Get(TextKeys.Start), () => Start(false), ControlWidth);
            var controls = new MachineryPanel(TextTable.Get(TextKeys.Controls), MachineryStack.Vertical(status, button),
                "controls");
            var storages = BodyStorages.Select(storage => storage.Inventory).ToArray();
            var window = CreateWindow(controls, storages, out var printer);
            window.SetTitle(TextTable.Get(TextKeys.Name));
            var showStatus = BindStatus(window, () => picture?.Refresh(),
                message => status.SetText(WrapControlsStatus(message, text)));
            void Refresh(Stop stop, Stop printerStop) => RefreshWindow(printer, last, stop, printerStop, showStatus);
            machine.SetContentWindow(window);
            if (!HasExpectedStorages(machine, storages))
            {
                BottlerMod.Guard("setting the initial bottling status", () => Refresh(Stop.Fault, Stop.NoBottles));
                return;
            }
            picture = BottlerPicturePatches.Attach(machine, dark, run, CanRun, storages, Refresh);
            machine.onCycleEndSlotItemFunc = (_, _, _) => Start(true);
            picture.Refresh();
        }

        internal static Action<string> BindStatus(PixelWindow window, Action refresh, Action<string> show)
        {
            string previous = null;
            window.openCallback = () =>
            {
                previous = null;
                refresh();
            };
            return message =>
            {
                if (message == previous)
                    return;
                show(message);
                previous = message;
            };
        }

        internal void RefreshWindow(MachineryPanel printer, RunResult last, Stop stop, Stop printerStop,
            Action<string> showStatus)
        {
            bool hidden = !ShowPrinter;
            if (printer.isHidden != hidden)
                printer.SetHidden(hidden);
            showStatus(FormatWindow(last, stop, printerStop));
        }

        internal static bool HasExpectedStorages(GameItem item, GameInventory[] storages) =>
            FaultGuard.Run("checking Auto Bottler body storages", () =>
            {
                for (int index = 0; index < storages.Length; index++)
                    if (!ReferenceEquals(MachineHelper.GetBodyStorage(item, index), storages[index]))
                        throw new InvalidOperationException($"The Auto Bottler body storage order differs at {index}.");
                return true;
            }, false, BottlerMod.Fault);

        private PixelWindow CreateWindow(MachineryPanel controls, GameInventory[] storages, out MachineryPanel printer)
        {
            printer = Panel(Printer);
            var top = MachineryStack.Horizontal(MachineHelper.PowerPanel(battery), printer, Panel(water),
                Panel(Recipe), Panel(Yeast), controls).SetAlign(MachineryStack.Align.Start);
            var bottom = MachineryStack.Horizontal(Panel(Ingredients), Panel(Bottles), Panel(Output))
                .SetAlign(MachineryStack.Align.Start);
            var body = new MachineryPanel((string)null, new WindowRows(top, bottom, storages), "rows");
            return MachineHelper.CreateMachineryWindow(true, body);
        }

        private MachineryPanel Panel(GameInventory inventory)
        {
            string key = BodyStorages.Single(storage => ReferenceEquals(storage.Inventory, inventory)).Key;
            return MachineHelper.Panel(TextTable.Get(key), (PixelElement)inventory, key);
        }

        private sealed class WindowRows : MachineryStack, MachineryContainer
        {
            private readonly GameInventory[] storages;

            internal WindowRows(MachineryStack top, MachineryStack bottom, GameInventory[] storages) : base(true, 4)
            {
                this.storages = storages;
                SetAlign(Align.Start);
                Add(top);
                Add(bottom);
            }

            // The game uses this same walk for save indices and GetBodyStorage.
            void MachineryContainer.CollectStorage(List<GraphNodeStorage> found) => found.AddRange(storages);
        }

        internal static string WrapControlsStatus(string message, TMP_Text text) =>
            string.Join("\n", message.Split('\n').Select(part => WrapStatus(part, ControlWidth,
                line => text == null ? line.Length * FallbackCharacterWidth : text.GetPreferredValues(line).x)));

        internal static string WrapStatus(string message, int width, Func<string, float> measure)
        {
            var lines = new List<string>();
            string line = "";
            foreach (string word in message.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && measure(next) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                    line = next;
            }
            lines.Add(line);
            return string.Join("\n", lines);
        }

        internal static string FormatWindow(RunResult last, Stop stop, Stop printerStop = Stop.NoBottles)
        {
            var reason = last.StoppedAfterWrite ? last.Reason : stop;
            string status = Format(new RunResult(last.Started, reason, last.Skipped, last.Printed));
            if (last.Reason is Stop.Fault or Stop.Refused && last.Reason != reason)
                status += "\n" + Format(new RunResult(0, last.Reason));
            return printerStop == Stop.PrinterCannotPrint && reason != printerStop
                ? status + "\n" + TextTable.Get(TextKeys.PrinterCannotPrint) : status;
        }

        internal static string Format(RunResult result)
        {
            string reason = TextTable.Get(result.Reason switch
            {
                Stop.NoBottles => TextKeys.NoBottles,
                Stop.PrinterCannotPrint => TextKeys.PrinterCannotPrint,
                Stop.EmptyBottlesFull => TextKeys.EmptyBottlesFull,
                Stop.OutputFull => TextKeys.OutputFull,
                Stop.NoPower => TextKeys.NoPower,
                Stop.NoWater => TextKeys.NoWater,
                Stop.NoIngredients => TextKeys.NoIngredients,
                Stop.NoYeast => TextKeys.NoYeast,
                Stop.Refused => TextKeys.Refused,
                Stop.Fault => TextKeys.Fault,
                _ => TextKeys.Ready
            });
            if (result.Started == 0 && result.Skipped == 0 && result.Printed == 0)
                return reason;

            string status = FormatStarted(result, reason);
            if (result.Skipped == 0)
                return status;
            string skipped = result.Skipped == 1 ? TextTable.Get(TextKeys.OneSkipped)
                : TextTable.Get(TextKeys.Skipped, result.Skipped);
            if (result.Reason == Stop.NoBottles && result.Started == 0 && result.Printed == 0)
                return skipped;
            return result.Reason == Stop.PrinterCannotPrint ? status + "\n" + skipped
                : status.TrimEnd('.') + ". " + skipped;
        }

        private static string FormatStarted(RunResult result, string reason)
        {
            if (result.Started == 0 && result.Printed == 0)
                return reason;
            string started = result.Started == 1 ? TextTable.Get(TextKeys.OneStarted)
                : TextTable.Get(TextKeys.Started, result.Started);
            if (result.Printed > 0)
                started = TextTable.Get(TextKeys.WithPrinted, started, result.Printed);
            if (result.Reason == Stop.PrinterCannotPrint)
                return started + ".\n" + reason;
            return result.Reason == Stop.None ? started + "." : started + ". " + reason + ".";
        }
    }
}

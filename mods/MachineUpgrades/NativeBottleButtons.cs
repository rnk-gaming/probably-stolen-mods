using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    internal sealed class NativeBottleButtons
    {
        internal const string Check = "checking native Bottle Printer buttons";
        private static readonly (string Id, int Cost, string Unlock)[] recipes =
        {
            ("small_bottled_water", 4, null),
            ("bottled_water", 5, "IsNormalUnlocked"),
            ("large_bottled_water", 9, "IsLargeUnlocked")
        };

        internal static Func<string, MethodInfo> FindUnlock = name =>
            AccessTools.DeclaredMethod(typeof(MachineBottlePrinter), name, new[] { typeof(GameItem) });
        private static FieldInfo callback;
        private static Func<GameItem, bool>[] gates;

        internal static void Prepare()
        {
            gates = null;
            Storage.Guard(Check, CheckMembers);
        }

        private static void CheckMembers()
        {
            Type button = typeof(MachineryButton);
            callback = AccessTools.DeclaredField(button, "callback");
            if (!MemberShape.Field(callback, typeof(Action), false)
                || !MemberShape.Method(button.GetMethod("SetCallback", new[] { typeof(Action) }),
                    button, false, true, typeof(Action)))
                throw new InvalidOperationException("The native Bottle Printer callback shape differs.");

            var checkedGates = new Func<GameItem, bool>[recipes.Length];
            for (int i = 0; i < recipes.Length; i++)
            {
                string name = recipes[i].Unlock;
                if (name == null)
                    continue;
                MethodInfo gate = FindUnlock(name);
                if (!MemberShape.DeclaredMethod(gate, typeof(MachineBottlePrinter), name,
                        true, typeof(bool), typeof(GameItem)))
                    throw new InvalidOperationException("The Bottle Printer unlock routine differs: " + name);
                checkedGates[i] = (Func<GameItem, bool>)gate.CreateDelegate(typeof(Func<GameItem, bool>));
            }
            gates = checkedGates;
        }

        private readonly MachineryButton[] buttons = new MachineryButton[recipes.Length];
        private readonly Action[] originals = new Action[recipes.Length];
        private readonly Action[] replacements = new Action[recipes.Length];
        private bool active;

        internal NativeBottleButtons(GameItem printer, GameGridInventory output, MachineryStack stack)
        {
            if (gates == null || stack?.elements?.Count != recipes.Length)
                throw new InvalidOperationException("Expected three original Bottle Printer buttons and their gates.");

            for (int i = 0; i < recipes.Length; i++)
            {
                if (!(stack.elements[i] is MachineryButton button)
                    || !(callback.GetValue(button) is Action original)
                    || Array.IndexOf(buttons, button, 0, i) >= 0)
                    throw new InvalidOperationException("Expected distinct Bottle Printer buttons with callbacks.");
                buttons[i] = button;
                originals[i] = original;
                var (id, cost, _) = recipes[i];
                var gate = gates[i];
                replacements[i] = () =>
                {
                    if (!PrinterOutput.IsCurrent(printer, output))
                        return;
                    if (!active || !BottlePrinterCreatedPatch.Active)
                        original();
                    else if (gate == null || gate(printer))
                        BottlePrint.PrintItem(printer, output, id, cost);
                };
            }
        }

        internal void SetActive(bool enable)
        {
            if (active == enable)
                return;
            active = false;
            try
            {
                SetCallbacks(enable ? replacements : originals);
                active = enable;
            }
            catch
            {
                if (enable)
                    Storage.Guard("restoring native Bottle Printer callbacks", () => SetCallbacks(originals));
                throw;
            }
        }

        private void SetCallbacks(Action[] callbacks)
        {
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].SetCallback(callbacks[i]);
        }
    }
}

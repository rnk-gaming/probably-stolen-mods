using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private PixelWindow foreignWindow;
        private MachineryPanelRow foreignRow;
        private MachineryPanel[] foreignPanels;
        private readonly HashSet<MachineryPanel> rejectedGuests = new HashSet<MachineryPanel>();
        internal static Action<MachineryPanel> DestroyPanel = panel =>
        {
            var handler = panel.handler;
            if (handler != null)
                UnityEngine.Object.Destroy(handler.gameObject);
        };

        internal bool ForeignWindowGone => foreignWindow != null && !WindowAlive(foreignWindow);
        internal bool HoldsForeignWindow => foreignWindow != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool WindowAlive(PixelWindow window) => window.handler != null;

        internal static PixelWindow LiveContentWindow(PixelWindow window) =>
            window != null && FaucetShapes.WindowHandlerFits() && !WindowAlive(window) ? null : window;

        internal static bool CanShareWindow(PixelWindow window)
        {
            if (!FaucetShapes.WindowSharingFits())
            {
                FaucetMod.ReportOnce("Faucet window sharing shape differs; leaving the other window in place.");
                return false;
            }
            if (ShareableWindow(window))
                return true;
            FaucetMod.ReportOnce("The other faucet window has no supported panel row; leaving it in place.");
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ShareableWindow(PixelWindow window) =>
            window.childElement is MachineryPanelRow;

        internal void LookAtWindow()
        {
            var content = Faucet.contentWindow;
            if (Window == null)
                return;
            if (HoldsForeignWindow && (!ReferenceEquals(content, Window) || ForeignWindowGone))
                ReturnForeignPanels();
            if (Broken || LiveContentWindow(Window) == null)
                return;
            if (!ReferenceEquals(content, Window))
            {
                content = LiveContentWindow(content);
                if (content == null)
                    LinkOwnWindow();
                else if (!TryShareWindow(content))
                    return;
            }
            RestoreFixtures();
        }

        private bool TryShareWindow(PixelWindow content)
        {
            if (CanShareWindow(content))
                return ShareWindow(content);
            Hide();
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool ShareWindow(PixelWindow window)
        {
            if (!(firstRow.elements is List<PixelElement>) || !(secondRow.elements is List<PixelElement>))
            {
                FaucetMod.ReportOnce("Faucet window sharing shape differs; leaving the other window in place.");
                return false;
            }
            MachineryPanelRow source = null;
            MachineryPanel[] panels = null;
            PixelElement[][] ownRows = null;
            bool panelsMoved = false;
            try
            {
                source = (MachineryPanelRow)window.childElement;
                panels = source.Panels.ToArray();
                ownRows = rowStack.elements.Cast<MachineryStack>().Select(row => row.elements.ToArray()).ToArray();
                // Take the tail first so an interrupted move can append it back in order.
                for (int i = panels.Length - 1; i >= 0; i--)
                {
                    var panel = panels[i];
                    try
                    {
                        RequireDetach(source.Detach(panel));
                    }
                    finally
                    {
                        // Detach may fail during validation after changing the list.
                        panelsMoved = panelsMoved || !source.Panels.Contains(panel);
                    }
                }
                HoldForeignWindow(window, source, panels);
                if (panelsMoved)
                {
                    RefreshLayout(window);
                    ArrangePanels();
                }
                LinkOwnWindow();
                return true;
            }
            catch (Exception error)
            {
                if (panelsMoved)
                {
                    HoldForeignWindow(window, source, panels);
                    error = TryCleanup(error, ReleaseForeignPanels);
                    error = TryCleanup(error, () => ApplyRows(ownRows));
                }
                else
                    ForgetForeignWindow();
                // An empty foreign row moves no panels, but the setter can throw after swapping the link.
                if (ReferenceEquals(Faucet.contentWindow, Window))
                    error = TryCleanup(error, () => Faucet.SetContentWindow(window));
                FaucetMod.WindowHandoverFault("sharing faucet window", error);
                return false;
            }
        }

        private void LinkOwnWindow()
        {
            int previousId = Faucet.uniqueId;
            Faucet.uniqueId = FaucetUniqueId;
            try
            {
                Faucet.SetContentWindow(Window);
                if (!ReferenceEquals(Faucet.contentWindow, Window))
                    throw new InvalidOperationException("The faucet window link was declined.");
            }
            catch
            {
                Faucet.uniqueId = previousId;
                throw;
            }
        }

        private static Exception TryCleanup(Exception error, Action cleanup)
        {
            try
            {
                cleanup();
                return error;
            }
            catch (Exception cleanupError)
            {
                return error == null ? cleanupError : new AggregateException(error, cleanupError);
            }
        }

        private void DetachWindow()
        {
            var liveForeign = ForeignWindowGone ? null : foreignWindow;
            var error = TryCleanup(null, ReturnForeignPanels);
            if (Window != null && ReferenceEquals(Faucet.contentWindow, Window))
                error = TryCleanup(error, () => Faucet.SetContentWindow(liveForeign));
            if (error != null)
                ExceptionDispatchInfo.Capture(error).Throw();
        }

        private void ReturnForeignPanels()
        {
            if (foreignWindow == null)
                return;
            ReleaseForeignPanels();
            if (LiveContentWindow(Window) != null)
                ArrangePanels();
        }

        private void ReleaseForeignPanels()
        {
            if (WindowAlive(foreignWindow))
            {
                MakeRoomForEarlierPanels();
                foreach (var panel in foreignPanels)
                {
                    RemoveGuestFromRows(panel);
                    if (CanReturnPanel(panel) && !foreignRow.Panels.Contains(panel))
                        foreignRow.Add(panel);
                }
                RefreshLayout(foreignWindow);
            }
            else
            {
                foreach (var panel in foreignPanels)
                    if (!rejectedGuests.Contains(panel))
                        FaucetRuntime.GuardWindowHandover("destroying panel from a closed faucet window",
                            () => DestroyForeignPanel(panel));
            }
            ForgetForeignWindow();
            ForgetReturnedGuests();
        }

        private void MakeRoomForEarlierPanels()
        {
            if (rejectedGuests.Count == 0)
                return;
            // A guest returned during layout may be ahead of panels that used to precede it.
            bool returningEarlierPanel = false;
            foreach (var panel in foreignPanels)
            {
                if (!foreignRow.Panels.Contains(panel))
                    returningEarlierPanel |= CanReturnPanel(panel);
                else if (returningEarlierPanel && rejectedGuests.Contains(panel)
                    && TryGetPanelParent(panel, out var parent) && ReferenceEquals(parent, foreignRow))
                    RequireDetach(foreignRow.Detach(panel));
            }
        }

        private void HoldForeignWindow(PixelWindow window, MachineryPanelRow row, MachineryPanel[] panels)
        {
            foreignWindow = window;
            foreignRow = row;
            foreignPanels = panels;
        }

        private void ForgetForeignWindow()
        {
            foreignWindow = null;
            foreignRow = null;
            foreignPanels = null;
        }

        private void ForgetReturnedGuests()
        {
            // Keep recognising a rejected panel that a failed return left in one of our stacks.
            if (rejectedGuests.Count != 0)
                rejectedGuests.RemoveWhere(panel =>
                    !firstRow.elements.Contains(panel) && !secondRow.elements.Contains(panel));
        }

        private void DestroyForeignPanel(MachineryPanel panel)
        {
            var error = TryCleanup(null, () => RemoveGuestFromRows(panel));
            if (!foreignRow.Panels.Contains(panel) && CanReturnPanel(panel))
                error = TryCleanup(error, () =>
                {
                    DestroyPanel(panel);
                    // Unity defers destruction until frame end. Clear any entry that a failed detach left behind.
                    ((List<PixelElement>)firstRow.elements).Remove(panel);
                    ((List<PixelElement>)secondRow.elements).Remove(panel);
                });
            if (error != null)
                ExceptionDispatchInfo.Capture(error).Throw();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryGetPanelParent(MachineryPanel panel, out PixelElement parent)
        {
            var handler = panel.handler;
            parent = handler == null ? null : handler.parent?.FindParentElement<PixelElement>();
            return handler != null;
        }

        private bool IsOwnRow(PixelElement parent) => ReferenceEquals(parent, firstRow)
            || ReferenceEquals(parent, secondRow);

        private bool CanReturnPanel(MachineryPanel panel)
        {
            if (!TryGetPanelParent(panel, out var parent))
                return false;
            if (parent == null || IsOwnRow(parent))
                return true;
            if (!ReferenceEquals(parent, foreignRow))
                ReportMovedPanel();
            return false;
        }

        private static void ReportMovedPanel() =>
            FaucetMod.ReportOnce("A borrowed faucet panel has moved to another row; leaving it there.");

        private bool IsGuestPanel(MachineryPanel panel) =>
            rejectedGuests.Contains(panel) || (foreignPanels != null && Array.IndexOf(foreignPanels, panel) >= 0);

        private IEnumerable<(string Key, MachineryPanel Panel, bool Detached)> VisibleGuestPanels()
        {
            if (foreignPanels == null)
                yield break;
            for (int i = 0; i < foreignPanels.Length; i++)
            {
                var panel = foreignPanels[i];
                if (rejectedGuests.Contains(panel) || !TryGetPanelParent(panel, out var parent))
                    continue;
                if (parent == null || IsOwnRow(parent))
                    yield return ("guest_" + i, panel, parent == null);
                else if (!ReferenceEquals(parent, foreignRow))
                    ReportMovedPanel();
            }
        }

        private void RejectGuestPanel(MachineryPanel panel, Exception error)
        {
            rejectedGuests.Add(panel);
            error = TryCleanup(error, () =>
            {
                if (foreignWindow == null || ForeignWindowGone || foreignRow.Panels.Contains(panel)
                    || !CanReturnPanel(panel))
                    return;
                // Adding to the live owner also re-parents a guest that our stack could not detach.
                foreignRow.Add(panel);
                RefreshLayout(foreignWindow);
            });
            error = TryCleanup(error, () => RemoveGuestFromRows(panel));
            FaucetMod.WindowHandoverFault("placing a borrowed faucet panel", error);
        }

        private void RemoveGuestFromRows(MachineryPanel panel)
        {
            if (firstRow.elements.Contains(panel))
                DetachGuestPanel(firstRow, panel);
            if (secondRow.elements.Contains(panel))
                DetachGuestPanel(secondRow, panel);
        }

        private static void DetachGuestPanel(MachineryStack row, MachineryPanel panel)
        {
            if (TryGetPanelParent(panel, out var parent) && ReferenceEquals(parent, row))
            {
                row.Detach(panel);
                if (!row.elements.Contains(panel))
                    return;
                RequireDetach(!TryGetPanelParent(panel, out parent) || !ReferenceEquals(parent, row));
            }
            // A stale list entry has no renderer here to detach. Relayout validates the stack afterwards.
            ((List<PixelElement>)row.elements).Remove(panel);
        }

        private static void RequireDetach(bool detached)
        {
            if (!detached)
                throw new InvalidOperationException("A faucet panel could not leave its window.");
        }

        private static void RefreshLayout(PixelWindow window)
        {
            window.RelinkStorage();
            window.Validate();
        }
    }
}

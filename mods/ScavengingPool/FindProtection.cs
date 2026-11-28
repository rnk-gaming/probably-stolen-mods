using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace ScavengingPool
{
    // Game placement adapters. Shape checks and delegate binding live in FindProtectionShape.cs.
    internal static partial class FindProtection
    {
        private static Action<GameItem> markFound;
        private static Func<bool> canSearch;
        private static readonly Action enable = EnableProtection;
        private static readonly Action disable = DisableProtection;

        internal static void Enable() => Pool.Guard("enabling find protection", enable);

        private static void EnableProtection()
        {
            HeldFinds.Reset();
            if (Fits())
                Subscribe();
        }

        internal static void Disable()
        {
            try
            {
                Pool.Guard("disabling find protection", disable);
            }
            finally
            {
                HeldFinds.Disable();
            }
        }

        private static void DisableProtection()
        {
            if (Fits())
                Unsubscribe();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Subscribe()
        {
            ModHook.OnGameLoadedEarly -= HeldFinds.Reset;
            ModHook.OnGameLoadedEarly += HeldFinds.Reset;
            ModHook.OnNewGameStarted -= HeldFinds.NewGame;
            ModHook.OnNewGameStarted += HeldFinds.NewGame;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Unsubscribe()
        {
            ModHook.OnGameLoadedEarly -= HeldFinds.Reset;
            ModHook.OnNewGameStarted -= HeldFinds.NewGame;
        }

        internal static object Context() => PlayerStore.HasInstance ? EmporiumEntry.Instance : null;

        internal static void Ground(object item) =>
            GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, (GameItem)item);

        internal static void Backpack(object item)
        {
            var bag = EmporiumEntry.Instance.afterhourPocketSlotInvBackpack?.childItem;
            if (bag != null && !ReferenceEquals(bag, item))
                GraphUtils.TryAcceptAll(bag, (GameItem)item);
        }

        internal static void Pocket(object item)
        {
            var entry = EmporiumEntry.Instance;
            // The game exposes two fixed pockets. Keep left-to-right order without an array per find.
            var left = entry.afterhourPocketSlotInvLeft;
            var right = entry.afterhourPocketSlotInvRight;
            if (HeldFinds.Unplaced(item))
                TryPocket(left, item);
            if (HeldFinds.Unplaced(item))
                TryPocket(right, item);
        }

        private static void TryPocket(GameSlotInventory slot, object item)
        {
            if (slot != null && slot.childItem == null)
                GraphUtils.TryAcceptAll(slot, (GameItem)item);
        }

        internal static void Mark(object item)
        {
            // Reuse the game's identifier and parent checks, including its two matching flags.
            // Bound delegates preserve the original exception without reflection wrappers.
            if (((GameItem)item).parentInventory != null)
                markFound((GameItem)item);
        }

        internal static bool CanSearch() => canSearch();
        internal static string WaitingText() => TextTable.Get(TextKeys.NoticeFindWaiting);
        internal static void Notice() => StoreUIManager.Instance.Notify(WaitingText());
    }
}

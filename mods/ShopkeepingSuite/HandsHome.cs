using System;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class HandsHome
    {
        internal const string SaveBlock = SuiteMod.Id + ".hands";
        internal static Func<bool> AtHome = () => MapUIManager.Instance != null && !MapUIManager.Instance.IsOutside
        && !MapUIManager.Instance.IsInTransit && EmporiumEntry.Instance != null;
        internal static Func<int, GameItem> Read = slot =>
        {
            EmporiumEntry home = EmporiumEntry.Instance;
            GameSlotInventory inventory = slot == 0 ? home.afterhourPocketSlotInvLeft : slot == 1
                ? home.afterhourPocketSlotInvRight : home.afterhourPocketSlotInvBackpack;
            return inventory?.childItem;
        };
        internal static Func<GameItem, string> Name = item => item.GetDisplayName(false);
        internal static Func<GameItem, int> Count = item => item.unitCount;
        internal static Func<int, GameItem, int> Place = (root, item) =>
        {
            EmporiumEntry home = EmporiumEntry.Instance;
            GraphNodeStorage inventory = root == 0 ? home.backInvinvElement : root == 1 ? home.invElement
                : home.showcaseElement;
            return inventory == null ? item.unitCount : GraphUtils.TryAcceptAll(inventory, item, -1);
        };
        private static readonly HandsRules rules = new HandsRules();
        private static readonly MiddaySaveHold hold = SuiteMod.SaveHold(SaveBlock, TextKeys.HandsSaveWait,
            TextKeys.HandsSaveRelease);
        private static float nextPoll = float.NegativeInfinity;
        internal static void Returned(string location)
        {
            rules.Reset();
            // The late return hook runs after the game has moved goods from the outing slots.
            RecoverAll(beforeSave: false, onReturn: true);
        }

        internal static void Poll() => RecoverAll(beforeSave: false);

        internal static void BeforeSave() => RecoverAll(beforeSave: true);

        private static void RecoverAll(bool beforeSave, bool onReturn = false)
        {
            try
            {
                if (!Settings.On("enabled") || !Settings.On("hands_home") || !SuiteRuntime.HasRun() || !AtHome())
                {
                    Reset();
                    return;
                }

                float now = SuiteRuntime.Clock();
                hold.Tick(now);
                bool immediate = beforeSave || onReturn;
                if (!immediate && now < nextPoll)
                    return;
                nextPoll = now + 1;
                bool waiting = false;
                for (int slot = 0; slot < 3; slot++)
                    waiting |= Recover(slot, now, immediate);
                hold.Healthy();
                if (!waiting)
                    hold.Reset();
                else if (!beforeSave && SuiteRuntime.Running)
                    hold.Start(now);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("hands at home", error);
                hold.Failed();
            }
        }

        private static bool Recover(int slot, float now, bool immediate)
        {
            GameItem item = Read(slot);
            bool ready = rules.Observe(slot, item, item == null ? null : ReadName(item), now);
            if (!rules.Pending(slot))
                return false;
            if (!ready && !immediate)
                return Count(item) > 0;
            int before = Count(item), left = before;
            if (before <= 0)
                return false;
            GameItem remaining = item;
            for (int root = 0; root < 3 && left > 0 && ReferenceEquals(remaining, item); root++)
            {
                left = Place(root, item);
                remaining = Read(slot);
            }
            if (!ReferenceEquals(remaining, item))
                left = 0;
            string notice = rules.Result(slot, left, before, now);
            if (notice != null)
                SuiteMod.Guard("showing an outing recovery notice",
                    () => ReputationFeed.Notify(TextTable.Get(notice, rules.Name(slot)), "default"));
            return left > 0 || remaining != null && !ReferenceEquals(remaining, item);
        }

        private static string ReadName(GameItem item)
        {
            try
            {
                string name = Name(item);
                if (!string.IsNullOrWhiteSpace(name))
                    return name;
                throw new InvalidOperationException("the item name is empty");
            }
            catch (Exception error)
            {
                SuiteMod.Fault("reading hand item name", error);
            }

            return TextTable.Get(TextKeys.HandsItem);
        }

        internal static void Reset()
        {
            try
            {
                rules.Reset();
                nextPoll = float.NegativeInfinity;
                hold.Reset();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("resetting hands at home", error);
            }
        }

        internal static void SettingsChanged()
        {
            try
            {
                if (!Settings.On("enabled") || !Settings.On("hands_home"))
                    Reset();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("hands setting", error);
            }
        }
    }
}

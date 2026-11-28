using System;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class HandsHome
    {
        internal static Func<bool> AtHome = () => MapUIManager.Instance != null && !MapUIManager.Instance.IsOutside
        && EmporiumEntry.Instance != null;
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
        private static float nextPoll = float.NegativeInfinity;
        internal static void Poll()
        {
            try
            {
                if (!Settings.On("enabled") || !Settings.On("hands_home") || !SuiteRuntime.HasRun() || !AtHome())
                {
                    Reset();
                    return;
                }

                float now = SuiteRuntime.Clock();
                if (now < nextPoll)
                    return;
                nextPoll = now + 1;
                for (int slot = 0; slot < 3; slot++)
                {
                    GameItem item = Read(slot);
                    int action = rules.Observe(slot, item, item == null ? null : ReadName(item), true, now);
                    if (action == 0)
                        continue;
                    int before = action == 2 ? 1 : Count(item), left = before;
                    if (action == 1 && before > 0)
                        for (int root = 0; root < 3 && left > 0; root++)
                            left = Place(root, item);
                    string notice = rules.Result(slot, left, before, now);
                    if (notice != null)
                        ReputationFeed.Notify(TextTable.Get(notice, rules.Name(slot)), "default");
                }
            }
            catch (Exception error)
            {
                SuiteMod.Fault("hands at home", error);
            }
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

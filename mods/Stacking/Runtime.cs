using System;

namespace Stacking
{
    internal enum StackMode
    {
        Pending, Own, Economy, Blocked
    }

    internal static class Runtime
    {
        internal static StackMode Mode;
        internal static bool NightRun;
        internal static void ReadNightRun() => NightRun = ModHelper.IsModRunning("nightrun");
        internal static bool Own => Bridge.Active && Mode == StackMode.Own && GameShape.Ready;
        internal static Func<string, string> Items = key =>
            StackingMod.ItemLists.TryGetValue(key, out ConfigEntry<string> entry) ? entry.Value : "";
        internal static Action<GameItem> Redraw = ItemAccess.Redraw;
        internal static Func<GameInventory, bool> ShopGrid = inventory =>
        {
            EmporiumEntry shop = EmporiumEntry.Instance;
            return shop != null && (ReferenceEquals(inventory, shop.invElement)
                || ReferenceEquals(inventory, shop.backInvinvElement)
                || ReferenceEquals(inventory, shop.backInvinvElementCounter)
                || ReferenceEquals(inventory, shop.frontInvinvElement)
                || ReferenceEquals(inventory, shop.showcaseElement)
                || ReferenceEquals(inventory, shop.afterhourInventory));
        };

        // Assets are loaded only after every mod has started. Never select the own
        // engine during local-mod discovery, before Workshop mods can be running.
        internal static void Start()
        {
            if (!Bridge.Active || Mode != StackMode.Pending)
                return;
            Mode = StackMode.Blocked;
            try
            {
                ReadNightRun();
                SortQuality.TryInstall();
                Bridge.TryInstall();
                Mode = Decide(Bridge.Running(), Bridge.Installed, GameShape.Ready);
                UpgradeDropTargets.Install();
                BackpackUpgrade.Install();
                PackedMaterials.TryInstall();
                if (Mode == StackMode.Own || PackedMaterials.Installed)
                    MiddaySave.Install();
                Bridge.InstallPackedUsable();
                Bridge.InstallGourds();
                if (Mode != StackMode.Blocked)
                {
                    WeaponStacks.Install();
                    Bridge.InstallWeapons();
                    TooltipValue.TryInstall();
                    SplitLook.TryInstall();
                    SortMerge.TryInstall();
                }
                EconomySwitchGuard.TryInstall();
                ConfirmationGuard.TryInstall();
                ShowcaseGuard.TryInstall();
                ShowcaseCountGuard.TryInstall();
                VarietyGuard.TryInstall();
                RequestGuard.TryInstall();
                BarterGuard.TryInstall();
                if (Mode != StackMode.Blocked)
                {
                    KeycardAbsorption.TryInstall();
                    UnitSites.TryInstall();
                    UnitSites.InstallQuests();
                }
                Bridge.Report("mode", Mode == StackMode.Own
                    ? "using Stacking's own engine. ItemStacks must be switched off."
                    : Mode == StackMode.Economy
                        ? "using Station Economy; Stacking's own engine is inactive. ItemStacks must be switched off."
                        : "stacking is inactive: Station Economy or the game has an unexpected shape. "
                            + "ItemStacks must be switched off.");
            }
            catch (Exception error) { Bridge.Fault("choosing the stacking mode", error); }
            finally { ForeignStackValue.Reset(); }
        }

        internal static StackMode Decide(bool economyRunning, bool economyFits, bool gameFits) =>
            economyRunning ? (economyFits ? StackMode.Economy : StackMode.Blocked)
                : (gameFits ? StackMode.Own : StackMode.Blocked);
    }
}

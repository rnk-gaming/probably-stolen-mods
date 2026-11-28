using System;

namespace Perks
{
    internal static class Night
    {
        internal static Func<bool> HasGoods = () => ShowcaseHelper.HasMerchandise();
        internal static Action<string> Log = text => PlayerStore.Instance.AddNightLog(text);
        internal static void Closed()
        {
            Runtime.Guard("night outings", () =>
            {
                // The shutter has already reset the game's allowance before this late hook.
                if (Runtime.Active("night_owl"))
                    PlayerStore.Instance.visitLeftTonight = Rules.Visits(PlayerStore.Instance.visitLeftTonight);
            });
        }

        internal static void Services()
        {
            Runtime.Guard("nightly services", () =>
            {
                if (!Runtime.Active("steep_overheads"))
                    return;
                int extra = 0;
                foreach (StoreService service in PlayerStore.Instance.storeService)
                    if (service != null && service.unlocked && service.isUsing && IsService(service.id))
                        extra = checked(extra + Rules.Service(service.cost));
                if (extra <= 0)
                    return;
                int cash = checked(Runtime.Cash() - extra);
                Runtime.SetCash(cash);
                Log(LocalMods.TextTable.Get(TextKeys.NightOverheads, extra));
            });
        }

        internal static bool IsService(string id) => Rules.IsService(id);
    }

    internal static class SleeperPatch
    {
        internal static void Postfix(ref bool __result)
        {
            try
            {
                if (Runtime.Active("night_owl"))
                    __result = true;
            }
            catch (Exception error) { Runtime.Fault("short sleep", error); }
        }
    }
}

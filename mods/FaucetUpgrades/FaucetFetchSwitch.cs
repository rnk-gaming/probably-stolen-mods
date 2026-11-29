using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private MachineryRadioButton fetchSwitch;
        private bool syncingFetch;
        internal static bool? PendingFetchOption;

        internal static void FetchOptionChanged(bool value)
        {
            if (FaucetRuntime.Current == null)
                PendingFetchOption = value;
            else
                FaucetRuntime.Current.SetFetch(value);
        }

        private MachineryRadioButton FetchSwitch()
        {
            fetchSwitch = new MachineryRadioButton(TextTable.Get(TextKeys.ButtonFetchSpares),
                Record.State?.Fetch == true,
                value => FaucetRuntime.Guard("faucet fetch switch", () => SetFetch(value)));
            fetchSwitch.SetDescription(TextTable.Get(TextKeys.OptionFetchSparesDesc));
            return fetchSwitch;
        }

        internal void SetFetch(bool value)
        {
            if (syncingFetch)
                return;
            PendingFetchOption = value;
            SyncFetch();
            Refresh();
        }

        private void SyncFetch()
        {
            if (syncingFetch || !RunAvailable || !Record.Ready || Record.Frozen || Record.State == null)
                return;
            syncingFetch = true;
            try
            {
                if (PendingFetchOption.HasValue)
                {
                    Record.State.Fetch = PendingFetchOption.Value;
                    PendingFetchOption = null;
                }
                fetchSwitch?.SetOn(Record.State.Fetch, false);
                if (FaucetMod.FetchSpares != null && FaucetMod.FetchSpares.Value != Record.State.Fetch)
                    FaucetMod.FetchSpares.Set(Record.State.Fetch);
            }
            finally
            {
                syncingFetch = false;
            }
        }
    }
}

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace FaucetUpgrades
{
    internal static partial class FaucetRuntime
    {
        internal const string Owner = "mod.rnk.faucet-upgrades";
        internal static Func<string, bool> ModRunning = ModHelper.IsModRunning;
        internal static Func<bool> Setting = () => FaucetMod.Enabled?.Value == true;
        internal static Func<GameItem> Fixture = () => EmporiumEntry.Instance?.faucet;
        internal static Action<FaucetSession> Build = session => session.Attach();
        internal static Action<GameItem> Tooltip = FaucetText.Restore;
        internal static Func<bool> HasStore = () => PlayerStore.HasInstance;
        internal static Func<bool> TapUnlocked = EmporiumEntry.IsWaterTapUnlocked;
        internal static bool Active, LoadComplete, StandingAside;
        internal static bool Running => Active && !StandingAside && !ModRunning("faucet_filter");
        // Attach refreshes the conflict decision after all mods start. Stacking only needs that cached decision.
        internal static bool SlotsRunning => Active && !StandingAside;
        internal static FaucetSession Current;
        internal static object Token = new object();
        private static bool conflictReported;
        private static bool started, tooltipsSubscribed;
        private static ConditionalWeakTable<GameItem, FaucetSession> windows =
            new ConditionalWeakTable<GameItem, FaucetSession>();

        internal static void Remember(FaucetSession session)
        {
            windows.Remove(session.Faucet);
            windows.Add(session.Faucet, session);
        }

        private static readonly Action<string, Exception> fault = FaucetMod.Fault;

        internal static void Guard(string where, Action action) => LocalMods.FaultGuard.Run(where, action, fault);

        // Carry callback arguments without allocating a closure on tooltip and inventory paths.
        internal static void Guard<T>(string where, T value, Action<T> action) =>
            LocalMods.FaultGuard.Run(where, value, action, fault);

        internal static void Conflict()
        {
            if (conflictReported)
                return;
            conflictReported = true;
            FaucetMod.Log("[Faucet Upgrades] faucet_filter is running; our window is detached and our faucet patches "
                + "stand idle; durability mending remains controlled by mend_durability.");
        }

        private static bool CheckConflict()
        {
            StandingAside = ModRunning("faucet_filter");
            if (!StandingAside)
                return false;
            var previous = Current;
            Current = null;
            TapTargetPatch.Clear();
            Guard("saving faucet before standing aside", () => previous?.Save());
            Guard("detaching conflicting faucet", () => previous?.Detach());
            Conflict();
            return true;
        }

        internal static void Enable()
        {
            Guard("starting faucet", () =>
            {
                if (started)
                    return;
                DurabilityMending.Enable();
                try
                {
                    // The loader owns PatchAll; a second registration would share Harmony's __state.
                    // Load callbacks must also run when only independent durability mending is available.
                    Subscribe();
                    started = true;
                }
                catch
                {
                    Unsubscribe();
                    throw;
                }
                if (!FaucetShapes.Fits())
                    throw new InvalidOperationException("Game shape differs; no faucet patches installed. "
                        + "Durability mending has its own shape check.");
                Active = true;
                if (CheckConflict())
                    return;
                FaucetMod.Log("[Faucet Upgrades] 0.3.0: levels 1 to 4 ready; research waits for a loaded game.");
                if (LoadComplete)
                    Attach();
            });
        }

        internal static void Disable()
        {
            Guard("stopping faucet research", FaucetResearch.Disable);
            Active = false;
            LocalMods.CompactedMaterial.Uninstall();
            started = false;
            DurabilityMending.Active = false;
            Guard("saving stopped faucet", () => Current?.Save());
            Guard("detaching stopped faucet", () => Current?.Detach());
            FaucetSession.PendingFetchOption = null;
            Current = null;
            StandingAside = false;
            TapTargetPatch.Clear();
            Guard("unsubscribing faucet", Unsubscribe);
            Guard("removing faucet patches", () => new Harmony(Owner).UnpatchAll(Owner));
        }

        private static void Subscribe()
        {
            ModHook.OnGameLoadedInit += Loading;
            ModHook.OnGameLoadedLate += Loaded;
            ModHook.OnNewGameStarted += NewGame;
            ModHook.OnNetworkUpgradeUnlocked += Unlocked;
            ModHook.OnLeavingStoreEarly += Leaving;
            ModHook.OnGoingSleepLate += Night;
            if (FaucetShapes.TooltipFits())
                Guard("subscribing faucet tooltips", SubscribeTooltips);
            // Notes subscribed first; inspect its committed receipt after its placement/rollback callback.
            ModHook.OnShutterOpenedLate += SaveNoticeCompleted;
        }

        private static void Unsubscribe()
        {
            ModHook.OnGameLoadedInit -= Loading;
            ModHook.OnGameLoadedLate -= Loaded;
            ModHook.OnNewGameStarted -= NewGame;
            ModHook.OnNetworkUpgradeUnlocked -= Unlocked;
            ModHook.OnLeavingStoreEarly -= Leaving;
            ModHook.OnGoingSleepLate -= Night;
            if (tooltipsSubscribed)
                Guard("unsubscribing faucet tooltips", UnsubscribeTooltips);
            ModHook.OnShutterOpenedLate -= SaveNoticeCompleted;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SubscribeTooltips()
        {
            tooltipsSubscribed = true;
            ModHook.OnCreateTooltipLate += FaucetText.FabricTooltip;
            ModHook.OnCreateTooltipEarly += FaucetText.BeginTooltip;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UnsubscribeTooltips()
        {
            ModHook.OnCreateTooltipLate -= FaucetText.FabricTooltip;
            ModHook.OnCreateTooltipEarly -= FaucetText.BeginTooltip;
            tooltipsSubscribed = false;
        }

        internal static void Loading()
        {
            var previous = Current;
            Current = null;
            Token = new object();
            LoadComplete = false;
            // A switch click meant for the save being left must not reach the next one.
            FaucetSession.PendingFetchOption = null;
            TapTargetPatch.Clear();
            FaucetMod.ResetFaults();
            ResetSaveNotice();
            DurabilityMending.Reset();
            Guard("resetting faucet windows", ResetWindows);
            Guard("resetting faucet tooltip items", ResetTooltipItems);
            Guard("resetting faucet slot protection", ResetSlotProtection);
            // The game has already destroyed the old scene before this callback.
            Guard("starting faucet load", () => previous?.ForgetScene());
        }

        // Keep runtime member resolution within each guard, including on Unity's older Mono.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ResetWindows() => windows = new ConditionalWeakTable<GameItem, FaucetSession>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ResetTooltipItems() => FaucetText.Reset();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ResetSlotProtection() => SlotProtection.Reset();

        internal static void Loaded()
        {
            LoadComplete = true;
            if (Active && !ModRunning("faucet_filter"))
                FaucetResearch.Ensure();
            Guard("finishing faucet load", Attach);
            DurabilityMending.AfterLoad();
        }

        internal static void NewGame(string ignored)
        {
            Loading();
            Loaded();
        }

        internal static void Unlocked(string id)
        {
            if (id == "GUTTERFLOW_TAP" || id == "RUSTWATER_TAP")
            {
                Guard("tap research", () =>
                {
                    Attach();
                    Current?.Refresh();
                });
            }
            if (id?.StartsWith(FaucetMod.Id + ".level", StringComparison.Ordinal) == true)
                Guard("faucet research", () =>
                {
                    Current?.Refresh();
                    Current?.RefreshUpgradeTooltip();
                });
        }

        internal static void WaterChanged() => Guard("faucet water switch", () =>
        {
            if (!Running || Current == null)
                return;
            Tooltip(Current.Faucet);
            Current.Refresh();
        });

        internal static void Leaving() => Guard("leaving faucet", () => Current?.Hide());
        internal static void Night() => Guard("faucet night", () =>
        {
            Current?.Hide();
            if (Running)
                Current?.Night();
        });

        internal static void Attach()
        {
            if (!HasStore())
            {
                LoadComplete = false;
                return;
            }
            if (!Active || CheckConflict() || !LoadComplete)
                return;
            FaucetResearch.Ensure();
            var faucet = Fixture();
            if (faucet == null)
                return;
            if (Current != null && !ReferenceEquals(Current.Faucet, faucet))
            {
                Current.Detach();
                Current = null;
                Token = new object();
                TapTargetPatch.Clear();
            }
            if (FaucetSession.Destroyed(faucet) || !TapUnlocked())
                return;
            if (Current == null && !RestoreWindow(faucet))
                CreateSession(faucet);
            Tooltip(faucet);
        }

        private static bool RestoreWindow(GameItem faucet)
        {
            if (!windows.TryGetValue(faucet, out var known))
                return false;
            if (known.SceneGone)
            {
                known.ForgetScene();
                windows.Remove(faucet);
                return false;
            }
            if (ReferenceEquals(known.Token, Token) && !known.Broken)
            {
                if (faucet.contentWindow != null && !ReferenceEquals(faucet.contentWindow, known.Window))
                    throw new InvalidOperationException(
                        "The faucet now has a foreign content window; leaving it alone.");
                Current = known;
                if (known.Window != null)
                    faucet.SetContentWindow(known.Window);
                return true;
            }
            known.Detach();
            known.Window?.Destroy();
            return false;
        }

        private static void CreateSession(GameItem faucet)
        {
            if (faucet.contentWindow != null)
                throw new InvalidOperationException(
                    "The faucet already has a foreign content window; leaving it alone.");
            var session = new FaucetSession(faucet, Token);
            // Publish before restoration, because decoding invokes slot callbacks.
            Current = session;
            try
            {
                Build(session);
            }
            catch
            {
                session.Broken = true;
                session.Hide();
                throw;
            }
        }

        internal static void BeforeSave() => Guard("saving faucet", () =>
        {
            if (!Active)
                return;
            Attach();
            Current?.Save();
        });

        internal static void TakeOut() => Guard("taking faucet items out", () => Current?.TakeOut());
    }
}

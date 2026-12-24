using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal const int FaucetUniqueId = -27101;
        // IsDestroyed reads the managed flag and uses Unity's null test on the render handle.
        // Hidden windows and an absent store do not mean the faucet itself has been destroyed.
        internal static Func<GameItem, bool> Destroyed =
            item => item is GameItemElement element && element.IsDestroyed();
        internal bool SceneGone => Destroyed(Faucet);
        internal readonly GameItem Faucet;
        internal readonly object Token;
        internal readonly SaveRecord<FaucetState> Record = FaucetState.Record(FaucetMod.Fault);
        internal readonly SlotArchive Archive = new SlotArchive
        {
            Encode = GameAccess.Encode,
            Decode = GameAccess.Decode,
            Place = GameAccess.Place
        };
        internal PixelWindow Window;
        internal bool Broken;
        private bool mutating, noRoom, saveFailed;
        private decimal prefilterCarry;
        private readonly Dictionary<string, decimal> filterCarries = new Dictionary<string, decimal>();
        private readonly FaucetPictures pictures;

        internal FaucetSession(GameItem faucet, object token)
        {
            Faucet = faucet;
            Token = token;
            pictures = new FaucetPictures(faucet);
            Record.LoadFinished = () => FaucetRuntime.LoadComplete && ReferenceEquals(Token, FaucetRuntime.Token);
            Record.BeginRun(token);
            Archive.Place = port => ReferenceEquals(Token, FaucetRuntime.Token)
                && ReferenceEquals(FaucetRuntime.Current, this) && GameAccess.Place(port);
        }

        private bool RunAvailable => Record.HasInstance() && Record.LoadFinished()
            && ReferenceEquals(FaucetRuntime.Fixture(), Faucet);
        internal bool HasArchive => Record.Ready && !Record.Frozen;
        internal bool ArchiveExpired => SceneGone || !ReferenceEquals(Token, FaucetRuntime.Token)
            || !ReferenceEquals(FaucetRuntime.Fixture(), Faucet);
        internal bool Ready => RunAvailable && !Broken && !saveFailed && !Archive.FailedCapture
            && Record.Ready && !Record.Frozen && !Record.WriteFailed
            && Record.State != null && !Record.State.HasInvalidEntries
            && Record.State.Level >= 1 && Record.State.Level <= Levels.HighestBuilt
            && FaucetRuntime.Running && FaucetRuntime.LoadComplete
            && ReferenceEquals(Token, FaucetRuntime.Token) && FaucetRuntime.Setting();
        private bool TanksAvailable => RunAvailable && Record.Ready && !Record.Frozen
            && FaucetRuntime.Running && ReferenceEquals(Token, FaucetRuntime.Token);

        private void RestoreSlots()
        {
            Archive.Restore(Record.State);
            RestorePrefilterCarry();
            if (Window != null)
                RedrawSlots();
        }

        private void RestorePrefilterCarry()
        {
            if (Record.State?.Slots.TryGetValue("prefilter", out var saved) == true && !saved.Blocked)
                prefilterCarry = saved.WearCarry;
            foreach (var slot in SlotLayout.All)
                if (slot.Key.StartsWith("filter_", StringComparison.Ordinal)
                    && Record.State?.Slots.TryGetValue(slot.Key, out saved) == true && !saved.Blocked)
                    filterCarries[slot.Key] = saved.WearCarry;
        }

        internal void RetryRead()
        {
            if (!RunAvailable || Record.Ready && !Record.Frozen)
                return;
            // BeginRun ignores the same token. Reset through null to retry without changing load identity.
            Record.BeginRun(null);
            Record.BeginRun(Token);
            if (Record.ReadRun(Token))
                RestoreSlots();
            Refresh();
        }

        private void SaveFailed()
        {
            saveFailed = true;
            FaucetRuntime.SaveFault();
        }

        internal bool Save(bool stopping = false)
        {
            // Do not capture, write or refresh widgets belonging to a scene the game has removed.
            if (SceneGone)
                return false;
            if (!RunAvailable || !ReferenceEquals(Token, FaucetRuntime.Token) || !HasArchive || mutating)
            {
                Refresh();
                return false;
            }
            // The item directory can go away before the faucet scene during shutdown.
            if (stopping && !GameAccess.SaveBagAvailable())
                return false;
            mutating = true;
            try
            {
                if (!Archive.Capture(Record.State))
                {
                    SaveFailed();
                    return false;
                }
                if (Record.State.Slots.TryGetValue("prefilter", out var saved)
                    && (!saved.Blocked || Archive.Ports["prefilter"].AttachmentFailed))
                    saved.WearCarry = prefilterCarry;
                foreach (var pair in filterCarries)
                    if (Record.State.Slots.TryGetValue(pair.Key, out saved)
                        && (!saved.Blocked || Archive.Ports[pair.Key].AttachmentFailed))
                        saved.WearCarry = pair.Value;
                FaucetRuntime.Guard("relinking faucet slots after capture", () => Window?.RelinkStorage());
                bool written = Record.WriteRun(Token);
                saveFailed = !written;
                if (!written)
                    FaucetRuntime.SaveFault();
                else
                    FaucetRuntime.SaveSucceeded();
                return written;
            }
            catch
            {
                SaveFailed();
                throw;
            }
            finally
            {
                mutating = false;
                FaucetRuntime.Guard("refreshing faucet after capture", () =>
                {
                    Refresh();
                    if (Window != null)
                        RedrawSlots();
                });
            }
        }

        internal void TakeOut()
        {
            if (!RunAvailable || !Record.Ready || Record.Frozen || mutating
                || !ReferenceEquals(Token, FaucetRuntime.Token))
                return;
            mutating = true;
            try
            {
                Archive.TakeOut(Record.State);
                if (Archive.Ports.TryGetValue("prefilter", out var filter) && filter.Read() == null)
                    prefilterCarry = 0;
                noRoom = Archive.Ports.Values.Any(p => p.Read() != null);
                Window?.RelinkStorage();
            }
            finally
            {
                mutating = false;
                Refresh();
            }
        }
    }
}

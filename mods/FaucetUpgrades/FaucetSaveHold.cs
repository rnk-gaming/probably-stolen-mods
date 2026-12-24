using System;
using LocalMods;
using UnityEngine;

namespace FaucetUpgrades
{
    internal static partial class FaucetRuntime
    {
        internal static Func<float> SaveClock = () => Time.unscaledTime;
        internal static Action<string> NotifySave = message => ReputationUIManager.Instance?.Notify(message, "default");
        private static readonly MiddaySaveHold saveHold = new MiddaySaveHold(FaucetMod.Id, TextKeys.SaveWait,
            TextKeys.SaveRelease, message => NotifySave(message), FaucetMod.Fault);
        private static float nextSaveRetry = float.NegativeInfinity;

        private static void ClearSaveHold()
        {
            saveHold.Reset();
            nextSaveRetry = float.NegativeInfinity;
        }

        internal static void BeforeSave()
        {
            if (!Active)
                return;
            Guard("attaching faucet before saving", Attach);
            Guard("preparing faucet save", CaptureForSave);
        }

        internal static void TickSave()
        {
            if (!saveHold.Blocked)
                return;
            try
            {
                RetrySave(SaveClock());
            }
            catch (Exception error)
            {
                FaucetMod.Fault("retrying faucet save", error);
                saveHold.Failed();
            }
        }

        internal static void RetrySave(float now)
        {
            saveHold.Tick(now);
            if (saveHold.Blocked && now >= nextSaveRetry)
                CaptureForSave();
        }

        private static void CaptureForSave()
        {
            FaucetSession session = Current;
            // An unreadable record has no live archive to capture and must remain untouched.
            if (!Active || !LoadComplete || StandingAside || session?.HasArchive != true || session.ArchiveExpired)
            {
                ClearSaveHold();
                return;
            }
            try
            {
                if (session.Save())
                {
                    ClearSaveHold();
                    return;
                }
            }
            catch (Exception error)
            {
                FaucetMod.Fault("saving faucet slots", error);
            }

            if (!saveHold.Blocked && FaucetShapes.SaveRetryFits())
            {
                float now = SaveClock();
                saveHold.Start(now);
                nextSaveRetry = now + 5;
            }
            saveHold.Failed();
        }
    }
}

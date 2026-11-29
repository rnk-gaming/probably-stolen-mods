using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetRuntime
    {
        private static bool saveNoticePending, saveNoticeDelivered;
        private static int saveNoticeCount = -1, saveNoticeDay = -1;
        internal const string SaveNoticeKey = "save_fault_pending_v1";
        internal static Func<string> ReadSaveNotice = () => ModHelper.GetModData(FaucetMod.Id, SaveNoticeKey, "");
        internal static Action<string> WriteSaveNotice =
            value => ModHelper.SetModData(FaucetMod.Id, SaveNoticeKey, value);

        internal static void ResetSaveNotice()
        {
            saveNoticePending = false;
            saveNoticeDelivered = false;
            saveNoticeCount = saveNoticeDay = -1;
        }

        internal static void SaveFault()
        {
            saveNoticePending = true;
            // This separate key must survive a failing slot codec or state write.
            Guard("remembering faucet save fault", () => WriteSaveNotice("1"));
        }

        internal static void SaveSucceeded()
        {
            saveNoticePending = false;
            saveNoticeCount = saveNoticeDay = -1;
            Guard("clearing faucet save fault", () => WriteSaveNotice("0"));
        }

        internal static NotePlan SaveNotice(NoteContext context)
        {
            if (saveNoticeDelivered)
                return null;
            Guard("reading faucet save fault", () => saveNoticePending |= ReadSaveNotice() == "1");
            if (!saveNoticePending)
                return null;
            // Reserve one attempt per run; retain the durable flag until Notes commits its receipt.
            saveNoticeDelivered = true;
            saveNoticeCount = checked(context.Record("save_fault").Count + 1);
            saveNoticeDay = context.Day;
            return new NotePlan();
        }

        internal static void SaveNoticeCompleted()
        {
            if (saveNoticeCount < 0)
                return;
            Guard("acknowledging faucet save note", () =>
            {
                var receipts = NoteRecords.Parse(Notes.Read(FaucetMod.Id, Notes.DataKey));
                if (receipts.TryGetValue("save_fault", out var receipt)
                    && receipt.Count == saveNoticeCount && receipt.LastDay == saveNoticeDay)
                    SaveSucceeded();
            });
        }
    }
}

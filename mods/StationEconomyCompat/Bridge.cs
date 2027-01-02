using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using LocalMods;

namespace StationEconomyCompat
{
    // Partial files retain the harness's bridge seams while giving each phone patch one file.
    internal static partial class Bridge
    {
        internal static string HarmonyId = "mod.rnk.station-economy-compat";
        private static bool said;
        private static readonly HashSet<string> faulted = new HashSet<string>();
        internal static Action<string> Log = text => Debug.Log(text);
        internal static Func<Type> FindPhone = () => AccessTools.TypeByName("StationEconomy.PhoneUI");

        private static readonly Action<string, Exception> writeFault = WriteFault;
        private static readonly Action<string, Exception> fault = Fault;

        private static void WriteFault(string where, Exception error) =>
            Log("[Station Economy Compat] a fault in " + where
                + "; leaving Station Economy as it is. " + error.GetType().Name + ": " + error.Message);

        internal static void Fault(string where, Exception error) =>
            FaultGuard.Report(faulted, where, writeFault, error);

        internal static void ReportFaultOnce(ref int reported, string where, Exception error)
        {
            FaultGuard.Count(where, error);
            if (Interlocked.Exchange(ref reported, 1) != 0)
                return;
            try
            {
                Log("[Station Economy Compat] a fault in " + where + ". " + error.ToString());
            }
            catch (Exception)
            {
                // Reporting must not let a fault escape into Station Economy.
            }
        }

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);

        private static void PhoneFieldFallback(string member, Exception error)
        {
            FaultGuard.Report(faulted, "phone field binding: " + member,
                (key, fault) => Log("[Station Economy Compat] could not bind phone " + member
                    + "; using slower reflection access. " + fault.GetType().Name + ": " + fault.Message), error);
        }

        internal static void SayShape(ref bool reported, string line)
        {
            if (reported)
                return;
            reported = true;
            ReportNotes.Refused(line);
            Log(line);
        }

        internal static void RemovePatch(MethodInfo target, MethodInfo patch)
        {
            if (target != null)
                new Harmony(HarmonyId).Unpatch(target, patch);
        }

        internal static void TryInstall()
        {
            CompactedGoods.TryInstall();
            FarmStoryGoods.TryInstall();
            ShippingBoxes.TryInstall();
            FurnaceFeed.TryInstall();
            FurnaceHopper.TryInstall();
            FundedShopFounding.TryInstall();
            BulkStackUse.TryInstall();
            EnglishAdditions.TryInstall();
            PhoneEnglishLabels.TryInstall();
            PhoneReplyRoom.TryInstall();
            EnglishNames.TryInstall();
            EnglishHistory.TryInstall();
            EnglishPreviews.TryInstall();
            EnglishInitials.TryInstall();
            TryInstallFit();
            TryInstallPlace();
            TryInstallConvert();
        }

        private static void PhoneShape(string part, string member)
        {
            if (faulted.Add("phone " + part + " shape: " + member))
            {
                ReportNotes.Refused("Phone " + part + " member " + member + " has changed shape.");
                Log("[Station Economy Compat] the phone " + part + " member " + member
                    + " has changed shape; this part is left off.");
            }
        }

        internal static void InstallOrSayWhy()
        {
            TryInstall();
            try
            {
                if (!Installed && !said)
                {
                    said = true;
                    Log("[Station Economy Compat] Station Economy is not running; nothing to do.");
                }
            }
            catch (Exception) { }
        }
    }
}

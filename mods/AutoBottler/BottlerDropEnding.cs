using System;
using System.Runtime.CompilerServices;
using AutoBottler;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        private const string LogName = "[Auto Bottler]";
        private static readonly bool Sections = true;
        private static readonly ConditionalWeakTable<GameInventory, Section> sections = new();
        internal static Action<string> Log = text => UnityEngine.Debug.LogWarning(text);
        private static Action<string, Exception> LogFault => BottlerMod.Fault;
        private static bool Enabled() => BottlerMod.Enabled;
        private static long FaultCount() => 0;
        private static int PackedUnits(GameItem source) => 0;

        private sealed class Section
        {
            internal BottlerInventory Bottler;
            internal string Key;
            internal string Id => BottlerMod.ItemId + "." + Key.Substring("panel_".Length);
        }

        internal static void Track(BottlerInventory bottler)
        {
            foreach (var (key, inventory) in bottler.BodyStorages)
                if (key != null)
                    sections.Add(inventory, new Section { Bottler = bottler, Key = key });
        }

        private static void ReportAttempt(GameItem source, Drop drop)
        {
            if (drop.Inventory == null || ReferenceEquals(drop.Inventory, source.parentInventory)
                || !sections.TryGetValue(drop.Inventory, out var section))
                return;
            DropRefusals.Report(source, section, (item, destination) => SectionReason(item, drop, destination),
                destination => destination.Id, "placed in the section", LogName, Log, LogFault);
        }

        private static string SectionReason(GameItem source, Drop drop, Section section)
        {
            GameItem target = drop.Target;
            if (target != null && source.MayTarget(target) && source.CanTarget(target))
                return null;
            string reason = section.Bottler.DropReasons(source, section.Key);
            if (!string.IsNullOrEmpty(reason))
                return reason;
            return HasRoom(drop.Inventory, source) switch
            {
                Room.Available => null,
                Room.Full => "there is no room for this item in the section",
                _ when !GeneralHelper.MayOwnershipAcceptItem(source, drop.Inventory) => "the Auto Bottler is not owned",
                _ => "the section does not take this item"
            };
        }
    }
}

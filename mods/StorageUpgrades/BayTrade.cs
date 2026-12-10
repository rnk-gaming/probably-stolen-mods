using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class BayTrade
    {
        internal static bool Active;
        // The barter searches the trash item's own inventories, rather than the shop.
        internal static Func<List<GameInventory>> Trash = () =>
            Storage.OwnGrids(EmporiumEntry.Instance.trashcan.contentWindow).Cast<GameInventory>().ToList();
        internal static Func<GameInventory, IEnumerable<GameItem>> Items =
            inventory => GraphUtils.FindAllChildrenType<GameItem>(inventory);
        internal static Func<List<GameItem>> Buffer = () => PlayerStore.Instance.exchangeManager.itemsBuffer;
        private const string Owner = "mod.rnk.storage-upgrades.bay-trade";

        internal sealed class State
        {
            internal int Columns, Rows, Count;
            internal List<GameItem> Buffer;
            internal HashSet<GameItem> Existing;
        }

        internal static void Install()
        {
            Storage.Guard("bay trade patches", () =>
            {
                if (!Fits())
                    throw new InvalidOperationException("the bay trade has a different shape; no trade patch applied");
                PatchChecked();
            });
        }

        // Typed barter references and hook initialisation must stay behind the shape check,
        // including JIT compilation of this installation step.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PatchChecked()
        {
            var harmony = new Harmony(Owner);
            MethodInfo accept = acceptTarget;
            if (Harmony.GetPatchInfo(accept)?.Owners.Contains(Owner) == true)
                return;
            harmony.Patch(accept,
                prefix: new HarmonyMethod(typeof(Hooks), modern ? nameof(Hooks.TryPrefix) : nameof(Hooks.Prefix)),
                postfix: new HarmonyMethod(typeof(Hooks), modern ? nameof(Hooks.TryPostfix) : nameof(Hooks.Postfix)));
        }

        internal static void Disable()
        {
            Active = false;
            Storage.Guard("removing bay trade patches", () => new Harmony(Owner).UnpatchAll(Owner));
        }

        internal static class Hooks
        {
            internal static Func<ExchangeBarter, bool> CanAccept = barter => barter.CanAccept();
            internal static Func<ExchangeBarter, bool, bool> CanPay;

            internal static void TryPrefix(ExchangeBarter __instance, bool __0, out State __state) =>
                Capture(__instance, true, __0, out __state);

            internal static void TryPostfix(bool __result, State __state)
            {
                if (__result)
                    Postfix(__state);
            }

            internal static void Prefix(ExchangeBarter __instance, out State __state) =>
                Capture(__instance, false, false, out __state);

            private static void Capture(ExchangeBarter barter, bool useCanPay, bool wildcard, out State __state)
            {
                __state = null;
                try
                {
                    if (!Active || !Storage.Switch("storage_enabled") || barter == null
                        || barter.identifier != "smuggler_barter"
                        || !(useCanPay ? CanPay(barter, wildcard) : CanAccept(barter)))
                        return;
                    List<GameItem> buffer = Buffer();
                    if (buffer == null)
                        return;
                    var state = new State
                    {
                        Buffer = buffer,
                        Count = buffer.Count,
                        Existing = new HashSet<GameItem>(buffer)
                    };
                    foreach (GameInventory inventory in Trash())
                        foreach (GameItem item in Items(inventory))
                        {
                            if (item == null || item.identifier != "smuggler_bay" || !Storage.Owned(item))
                                continue;
                            state.Columns = Math.Max(state.Columns, Storage.Read(item, Storage.ColumnsTag));
                            state.Rows = Math.Max(state.Rows, Storage.Read(item, Storage.RowsTag));
                        }
                    if (state.Columns > 0 || state.Rows > 0)
                        __state = state;
                }
                catch (Exception error) { Storage.Fault("bay trade", error); }
            }

            internal static void Postfix(State __state)
            {
                try
                {
                    if (__state == null || !Active || !Storage.Switch("storage_enabled")
                        || !ReferenceEquals(Buffer(), __state.Buffer))
                        return;
                    // Snapshot rewards before sizing changes anything in the exchange buffer.
                    GameItem[] added = __state.Buffer.Skip(__state.Count).Where(item => item != null
                        && item.identifier == "smuggler_bay_mod" && !__state.Existing.Contains(item))
                        .Distinct().ToArray();
                    foreach (GameItem item in added)
                        Transfer(item, __state);
                }
                catch (Exception error) { Storage.Fault("bay trade", error); }
            }
        }
    }
}

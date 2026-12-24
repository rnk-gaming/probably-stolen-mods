using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Stacking
{
    internal sealed partial class UnitSites
    {
        private void Waste(string name)
        {
            bool dumped = name == nameof(EmporiumEntry.TransferAfterhourToInv);
            var method = typeof(EmporiumEntry).GetMethod(name);
            Method(method, typeof(void), false, dumped ? new[] { typeof(bool) } : Type.EmptyTypes);
            var field = dumped ? typeof(StoreClientData).GetField("nuclearWasteDumped")
                : typeof(StoreClientData).GetField("nuclearWasteLeftOnCounter");
            MethodInfo returns = dumped
                ? Callbacks(typeof(StoreClientUniqueList).GetMethod("CreateGeorgioNuclearWaste"))
                    .Single(m => Body(m).Any(i => i.StoresField(field)))
                : Method(typeof(StoreShutterButton).GetMethod("OnShutterDoorOpenMorning"), typeof(void), false);
            var delivery = Body(returns);
            Require(delivery.Any(i => i.LoadsField(field)) && delivery.Any(i => i.StoresField(field))
                && delivery.Any(i => i.LoadsConstant("nuclear_waste")));
            Change(method, code =>
            {
                int test = code.FindIndex(i => i.LoadsConstant("nuclear_waste"));
                Require(test > 1 && code[test - 1].Calls(typeof(GameItem).GetProperty("identifier").GetMethod));
                var item = code[test - 2];
                Require(code.FindIndex(i => i.StoresField(field)) > test);
                if (item.opcode == OpCodes.Dup)
                {
                    // ClearFrontInv keeps the item on the evaluation stack. Read the same enumerator
                    // position again without advancing it or changing what Destroy will receive.
                    Require(test >= 4 && code[test - 4].opcode == OpCodes.Ldloca_S
                        && code[test - 3].Calls(typeof(List<GameItem>.Enumerator).GetProperty("Current").GetMethod));
                    Increment(code, field, code[test - 4], code[test - 3]);
                }
                else
                {
                    Require(item.opcode.Name.StartsWith("ldloc"));
                    Increment(code, field, item);
                }
            });
        }

        private void Permit()
        {
            var revoke = Method(typeof(PermitHelper).GetMethod("FindAndDeletePermitItem"),
                typeof(void), true, typeof(int), typeof(string));
            Change(revoke, code =>
            {
                Require(code.Any(i => i.LoadsConstant("PERMIT_ITEM_LEVEL"))
                    && code.Any(i => i.LoadsConstant("PERMIT_ITEM_COUNT")));
                ConsumeAt(code, 1);
            });
        }
    }
}

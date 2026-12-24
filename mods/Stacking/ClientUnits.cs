using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Stacking
{
    internal sealed partial class UnitSites
    {
        private void Li()
        {
            var factory = Method(typeof(StoreClientListWanted).GetMethod("CreateWanted6Supply"),
                typeof(StoreClient), true);
            var delay = Method(typeof(StoreClientData).GetMethod("GetLiFinaleDelay"), typeof(int), true,
                typeof(int), typeof(int));
            var sold = Callbacks(factory).Single(m => PatchSupport.MethodFits(m, typeof(void), false, false,
                typeof(GameItem), typeof(int)) && Body(m).Any(i => i.Calls(delay)));
            Change(sold, code =>
            {
                int call = code.FindIndex(i => i.Calls(delay));
                Require(call >= 4 && code.Any(i => i.LoadsConstant("restricted_chemical")));
                var counters = code.Take(call).Where(i => i.opcode == OpCodes.Ldfld)
                    .Select(i => (FieldInfo)i.operand).Where(f => f.DeclaringType == sold.DeclaringType
                        && f.FieldType == typeof(int)).Distinct().ToArray();
                Require(counters.Length == 2);
                foreach (var field in counters)
                    Increment(code, field, new CodeInstruction(OpCodes.Ldarg_1));
            });
        }

        private void Guns()
        {
            var accept = Method(typeof(GunOrderData).GetMethod("IsAccepted"), typeof(bool), false);
            var pay = Method(typeof(GunOrderData).GetMethod("OnOrderAccepted"), typeof(void), false);
            var resolve = Method(typeof(GunOrderData).GetMethod("ResolveOrderGun"), typeof(GameItem), true);
            var price = Method(typeof(GunOrderData).GetMethod("GetMarketPrice"), typeof(int), true, typeof(GameItem));
            var value = GameValue.FindCurrentValueMethod();
            Require(Body(accept).Any(i => i.Calls(resolve)) && Body(pay).Any(i => i.Calls(resolve))
                && Body(resolve).Any(i => i.operand is MethodInfo m && m.Name == "IsOrderGun")
                && value != null && CallsOnce(price, value));
            CheckAllowance(price);
            Wrap(price, Hook(nameof(GunPrice)), Hook(nameof(RestoreGun)));
            Change(Method(typeof(NegociationUIManager).GetMethod("OnOfferAcceptClick"), typeof(void), false), code =>
            {
                int check = code.FindIndex(i => i.Calls(accept));
                int pick = code.FindIndex(i => i.Calls(resolve));
                int reward = code.FindIndex(i => i.Calls(pay));
                Require(check >= 0 && pick > check && reward > pick && code[pick + 1].opcode.Name.StartsWith("stloc"));
                int gun = Local(code[pick + 1]);
                var evidence = Method(typeof(SecData).GetMethod("CheckSoldContraband"), typeof(void), false,
                    typeof(GameItem), typeof(StoreClient));
                // The other call checks player-supplied parts on a service gun.
                var checkGun = Enumerable.Range(reward, code.Count - reward).Single(n =>
                    code[n].Calls(evidence) && code[n - 2].opcode.Name.StartsWith("ldloc")
                    && Local(code[n - 2]) == gun);
                Redirect(code[checkGun], nameof(CheckGun));
                ConsumeAt(code, 2, gun);
            });
        }

        private static void CheckAllowance(MethodInfo price)
        {
            var reward = Method(typeof(GunOrderItemReward).GetMethod("BeginRewardPick"), typeof(Dialogue),
                true, typeof(StoreClient), typeof(GameItem));
            var allowance = Method(typeof(GunOrderData).GetMethod("GetItemRewardAllowance"), typeof(int),
                false, typeof(GameItem));
            var credit = Method(typeof(GunOrderData).GetMethod("GetCreditReward"), typeof(int),
                false, typeof(GameItem));
            var premium = Method(typeof(GunOrderData).GetMethod("GetBestPremium"), typeof(int),
                true, typeof(GameItem));
            var pay = Body(credit);
            Require(CallsOnce(reward, allowance) && CallsOnce(allowance, credit)
                && pay.Count(i => i.Calls(price)) == 1 && pay.Count(i => i.Calls(premium)) == 1
                && CallsOnce(premium, price));
        }

        private static void GunPrice(GameItem __0, out int __state) =>
            __state = Live(Orders) ? OneUnit.ShowOne(__0) : 0;

        // Harmony shares __state only between hooks declared by the same class.
        private static void RestoreGun(GameItem __0, int __state) => OneUnit.RestorePriceCount(__0, __state);

        private static void CheckGun(SecData security, GameItem gun, StoreClient client)
        {
            GunPrice(gun, out int before);
            try
            { security.CheckSoldContraband(gun, client); }
            finally { RestoreGun(gun, before); }
        }
    }
}

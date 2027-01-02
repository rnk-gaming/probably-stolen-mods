using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        internal static Func<Assembly> WaterAssembly = () => SuiteMod.LoadedAssembly("WaterExpansion");

        private static MethodInfo[] waterPatched;

        private static void RemoveCashPatches(ref MethodInfo[] patched)
        {
            if (patched == null)
                return;
            var harmony = new Harmony(Owner);
            foreach (var method in patched)
                harmony.Unpatch(method, HarmonyPatchType.All, Owner);
            patched = null;
        }

        // OnEnable can precede the other mod's turn in the loader. Check at load or new run instead.
        internal static void WaterPayments()
        {
            try
            {
                bool running = SuiteMod.IsRunning("water_expansion");
                if (!running && waterPatched != null)
                    RemoveCashPatches(ref waterPatched);
                if (!running || waterPatched != null)
                    return;
                var water = WaterAssembly() ?? throw new InvalidOperationException("WaterExpansion.dll is missing.");
                var plant = water.GetType("WaterExpansion.TreatmentPlant", false);
                var billing = water.GetType("WaterExpansion.ConverterBilling", false);
                if (plant == null || billing == null || !plant.IsClass || !billing.IsClass)
                    throw new InvalidOperationException("The nightly sale or bill type is missing.");
                var sale = plant.GetMethod("SellOvernight", Type.EmptyTypes);
                var bill = billing.GetMethod("Finish", Type.EmptyTypes);
                if (!MemberShape.DeclaredMethod(sale, plant, "SellOvernight", true, typeof(void))
                    || !MemberShape.DeclaredMethod(bill, billing, "Finish", true, typeof(void)))
                    throw new InvalidOperationException("The nightly sale or bill has changed.");
                waterPatched = new[] { sale, bill };
                try
                {
                    Install(Measure("TreatmentPlant.SellOvernight", sale, nameof(CashChange.WaterSale), true));
                    Install(Measure("ConverterBilling.Finish", bill, nameof(CashChange.PowerBill), true));
                }
                catch
                {
                    RemoveCashPatches(ref waterPatched);
                    throw;
                }
            }
            catch (Exception error)
            {
                SuiteMod.WarnOnce("Water Expanded ledger", new InvalidOperationException(
                    "Water sold to the treatment plant and its power bill are shown as one amount in the ledger. "
                    + error.Message));
            }
        }

        private static Target Measure(string name, MethodInfo method, string finalizer, bool isStatic = false,
            Type returns = null, string prefix = nameof(CashChange.Before), params Type[] args)
        {
            var target = Payment(name, method, typeof(CashChange).GetMethod(prefix, Any),
                typeof(CashChange).GetMethod(finalizer, Any), args);
            target.Static = isStatic;
            target.Feature = "cash." + finalizer;
            target.Returns = returns ?? typeof(void);
            return target;
        }

        // Compiler numbering changes between builds. A second writer is as ambiguous as a missing one.
        // A cash write identifies the callback, but cannot tell us why it moved the money.
        private static Target Callback(string name, MethodInfo factory, string finalizer,
            string feature = null)
        {
            var target = Measure(name, null, finalizer);
            if (feature != null)
                target.Feature = feature;
            try
            {
                if (playerCash != null && factory != null)
                    target.Method = PatchProcessor.ReadMethodBody(factory)
                        .Where(i => i.Key == OpCodes.Ldftn).Select(i => (MethodInfo)i.Value).Distinct()
                        .Where(m => m.DeclaringType == factory.DeclaringType
                            || m.DeclaringType.DeclaringType == factory.DeclaringType)
                        .SingleOrDefault(m => PatchProcessor.ReadMethodBody(m)
                            .Any(i => i.Key == OpCodes.Stfld && playerCash.Equals(i.Value)));
            }
            catch (Exception error)
            {
                Reject(target.Feature, target.Name + ": " + error.Message, FaultReason(target.Name, error));
            }
            return target;
        }

        private static Target Boundary(string name, MethodInfo method, string hook)
        {
            var target = M("cash." + hook, name, method, typeof(void), false, typeof(CashBalance).GetMethod(hook, Any));
            target.Prefix = true;
            return target;
        }

        private static IEnumerable<Target> CashTargets() => new[]
        {
            Boundary("PlayerStore.StartNewGame", AccessTools.Method(typeof(PlayerStore), "StartNewGame",
                Type.EmptyTypes), nameof(CashBalance.NewRun)),
            Boundary("StoreStation.StartDay", AccessTools.Method(typeof(StoreStation), "StartDay", Type.EmptyTypes),
                nameof(CashBalance.Sample)),
            Measure("AppraisalServiceHelper.GiveAppraisalFee", AccessTools.Method(typeof(AppraisalServiceHelper),
                "GiveAppraisalFee", new[] { typeof(int), typeof(int), typeof(int) }), nameof(CashChange.Appraisal),
                true, args: new[] { typeof(int), typeof(int), typeof(int) }),
            Measure("CurrentConverterHelper.Supply", AccessTools.Method(typeof(CurrentConverterHelper),
                "Supply", new[] { typeof(GameItem), typeof(int) }), nameof(CashChange.Converter), true,
                typeof(bool), args: new[] { typeof(GameItem), typeof(int) }),
            Measure("NegociationUIManager.OnOfferAcceptClick", AccessTools.Method(typeof(NegociationUIManager),
                "OnOfferAcceptClick", Type.EmptyTypes), nameof(CashChange.Information),
                prefix: nameof(CashChange.Offer)),
            Measure("PlayerStore.TakeMortgage", AccessTools.Method(typeof(PlayerStore), "TakeMortgage",
                Type.EmptyTypes), nameof(CashChange.Mortgage)),
            Measure("PlayerStore.BuyOutStore", AccessTools.Method(typeof(PlayerStore), "BuyOutStore", Type.EmptyTypes),
                nameof(CashChange.Purchase)),
            Callback("StoreClientListStory.CreateStoryAppraisalBoard join",
                AccessTools.DeclaredMethod(typeof(StoreClientListStory), "CreateStoryAppraisalBoard", Type.EmptyTypes),
                nameof(CashChange.Join)),
            Callback("StoreClientListStory.CreateStoryAppraisalBoard2 join",
                AccessTools.DeclaredMethod(typeof(StoreClientListStory), "CreateStoryAppraisalBoard2", Type.EmptyTypes),
                nameof(CashChange.Join), "cash.JoinAgain"),
            Callback("PlayerStore.OnCustomerReported fine",
                AccessTools.DeclaredMethod(typeof(PlayerStore), "OnCustomerReported", Type.EmptyTypes),
                nameof(CashChange.Fine))
        };
    }
}

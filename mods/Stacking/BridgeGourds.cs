using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static partial class Bridge
    {
        internal static Func<MethodInfo> FindLiquor = () => AccessTools.Method("StationEconomy.Stacking:IsLiquor");
        internal static Func<MethodInfo> FindRevalidate = () =>
            AccessTools.Method("StationEconomy.Stacking:Revalidate", new[] { typeof(GameItem) });
        private static bool gourdsInstalled;

        internal static bool ComparesGourdFeatures(GameItem item) =>
            gourdsInstalled && Rules.WineGourd(item?.identifier);

        internal static void InstallGourds()
        {
            if (!Active || !Installed || Runtime.Mode != StackMode.Economy || gourdsInstalled)
                return;
            Harmony harmony = null;
            MethodInfo liquor = null, revalidate = null, liquorPostfix = null, revalidatePostfix = null;
            try
            {
                Type economy = AppraisalGuard.FindType();
                liquor = FindLiquor();
                revalidate = FindRevalidate();
                if (!sellerInstalled || !GourdMethodFits(liquor, economy, "IsLiquor", typeof(bool))
                    || !GourdMethodFits(revalidate, economy, "Revalidate", typeof(void)))
                {
                    Report("gourd shape", "Station Economy's liquor rule, item comparison or copy routine is "
                        + "laid out differently. Wine Gourds stay apart.");
                    return;
                }
                harmony = new Harmony(HarmonyId);
                liquorPostfix = AccessTools.Method(typeof(Bridge), nameof(GourdLiquorPostfix));
                revalidatePostfix = AccessTools.Method(typeof(Bridge), nameof(GourdRevalidatePostfix));
                harmony.Patch(liquor, postfix: new HarmonyMethod(liquorPostfix));
                harmony.Patch(revalidate, postfix: new HarmonyMethod(revalidatePostfix));
                gourdsInstalled = true;
            }
            catch (Exception error)
            {
                Remove(harmony, revalidate, revalidatePostfix);
                Remove(harmony, liquor, liquorPostfix);
                Fault("connecting Wine Gourds to Station Economy", error);
            }
        }

        private static bool GourdMethodFits(MethodInfo method, Type economy, string name, Type result) =>
            method != null && method.DeclaringType == economy && method.Name == name && !method.IsGenericMethod
                && Fits(method, result, typeof(GameItem));

        private static void GourdLiquorPostfix(GameItem __0, ref bool __result)
        {
            try
            {
                if (!ComparesGourdFeatures(__0) || Runtime.Mode != StackMode.Economy || !On())
                    return;
                // Economy already checks identifiers and tags. Its feature check compares only identifiers.
                var (a, b) = sellerItems;
                __result = (ReferenceEquals(__0, a) || ReferenceEquals(__0, b))
                    && !Features.Same(a.itemFeatures, b.itemFeatures);
            }
            catch (Exception error) { Fault("checking whether a Wine Gourd can stack", error); }
        }

        private static void GourdRevalidatePostfix(GameItem __0)
        {
            List<ItemFeature> copied = null;
            try
            {
                // Copies of existing stacks still need binding with new stacks switched off.
                if (!gourdsInstalled || !Active || Runtime.Mode != StackMode.Economy
                    || !Rules.WineGourd(__0?.identifier) || __0.onLoaded == null)
                    return;
                if (__0.itemFeatures is { Count: > 0 } features)
                {
                    // Farm Story rebuilds its price feature hidden. Keep the copied features and their exposure.
                    __0.itemFeatures = new List<ItemFeature>(features);
                    copied = features;
                }
                __0.onLoaded(__0);
            }
            catch (Exception error)
            {
                Fault("binding a copied Wine Gourd", error, details: true,
                    consequence: "The copied Wine Gourd may not be drinkable until the save is loaded again.");
            }
            finally
            {
                if (copied != null)
                    __0.itemFeatures = copied;
            }
        }
    }
}

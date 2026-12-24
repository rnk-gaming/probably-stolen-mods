using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class FarmStoryAnimals
    {
        internal const string Grainbird = "agri_grainbird";
        internal const string Shorthog = "agri_shorthog";
        internal const string Fleecebeast = "agri_fleecebeast";
        private static readonly Dictionary<string, int> Ages = new()
        {
            [Grainbird] = 6,
            [Shorthog] = 8,
            [Fleecebeast] = 7
        };

        internal static Func<MethodInfo> FindConfigureAnimal = ReadConfigureAnimal;
        private static Action<GameItem, bool, int> configureAnimal;
        private static Dictionary<string, int> deliveries;
        private static bool animalsUnavailable, makeItemPatched;
        private static int makeItemPatchFaultSaid, animalFaultSaid;

        internal static bool IsAnimal(string id) => Ages.ContainsKey(id);

        internal static void Track(string id)
        {
            deliveries ??= new Dictionary<string, int>();
            if (!deliveries.ContainsKey(id))
                deliveries.Add(id, 0);
        }

        private static MethodInfo ReadConfigureAnimal()
        {
            Type livestock = AccessTools.TypeByName("AgriExpansion.AgriLivestockRuntime");
            return livestock == null ? null : AccessTools.DeclaredMethod(livestock, "ConfigureAnimal",
                new[] { typeof(GameItem), typeof(bool), typeof(int) });
        }

        private static bool FitsMakeItem(FarmStoryGoods.Shape found) => MemberShape.DeclaredMethod(
            found.MakeItem, found.Phone, "MakeItem", true, typeof(GameItem), typeof(string), typeof(bool));

        private static bool FitsConfigureAnimal(MethodInfo method) =>
            FarmStoryGoods.IsStaticClass(method?.DeclaringType) && method.Name == "ConfigureAnimal"
            && MemberShape.Method(method, typeof(void), true, false, typeof(GameItem), typeof(bool), typeof(int));

        internal static bool CanConfigure(FarmStoryGoods.Shape found)
        {
            if (animalsUnavailable || makeItemPatchFaultSaid != 0)
                return false;
            if (configureAnimal != null)
                return true;
            if (!FitsMakeItem(found))
                return Reject("Station Economy's Phone.MakeItem");
            try
            {
                MethodInfo method = FindConfigureAnimal();
                if (!FitsConfigureAnimal(method))
                    return Reject("Farm Story's ConfigureAnimal");
                configureAnimal = (Action<GameItem, bool, int>)method.CreateDelegate(
                    typeof(Action<GameItem, bool, int>));
                return true;
            }
            catch (AmbiguousMatchException)
            {
                return Reject("Farm Story's ConfigureAnimal");
            }
            catch (Exception error)
            {
                animalsUnavailable = true;
                Bridge.ReportFaultOnce(ref animalFaultSaid, "binding ConfigureAnimal. Farm Story animals are left out",
                    error);
                return false;
            }
        }

        private static bool Reject(string member)
        {
            Bridge.SayShape(ref animalsUnavailable,
                "[Station Economy Compat] " + member + " has changed shape. Farm Story animals are left out.");
            return false;
        }

        internal static bool PatchFactory(MethodInfo target) =>
            FarmStoryGoods.TryPatch(target, typeof(FarmStoryAnimals), nameof(AfterMakeItem),
                ref makeItemPatched, ref makeItemPatchFaultSaid,
                "patching MakeItem for Farm Story goods. Farm Story animals are left out");

        private static void AfterMakeItem(string __0, bool __1, GameItem __result)
        {
            if (!FarmStoryGoods.Active || __result == null || __0 == null)
                return;
            try
            {
                if (deliveries?.TryGetValue(__0, out int count) != true)
                    return;
                // Farm Story's own sale makes the item and calls this routine, which detaches its tags.
                configureAnimal(__result, __1 && count % 2 == 0, Ages[__0]);
                if (__1)
                    deliveries[__0] = count + 1;
            }
            catch (Exception error)
            {
                // Station Economy drops the paid unit if MakeItem throws during delivery.
                Bridge.ReportFaultOnce(ref animalFaultSaid, "configuring a Farm Story animal", error);
            }
        }
    }
}

using System;
using System.Linq;
using HarmonyLib;
using LocalMods;

namespace AutoBottler
{
    internal static class BottlerPrinter
    {
        private const string ModId = "rnk.machine-upgrades";
        private const string PatchOwner = "mod." + ModId;
        private const string CapacityTag = "MACHINE_UPGRADES_CAPACITY_INT";
        private const string WineRecipeKey = "print_wine_bottle";
        private const int WineStep = 4;
        private static LoadedMod source;
        private static ConfigEntry<bool> wineRecipe;
        private static Func<GameItem, int> upgradeCount;
        private static bool failed;
        internal static Action<string, Exception> Log = BottlerMod.Log;

        internal static void Loaded(LoadedMod mod)
        {
            if (mod?.Manifest?.ID != ModId || !mod.IsEnabled || failed)
                return;
            try
            {
                // Machine Upgrades also leaves Bottle Printers alone with this mod active.
                if (ModHelper.IsModRunning("better_bottle_printer"))
                {
                    Clear();
                    return;
                }
                var count = AccessTools.DeclaredMethod(typeof(MachineBottlePrinter), "GetUpgradeCount",
                    new[] { typeof(GameItem) });
                if (!HasPrinterPatch() || !MemberShape.DeclaredMethod(count, typeof(MachineBottlePrinter),
                        "GetUpgradeCount", true, typeof(int), typeof(GameItem))
                    || !(ModConfig.Find(ModId)?.Get(WineRecipeKey) is ConfigEntry<bool> recipe))
                    throw new InvalidOperationException("The Machine Upgrades Bottle Printer support differs.");
                Clear();
                upgradeCount = (Func<GameItem, int>)count.CreateDelegate(typeof(Func<GameItem, int>));
                wineRecipe = recipe;
                wineRecipe.OnChanged += RecipeChanged;
                source = mod;
            }
            catch (Exception error)
            {
                Disable(error);
            }
        }

        private static bool HasPrinterPatch()
        {
            var owner = typeof(MachineBottlePrinter);
            var factory = AccessTools.DeclaredMethod(owner, "BottlePrinter", Type.EmptyTypes);
            return MemberShape.DeclaredMethod(factory, owner, "BottlePrinter", true, typeof(GameItem))
                && Harmony.GetPatchInfo(factory)?.Postfixes.Any(patch => patch.owner == PatchOwner) == true;
        }

        // The loader clears this flag when it stops a mod during play.
        internal static bool Available() => source?.IsEnabled == true;

        internal static bool CanPrint(GameItem printer)
        {
            try
            {
                if (!Available() || !wineRecipe.Value)
                    return false;
                // Machine Upgrades adds its saved capacity levels to the game's own count.
                long native = Math.Max(0, upgradeCount(printer));
                return native + Math.Max(0, BottlerInventory.Read(printer, CapacityTag)) >= WineStep;
            }
            catch (Exception error)
            {
                Disable(error);
                return false;
            }
        }

        private static void Disable(Exception error)
        {
            Clear();
            FaultGuard.Report(ref failed, "switching off Printer", Log, error);
        }

        private static void RecipeChanged(bool _) => BottlerPicturePatches.RefreshAll();

        internal static void Clear()
        {
            source = null;
            if (wineRecipe != null)
                wineRecipe.OnChanged -= RecipeChanged;
            wineRecipe = null;
            upgradeCount = null;
        }
    }
}

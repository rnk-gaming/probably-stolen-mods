using System;
using System.Collections.Generic;
using System.Reflection;
using LocalMods;

[assembly: AssemblyVersion("0.1.3.0")]
[assembly: AssemblyFileVersion("0.1.3.0")]

namespace AutoBottler
{
    public sealed class BottlerMod : IMod
    {
        internal const string Id = "rnk.auto-bottler", ItemId = "rnk.auto_bottler";
        internal const int Price = 3000;
        internal static bool Enabled { get; private set; }
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static GameGridInventory recipeProbe;
        private static GameItem wineBottleProbe;
        private static bool probeAttempted;
        private const int DefaultPrinterWidth = 4, DefaultPrinterHeight = 3;
        private static (int Width, int Height)? printerSize;

        internal static (int Width, int Height) PrinterSize() => printerSize ??= ProbePrinterSize();

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest);
            TextTable.Start(manifest.ID, Fault);
            ModHook.OnModAssetsLoaded -= BottlerPicture.Loaded;
            ModHook.OnModAssetsLoaded += BottlerPicture.Loaded;
            ModHook.OnModAssetsLoaded -= BottlerPrinter.Loaded;
            ModHook.OnModAssetsLoaded += BottlerPrinter.Loaded;
        }

        public void OnEnable()
        {
            Enabled = true;
            ModHook.OnModItemDirectoryInit -= Register;
            ModHook.OnModItemDirectoryInit += Register;
            Guard("installing Auto Bottler picture hooks", BottlerPicturePatches.Install);
            Guard("installing Dr. Jackson stock", JacksonStock.Install);
        }

        public void OnDisable()
        {
            Enabled = false;
            ModHook.OnModItemDirectoryInit -= Register;
            Guard("disconnecting the Bottle Printer setting", BottlerPrinter.Clear);
            Guard("removing Auto Bottler picture hooks", BottlerPicturePatches.Remove);
            Guard("removing Dr. Jackson stock", JacksonStock.Remove);
        }

        private static void Register(ModItemDirectory directory) =>
            Guard("registering Auto Bottler", () => directory.Add(ItemId, Make));

        private static GameItem Make()
        {
            GameItem item = null;
            try
            {
                item = ItemDirectory.CreateEmptyItem(ItemId);
                item.name = TextTable.Get(TextKeys.Name);
                item.shortDescription = TextTable.Get(TextKeys.Description);
                item.unitValue = Price;
                item.EnableTag("machinery");
                item.EnableTag("MACHINE_RECHARGABLE_TAG");
                BottlerInventory.Write(item, BottlerInventory.BasePower, BottlerRun.BaseDraw);
                BottlerInventory.Write(item, BottlerInventory.CurrentPower, BottlerRun.BaseDraw);
                var dark = BottlerPicture.Apply(item);
                new BottlerInventory(item).Attach(dark);
                return item;
            }
            catch (Exception error)
            {
                Fault("creating Auto Bottler", error);
                Guard("discarding an unfinished Auto Bottler", () => item?.Destroy());
                return null;
            }
        }

        internal static GameGridInventory RecipeProbe()
        {
            if (probeAttempted)
                return recipeProbe;
            probeAttempted = true;
            GameItem probe = null;
            try
            {
                probe = BottlerCalls.CreateWineBottle();
                if (probe == null)
                    throw new InvalidOperationException("The Wine Bottle factory provided no probe.");
                GeneralHelper.SetItemOwned(probe, true);
                var grid = BottlerInventory.FindBottleGrid(probe);
                if (grid?.mayInventoryAddItemFunc == null)
                    throw new InvalidOperationException("The Wine Bottle factory provided no recipe admission rule.");
                recipeProbe = grid;
                wineBottleProbe = probe;
                return recipeProbe;
            }
            catch (Exception error)
            {
                Fault("preparing the Wine Bottle recipe probe", error);
                Guard("discarding an unfinished Wine Bottle probe", () => probe?.Destroy());
                return null;
            }
        }

        internal static GameItem WineBottleProbe() => wineBottleProbe;

        private static (int Width, int Height) ProbePrinterSize()
        {
            GameItem probe = null;
            try
            {
                probe = BottlerCalls.CreatePrinterProbe();
                var shape = probe?.shape;
                if (shape == null || shape.width < 1 || shape.height < 1)
                    throw new InvalidOperationException("The Bottle Printer factory provided no usable shape.");
                return (shape.width, shape.height);
            }
            catch (Exception error)
            {
                Fault("measuring the Bottle Printer", error);
                return (DefaultPrinterWidth, DefaultPrinterHeight);
            }
            finally
            {
                if (probe != null)
                    Guard("discarding the Bottle Printer probe", () => BottlerCalls.Destroy(probe));
            }
        }

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, Fault);
        internal static void Fault(string where, Exception error) => FaultGuard.Report(reported, where, Log, error);
        internal static void RunFault(Exception error) =>
            RunFault(error, Log);
        internal static void RunFault(Exception error, Action<string, Exception> log) =>
            FaultGuard.Report(reported, "bottling", log, error, logByMessage: true);
        internal static void Log(string where, Exception error) =>
            UnityEngine.Debug.LogWarning("[Auto Bottler] " + where + ": " + error);
    }
}

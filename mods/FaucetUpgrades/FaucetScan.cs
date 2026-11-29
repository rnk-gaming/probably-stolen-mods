using System;
using System.Collections.Generic;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private static readonly (string Liquid, int Share, string Name)[] scanParts =
        {
            ("organic_waste", 20, TextKeys.ScanOrganic), ("microbe", 15, TextKeys.ScanMicrobe),
            ("physical_contaminant", 10, TextKeys.ScanPhysical), ("chemical_contaminant", 30, TextKeys.ScanChemical),
            ("mineral", 15, TextKeys.ScanMineral), ("heavy_metal", 10, TextKeys.ScanMetal)
        };

        internal static Dictionary<string, long> TapSample(int purity)
        {
            if (purity < 0 || purity > 10000)
                throw new ArgumentOutOfRangeException(nameof(purity));
            // A litre can represent all six shares of each whole purity point without a rounding remainder.
            long water = Rules.Litre * purity / 10000;
            var sample = new Dictionary<string, long> { ["water"] = water };
            foreach (var part in scanParts)
                sample[part.Liquid] = (Rules.Litre - water) * part.Share / 100;
            return sample;
        }

        private static void AddScan(List<string> lines, Dictionary<string, long> incoming,
            Dictionary<string, long> outgoing)
        {
            lines.Add(TextTable.Get(TextKeys.StatusPurity, Rules.Amount(incoming, "water") / 10000m,
                Rules.Amount(outgoing, "water") / 10000m));
            foreach (var part in scanParts)
                lines.Add(TextTable.Get(TextKeys.ScanPart, TextTable.Get(part.Name),
                    Rules.Amount(incoming, part.Liquid) / 10000m, Rules.Amount(outgoing, part.Liquid) / 10000m));
        }
    }
}

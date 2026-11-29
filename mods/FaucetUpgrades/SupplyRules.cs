using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal sealed class Supply
    {
        internal string Id;
        internal bool Owned = true, LiquidContainer = true, Flagged, HoldsItems;
        internal int Tablets;
        internal Dictionary<string, long> Contents = new Dictionary<string, long>();
    }

    internal sealed class SupplyFill
    {
        internal long Taken;
        internal int TabletsUsed;
        internal bool DestroyPackage;
    }

    internal static class SupplyRules
    {
        private static bool Tablets(Supply supply) =>
            supply.Id == "water_tablet" || supply.Id == "water_tablet_container";

        internal static bool Accepts(string tank, Supply supply)
        {
            if (supply == null || !supply.Owned || supply.Flagged || supply.HoldsItems
                || tank != "chlorine" && tank != "regenerant")
                return false;
            if (Tablets(supply))
                return tank == "chlorine" && supply.Tablets > 0;
            if (!supply.LiquidContainer)
                return false;
            string liquid = tank == "chlorine" ? "chlorine" : "base";
            if (!TankRules.Total(supply.Contents, out _) || Rules.Amount(supply.Contents, liquid) <= 0)
                return false;
            foreach (var part in supply.Contents)
                if (part.Value > 0 && part.Key != liquid)
                    return false;
            return true;
        }

        internal static SupplyFill Fill(string tank, long held, Supply supply)
        {
            var fill = new SupplyFill();
            if (held < 0 || held >= Rules.Litre || !Accepts(tank, supply))
                return fill;
            long room = Rules.Litre - held;
            if (Tablets(supply))
            {
                fill.TabletsUsed = (int)Math.Min(supply.Tablets, room / 15000);
                fill.Taken = fill.TabletsUsed * 15000L;
                fill.DestroyPackage = fill.TabletsUsed > 0 && fill.TabletsUsed == supply.Tablets;
            }
            else
            {
                long amount = Rules.Total(supply.Contents);
                fill.Taken = Math.Min(room, amount);
                fill.DestroyPackage = fill.Taken == amount
                    && (supply.Id == "rnk.faucet-upgrades.chlorine_pouch"
                        || supply.Id == "rnk.faucet-upgrades.regenerant_pouch");
            }
            return fill;
        }
    }
}

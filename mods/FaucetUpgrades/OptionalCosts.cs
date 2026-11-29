using System.Collections.Generic;

namespace FaucetUpgrades
{
    // These prices are data only; no optional purchase is exposed by this version.
    internal static class OptionalCosts
    {
        internal static readonly Dictionary<string, Dictionary<string, int>> All =
            new Dictionary<string, Dictionary<string, int>>
            {
                ["pump"] = new Dictionary<string, int>
                { ["rare_electronic"] = 1, ["metal_ingot"] = 4, ["wire"] = 6 },
                ["dehydrator"] = new Dictionary<string, int>
                { ["metal_ingot"] = 3, ["common_electronic"] = 2, ["wire"] = 2 },
                ["auto_flush"] = new Dictionary<string, int> { ["common_electronic"] = 5, ["wire"] = 6 }
            };
    }
}

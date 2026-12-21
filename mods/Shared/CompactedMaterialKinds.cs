using System;
using System.Collections.Generic;

namespace LocalMods
{
    internal static class CompactedMaterialKinds
    {
        // Kept in step with CompactedMaterial.Kind until the upgrade mods can share this table.
        internal static readonly IReadOnlyDictionary<string, string> LooseUnits =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["compacted_scrap_metal"] = "scrap_metal",
                ["common_electronic_tray"] = "common_electronic",
                ["wire_spool"] = "wire",
                ["compacted_junk"] = "junk",
                ["screw_box"] = "nuts_metal",
                ["filament_spool"] = "printer_plastic"
            };
    }
}

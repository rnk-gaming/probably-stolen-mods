using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static class DurabilityMending
    {
        internal static Func<bool> Setting = () => FaucetMod.MendDurability?.Value == true;
        internal static Func<IEnumerable<GameItem>> FindItems = () => PlayerStore.Instance.FindAllItem();
        private static readonly Lazy<bool> shape = new Lazy<bool>(FaucetShapes.DurabilityFits);
        internal static bool Fits() => shape.Value;
        internal static bool Active;
        private static bool swept;
        private static bool filterReported;
        private static readonly HashSet<string> skipped = new HashSet<string>(StringComparer.Ordinal);

        internal static void Enable()
        {
            Active = Fits();
            if (!Active)
                FaucetMod.Fault("starting durability mending", LocalMods.ReportNotes.Mismatch(
                    "Durability shape differs; no mending patches installed."));
        }

        internal static bool NeedsMend(bool tagged, bool hasFeature, int maximum, int normal, int pricingMode) =>
            tagged && !hasFeature && maximum > 0 && (normal > 0 || pricingMode == 2);

        internal static bool Mend(GameItem item)
        {
            if (item == null || !item.IsTag("DURABILITY_TAG"))
                return false;
            if (item.FindItemFeatureByID("DURABILITY_TAG") != null)
                return false;
            int maximum = DurabilityHelper.GetMaxDurability(item), normal = DurabilityHelper.GetDefDurability(item);
            int mode = GameAccess.Read(item, "DURABILITY_PRICING_MODE_TAG");
            if (!NeedsMend(true, false, maximum, normal, mode))
            {
                ReportInvalid(item.identifier ?? "<unknown>", maximum, normal);
                return false;
            }
            // The setter refreshes its own feature. Calling it from its prefix would recurse.
            item.AddItemFeature(DurabilityHelper.FeatureDurability());
            return true;
        }

        private static void ReportInvalid(string id, int maximum, int normal)
        {
            // Invalid tags remain a game fault; identify each definition once per load.
            if (!skipped.Add(id))
                return;
            try
            {
                FaucetMod.Log("[Faucet Upgrades] cannot mend " + id + ": "
                    + (maximum <= 0 ? "max durability " + maximum : "default durability " + normal) + ".");
            }
            catch (Exception) { }
        }

        internal static void BeforeUse(GameItem item, string where) => FaucetRuntime.Guard(where, item, value =>
        {
            if (Active && Setting())
                Mend(value);
        });

        internal static void Reset()
        {
            swept = false;
            skipped.Clear();
        }

        internal static void AfterLoad() => FaucetRuntime.Guard("mending durability after load", () =>
        {
            if (swept || !Active || !Setting() || !FaucetRuntime.HasStore())
                return;
            swept = true;
            int mended = 0;
            void Visit(Func<GameItem> read)
            {
                try
                {
                    var item = read();
                    if (Mend(item))
                    {
                        mended++;
                        DurabilityHelper.ChangeDurability(item, 0);
                    }
                }
                catch (Exception error)
                {
                    FaucetMod.Fault("mending durability load item", error);
                }
            }
            foreach (var item in FindItems())
                Visit(() => item);
            // FindAllItem excludes our window. Loaded restores its slots before this counted sweep.
            var session = FaucetRuntime.Current;
            if (session != null && ReferenceEquals(session.Token, FaucetRuntime.Token))
                foreach (var port in session.Archive.Ports.Values)
                    Visit(port.Read);
            FaucetMod.Log("[Faucet Upgrades] mended " + mended + " items whose durability feature was missing.");
            if (!filterReported && FaucetRuntime.ModRunning("faucet_filter"))
            {
                filterReported = true;
                FaucetMod.Log("[Faucet Upgrades] Faucet Filter is also mending.");
            }
        });
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using LocalMods;

namespace FaucetUpgrades
{
    internal static class FaucetText
    {
        internal static Func<bool> RustSelected = () => FaucetSource.Rust;
        internal static Func<int> RustPurity = () => StoreStation.Instance.todayRustwaterPurity;
        internal static Action<RichTextBuilder, string> Line =
            (builder, text) => builder.AddLine(text, true, RenderHandler.ColorPalette.LightCyan);
        private static ConditionalWeakTable<RichTextBuilder, HashSet<GameItem>> shown =
            new ConditionalWeakTable<RichTextBuilder, HashSet<GameItem>>();

        internal static void Reset() => shown = new ConditionalWeakTable<RichTextBuilder, HashSet<GameItem>>();

        internal static void BeginTooltip(RichTextBuilder builder, GameItem item)
        {
            FaucetRuntime.LookAtTooltip(item);
            FaucetRuntime.Guard("starting Kotton tooltip", builder, value =>
            {
                // Builders can be reused for a hover. Reuse the set while clearing its item references.
                if (value != null && shown.TryGetValue(value, out var items))
                    items.Clear();
            });
        }

        internal static string LineKey(bool rust, int purity)
        {
            if (!rust)
                return TextKeys.TooltipLineGutter;
            if (purity >= 9990)
                return TextKeys.TooltipLinePure;
            if (purity >= 9900)
                return TextKeys.TooltipLineHigh;
            if (purity >= 9800)
                return TextKeys.TooltipLineBase;
            if (purity >= 9600)
                return TextKeys.TooltipLineGhost;
            return TextKeys.TooltipLineRust;
        }

        internal static void Restore(GameItem item)
        {
            try
            {
                if (item == null || !FaucetRuntime.Running || !FaucetShapes.Fits() || !FaucetShapes.TooltipFits())
                    return;
                RestoreDescription(item);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("restoring faucet tooltip", error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreDescription(GameItem item)
        {
            string original = null;
            bool changing = false;
            try
            {
                bool rust = RustSelected();
                int purity = 0;
                if (rust)
                {
                    try
                    {
                        purity = RustPurity();
                    }
                    catch (Exception error)
                    {
                        FaucetMod.Fault("reading faucet tooltip purity", error);
                    }
                }
                string description = TextTable.Get(LineKey(rust, purity));
                original = item.shortDescription;
                item.ModifyTag("IS_TOOLTIP_DISABLED_TAG", tag => tag.Disable());
                changing = true;
                item.shortDescription = description;
            }
            catch (Exception error)
            {
                // A setter may change state before failing; restoration must also contain faults.
                if (changing)
                {
                    try
                    {
                        item.shortDescription = original;
                    }
                    catch (Exception restore)
                    {
                        FaucetMod.Fault("restoring game faucet description", restore);
                    }
                }
                FaucetMod.Fault("restoring faucet tooltip", error);
            }
        }

        internal static void FabricTooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                bool faucet = ReferenceEquals(FaucetRuntime.Current?.Faucet, item);
                if (builder == null || item == null || item.identifier != "kotton_fabric" && !faucet
                    || !FaucetRuntime.Running
                    || !faucet && !FaucetRuntime.Setting() || !FaucetShapes.Fits() || !FaucetShapes.TooltipFits())
                    return;
                var items = shown.GetOrCreateValue(builder);
                if (items.Contains(item))
                    return;
                if (faucet)
                {
                    foreach (string line in FaucetRuntime.Current.FaucetTooltipLines)
                        Line(builder, line);
                }
                else
                    Line(builder, TextTable.Get(TextKeys.TooltipKotton));
                items.Add(item);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("Kotton pre-filter tooltip", error);
            }
        }
    }
}

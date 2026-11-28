using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace Backpacks
{
    internal static class BackpackSources
    {
        internal static string Description(BackpackSource source)
        {
            try
            {
                string key = source == BackpackSource.Jackson ? "jackson" : source == BackpackSource.Dump ? "dump"
                    : "sellers";
                int scale = Scale("backpack_chance_" + key);
                bool own = OwnPacks.Enabled();
                var rows = new List<string>();
                for (int i = 0; i < BackpackSourceRules.Items.Length; i++)
                {
                    int chance = BackpackSourceRules.Chance(i, source, scale, int.MaxValue, own);
                    if (chance <= 0)
                        continue;
                    string id = BackpackSourceRules.Items[i];
                    string name = UpgradeViewRules.Name(id);
                    rows.Add(source == BackpackSource.Jackson && BackpackSourceRules.FromDay(i) > 0
                        ? TextTable.Get(TextKeys.SourceChanceDay, name, (chance / 100m).ToString("0.##",
                            CultureInfo.InvariantCulture), BackpackSourceRules.FromDay(i))
                        : TextTable.Get(TextKeys.SourceChance, name, (chance / 100m).ToString("0.##",
                            CultureInfo.InvariantCulture)));
                }
                string chancesText = rows.Count == 0 ? TextTable.Get(TextKeys.SourceNone) : string.Join(", ", rows);
                return TextTable.Get(source == BackpackSource.Jackson ? TextKeys.SourceJackson
                    : source == BackpackSource.Dump ? TextKeys.SourceDump : TextKeys.SourceSellers, chancesText);
            }
            catch (Exception error)
            {
                Storage.Fault("backpack source description", error);
                return TextTable.Get(TextKeys.SourceUnavailable);
            }
        }
        private static ConfigEntry<bool> enabled, toolbox;
        internal static Func<bool> ToolboxEnabled = () => toolbox == null || toolbox.Value;
        internal static Action SellToolbox = ()
            => PlayerStore.Instance.AddDirectSellingItemToTable(ItemFeatureHelper.SetShabby(DirectoryMaster.Item(
            "toolbox")));
        private static readonly Dictionary<string, ConfigEntry<int>> chances = new Dictionary<string,
            ConfigEntry<int>>();
        internal static Func<bool> Enabled = () => enabled == null || enabled.Value;
        internal static Func<string, int> Scale = key => chances.TryGetValue(key,
            out ConfigEntry<int> entry) ? entry.Value : 100;
        internal static Func<int, int, int> Random = (min, max) => RNG.GetRandomInt(min, max);
        internal static Func<int> Day = () => StoreStation.Instance.dayCounter;
        internal static Action<string> Sell = id => PlayerStore.Instance.AddDirectSellingItemToTable(id);
        internal static Func<string, GameItem> Create = id => DirectoryMaster.Item(id);
        internal static Func<StoreClient, bool> IsScavenger = client => client.IsTag("SCAV");
        private static readonly Lazy<FieldInfo> nextDialogue = new Lazy<FieldInfo>(() =>
            AccessTools.Field(typeof(Dialogue), "nextDialogue"));
        private static readonly Lazy<AccessTools.FieldRef<Dialogue, Dialogue>> readNext =
            new Lazy<AccessTools.FieldRef<Dialogue, Dialogue>>(() =>
                AccessTools.FieldRefAccess<Dialogue, Dialogue>(NextField()));
        internal static Func<Dialogue, Dialogue> Next = dialogue => readNext.Value(dialogue);
        private static readonly ConditionalWeakTable<StoreClient,
            object> wrapped = new ConditionalWeakTable<StoreClient, object>();
        [ThreadStatic] internal static bool Visiting;
        [ThreadStatic] internal static bool Placing;

        internal static void Configure(string id)
        {
            ModConfig config = ModConfig.For(id);
            enabled = config.Define("backpack_sources_enabled", true, TextTable.Early(TextKeys.SectionSources),
                TextTable.Later(TextKeys.OptionBackpackSourcesEnabled),
                TextTable.Later(TextKeys.OptionBackpackSourcesEnabledDesc));
            foreach (string source in new[] { "jackson", "dump", "sellers" })
            {
                string key = "backpack_chance_" + source;
                BackpackSource kind = source == "jackson" ? BackpackSource.Jackson : source == "dump"
                    ? BackpackSource.Dump : BackpackSource.Sellers;
                chances[key] = config.Define(key, 100, TextTable.Early(TextKeys.SectionSources),
                    () => source == "jackson" ? TextTable.Get(TextKeys.OptionBackpackChanceJackson)
                    : source == "dump" ? TextTable.Get(TextKeys.OptionBackpackChanceDump)
                    : TextTable.Get(TextKeys.OptionBackpackChanceSellers), 0, 300,
                    () => Description(kind));
            }
            toolbox = config.Define("toolbox_from_sellers", true, TextTable.Early(TextKeys.SectionSources),
                TextTable.Later(TextKeys.OptionToolboxFromSellers),
                TextTable.Later(TextKeys.OptionToolboxFromSellersDesc));
        }

        internal static List<string> Choose(BackpackSource source)
        {
            var result = new List<string>();
            if (!BackpacksMod.Running || !Enabled())
                return result;
            string key = source == BackpackSource.Jackson ? "jackson" : source == BackpackSource.Dump ? "dump"
                : "sellers";
            int scale = Scale("backpack_chance_" + key);
            if (scale <= 0)
                return result;
            int day = source == BackpackSource.Jackson ? Day() : 0;
            bool ownPacks = OwnPacks.Enabled();
            int cap = source == BackpackSource.Jackson ? 2 : 1;
            for (int i = 0; i < BackpackSourceRules.Items.Length && result.Count < cap; i++)
            {
                int row = source == BackpackSource.Jackson ? BackpackSourceRules.Items.Length - 1 - i : i;
                int chance = BackpackSourceRules.Chance(row, source, scale, day, ownPacks);
                if (chance > 0 && Random(1, 10000) <= chance)
                    result.Add(BackpackSourceRules.Items[row]);
            }
            return result;
        }

        internal static void Jackson(List<GameItem> owned)
        {
            Storage.Guard("backpack Jackson offers", () =>
            {
                if (!Placing || Visiting)
                    return;
                foreach (string id in Choose(BackpackSource.Jackson))
                    Sell(id);
            });
        }

        internal static void Dump(List<GameItem> items)
        {
            Storage.Guard("backpack dump finds", () =>
            {
                if (items == null)
                    return;
                foreach (string id in Choose(BackpackSource.Dump))
                {
                    GameItem item = Create(id);
                    if (item != null)
                        items.Add(item);
                }
            });
        }

        internal static FieldInfo NextField() => nextDialogue.Value;
        private static readonly Lazy<bool> dialogueShape = new Lazy<bool>(() =>
            NextField()?.FieldType == typeof(Dialogue) && !NextField().IsStatic
            && AccessTools.Field(typeof(Dialogue), "endAction")?.FieldType == typeof(Action));
        internal static bool DialogueFits() => dialogueShape.Value;

        internal static void Wrap(StoreClient client)
        {
            Storage.Guard("backpack seller dialogue", () =>
            {
                if (client == null || wrapped.TryGetValue(client, out _)
                    || !((Enabled() && Scale("backpack_chance_sellers") > 0) || ToolboxEnabled())
                    || (client.clientIntent != StoreClient.ClientIntent.SELL
                        && client.clientIntent != StoreClient.ClientIntent.SELLNBUY)
                    || !IsScavenger(client))
                    return;
                if (!DialogueFits())
                    throw new InvalidOperationException("Seller dialogue shape differs");
                var seen = new HashSet<Dialogue>();
                Dialogue last = null;
                for (Dialogue dialogue = client.mainDialogue; dialogue != null; dialogue = Next(dialogue))
                {
                    if (!seen.Add(dialogue))
                        throw new InvalidOperationException("Seller dialogue cycle");
                    if (dialogue.endAction != null)
                        last = dialogue;
                }
                if (last == null)
                    return;
                Action original = last.endAction;
                bool used = false;
                last.endAction = () =>
                {
                    // Errors in the game's action keep their original behaviour.
                    original();
                    if (used || !BackpacksMod.Running)
                        return;
                    used = true;
                    Storage.Guard("backpack seller offers", () =>
                    {
                        foreach (string id in Choose(BackpackSource.Sellers))
                            Sell(id);
                    });
                    Storage.Guard("toolbox seller offer", () =>
                    {
                        if (ToolboxEnabled() && BackpackSourceRules.Toolbox(true, Random(1, 10000)))
                            SellToolbox();
                    });
                };
                wrapped.Add(client, new object());
            });
        }

        internal static void Sellers(StoreClientManager manager)
        {
            Storage.Guard("backpack sellers", () =>
            {
                if (manager?.clientStack == null)
                    return;
                foreach (StoreClient client in manager.clientStack)
                    Wrap(client);
            });
        }
    }
}

using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed class FaucetResearchDefinition
    {
        internal string Id, Tab;
        internal int Price;
        internal string[] Prerequisites;
        internal Func<string> Title, Description;
        internal readonly string Subtitle = FaucetMod.Id;
        internal readonly string Icon = FaucetResearch.Icon;
        internal readonly Func<string> SubtitleLabel = TextTable.Later(TextKeys.ResearchCard);

        internal void Register() => ModHelper.AddNetworkUpgrade(FaucetMod.Id, Id, Price, Subtitle,
            Title, Description, () => { }, tab: Tab, iconKey: Icon, prerequisites: Prerequisites,
            subtitleLabel: SubtitleLabel);
    }
}

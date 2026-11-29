using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> research = new Lazy<bool>(() =>
        {
            try
            {
                return CheckResearch();
            }
            catch (Exception)
            {
                return false;
            }
        });
        internal static bool ResearchFits() => research.Value;

        private static bool CheckResearch() =>
            MemberShape.Method(typeof(ModHelper).GetMethod("AddNetworkUpgrade"), typeof(void), true, true,
                typeof(string), typeof(string), typeof(int), typeof(string), typeof(Func<string>),
                typeof(Func<string>), typeof(Action), typeof(string), typeof(string), typeof(string[]), typeof(int),
                typeof(Func<string>), typeof(Func<string>), typeof(bool))
            && MemberShape.Method(typeof(ModHelper).GetMethod("IsNetworkUpgradeUnlocked"),
                typeof(bool), true, true, typeof(string))
            && MemberShape.Method(typeof(ModHelper).GetMethod("RemoveNetworkUpgrades"),
                typeof(int), true, true, typeof(string));
    }
}

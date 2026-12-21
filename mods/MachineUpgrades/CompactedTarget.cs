using System.Threading;

namespace LocalMods
{
    // Only Machine Upgrades repeats native uses. Read the shared drop scope instead
    // of keeping another target that could survive a failed or nested use.
    internal static partial class CompactedMaterial
    {
        internal static GameItem CurrentTarget => Thread.GetData(active) as GameItem;
    }
}

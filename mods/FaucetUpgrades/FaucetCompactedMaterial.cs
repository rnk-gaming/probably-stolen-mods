using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        // Keep the loose-item check for ordinary drops; a pack supplies its contained material id.
        internal static bool UpgradeMaterialFor(int next, GameItem item, string material) => item != null
            && (material == item.identifier ? UpgradeMaterial(next, item)
                : Levels.AcceptsMaterial(next, material,
                    !Levels.At(next).UnusedMaterials.Contains(material) || Unused(item)));
    }

    internal static class FaucetCompactedMaterial
    {
        internal static Func<GameItem, GameItem, bool> OtherAllows = (source, target) =>
        {
            bool before = FaucetMayTargetPatch.Suppress;
            FaucetMayTargetPatch.Suppress = true;
            try
            { return source.MayTarget(target) && source.CanTarget(target); }
            finally { FaucetMayTargetPatch.Suppress = before; }
        };

        internal static bool UseTarget(GameItem source, GameItem target)
        {
            if (!CompactedMaterial.NeedsTargetUse(source, target) || OtherAllows(source, target))
                return false;
            CompactedMaterial.UseOn(source, target);
            return true;
        }

        internal static bool Accepts(GameItem source, GameItem target)
        {
            var session = FaucetRuntime.Current;
            return FaucetRuntime.Running && session != null && target != null
                && (ReferenceEquals(session.Faucet, target) || ReferenceEquals(session.core?.Item, target))
                && session.CanPayMaterial(source, CompactedMaterial.Kind(source));
        }

        internal static void Install()
        {
            CompactedMaterial.FaultCount = () => Storage.Faults + FaucetMod.Faults;
            // A loose stack pays only the current level's recipe, even if its last
            // ingredient is also needed at the next level.
            CompactedMaterial.Stage = (source, target) => FaucetRuntime.Current?.Record.State.Level ?? -1;
            CompactedMaterial.Install("mod.rnk.faucet-upgrades", Accepts, () => true, Progress);
        }

        // Ingredient payments count before a level is complete; completion clears
        // those payments and advances the level instead.
        internal static int[] Progress(GameItem target)
        {
            var session = FaucetRuntime.Current;
            if (session == null || target == null
                || !ReferenceEquals(session.Faucet, target) && !ReferenceEquals(session.core?.Item, target))
                return null;
            var state = session.Record.State;
            int paid = 0;
            foreach (int units in state.Materials.Values)
                paid += units;
            // Level records a completing payment after paid resets, even though Stage ends that drop.
            return new[] { state.Level, paid };
        }
    }
}

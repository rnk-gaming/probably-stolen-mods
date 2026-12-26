using System;

namespace Stacking
{
    internal static partial class PackedMaterials
    {
        internal static Func<GameItem, bool> CanDetach = pack => pack.parentInventory == null
            || pack.MayRemove() && pack.MaxNumRemove() > 0;

        // With no partly filled recipient, TakeIn only transfers the full pack.
        // A split can go straight there without occupying a temporary cell at home.
        private static bool MovesFullPack(GameGridInventory intake, GameItem pack, int pieces) =>
            intake != null && pieces == 20
            && GraphUtils.FindChildType<GameItem>(intake, item => item.identifier == pack.identifier
                && !Full(item)) == null;

        private static void FinishTakeIn(PackChange change)
        {
            GameItem pack = change.Changed;
            bool spent = pack.unitCount == 0 || TargetStackRepeat.Gone(pack);
            if (change.Detached && !spent && pack.parentInventory == null)
            {
                RecoverTakeIn(change);
                Runtime.Redraw(change.Original);
                return;
            }
            bool lowered = !spent && Pieces(pack) < change.OriginalPieces;
            if (change.Detached && change.Original.unitCount > 0)
                Runtime.Redraw(change.Original);
            TargetFrames.PackTaken(change.Original, pack, spent || lowered || pack.parentInventory == change.Intake,
                spent);
        }

        private static void RecoverTakeIn(PackChange change)
        {
            GameItem pack = change.Changed;
            try
            {
                if (Pieces(pack) == change.OriginalPieces && !TargetStackRepeat.Gone(change.Original)
                    && change.Original.unitCount == change.OriginalCount - 1)
                    RestGuard.ReturnToStack(change.Original, pack, pack.unitCount, reportFault: false);
            }
            finally
            {
                if (pack.unitCount > 0 && pack.parentInventory == null)
                {
                    held.Add(new HeldPack { Item = pack, Home = change.Original.parentInventory });
                    Bridge.Report("held take-in pack", "a compacted material could not be returned after take-in. "
                        + "Its contents are held until a place is available.");
                }
            }
        }
    }
}

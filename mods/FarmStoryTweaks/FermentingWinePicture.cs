using System;
using System.Reflection;
using HarmonyLib;

namespace FarmStoryTweaks
{
    internal static class FermentingWinePicture
    {
        private const string Owner = "mod.rnk.farm-story-tweaks.fermenting-picture";
        private const string WineState = "WINE_CONTAINER_STATE";
        private const string FermentingAtlas = "Items/items_winemaking";
        private const string FermentingSprite = "wine_fermenting";
        private const int Fermenting = 1;
        private static MethodInfo target;
        private static bool active;

        internal static Func<MethodInfo> FindStart = () => typeof(WineHelper).GetMethod(
            nameof(WineHelper.StartFermentation), new[] { typeof(GameItem) });
        internal static Action<GameItem> Validate = item => item.Validate();

        internal static bool Fits(MethodInfo start) => FermentingWineShape.Fits(start);

        internal static void Enable() => Faults.Guard("installing the fermenting wine picture correction", Install);

        private static void Install()
        {
            if (active)
                return;
            Remove();
            MethodInfo start = FindStart();
            if (!Fits(start))
                throw LocalMods.ReportNotes.Mismatch("The wine API has changed; the picture correction is disabled.");

            target = start;
            try
            {
                new Harmony(Owner).Patch(target,
                    postfix: new HarmonyMethod(typeof(FermentingWinePicture), nameof(Postfix)));
                active = true;
            }
            catch
            {
                Disable();
                throw;
            }
        }

        internal static void Disable()
        {
            active = false;
            Faults.Guard("removing the fermenting wine picture correction", Remove);
        }

        private static void Remove()
        {
            if (target == null)
                return;
            new Harmony(Owner).Unpatch(target, HarmonyPatchType.Postfix, Owner);
            target = null;
        }

        private static void Postfix(GameItem __0)
        {
            try
            {
                if (active && ModHelper.IsModRunning("agri_expansion"))
                    Correct(__0);
            }
            catch (Exception error)
            {
                Faults.ReportWithStack("checking Farm Story after fermentation starts", error);
            }
        }

        private static void Correct(GameItem item)
        {
            if (item == null || !item.useSpriteFromMod
                || (item.identifier != "agri_wine_bottle_fine" && item.identifier != "agri_wine_bottle_luxury")
                || item.GetTagReadonly(WineState).GetInt() != Fermenting)
                return;

            string atlas = item.spriteAtlasPath, sprite = item.spritePath;
            if (atlas != FermentingAtlas || sprite != FermentingSprite)
                return;

            // The game has already set the grid shape. Roll back only after clearing the lookup flag.
            item.useSpriteFromMod = false;
            string where = "setting a fermenting wine bottle's picture";
            try
            {
                item.SetSprite(atlas, sprite);
                where = "validating a fermenting wine bottle's picture";
                Validate(item);
            }
            catch (Exception error)
            {
                try
                {
                    item.useSpriteFromMod = true;
                    item.SetSprite(atlas, sprite);
                }
                catch (Exception restoreError)
                {
                    error = new AggregateException(error, restoreError);
                }
                Faults.ReportWithStack(where, error);
            }
        }
    }
}

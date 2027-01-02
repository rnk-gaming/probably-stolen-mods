using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace FarmStoryTweaks
{
    internal static class FermentingWinePicture
    {
        private const string Owner = "mod.rnk.farm-story-tweaks.fermenting-picture";
        private const string FarmStory = "agri_expansion";
        private const string WineState = "WINE_CONTAINER_STATE";
        private const string FermentingAtlas = "Items/items_winemaking";
        private const string FermentingSprite = "wine_fermenting";
        private const int Fermenting = 1;
        private static Harmony harmony;
        private static bool loadSubscribed;
        private static bool active;

        internal static Func<MethodInfo> FindStart = () => typeof(WineHelper).GetMethod(
            nameof(WineHelper.StartFermentation), new[] { typeof(GameItem) });
        internal static Func<MethodInfo> FindTryStart = () => typeof(WineHelper).GetMethod(
            nameof(WineHelper.TryStartFermentation), new[] { typeof(GameItem) });
        internal static Action<GameItem> Validate = item => item.Validate();

        internal static void Enable() => Faults.Guard("installing the fermenting wine picture correction", Install);

        private static void Install()
        {
            if (active)
                return;
            Remove();
            MethodInfo start = FindStart();
            MethodInfo tryStart = FindTryStart();
            if (!FermentingWineShape.Fits(start, tryStart))
                throw LocalMods.ReportNotes.Mismatch("The wine API has changed; the picture correction is disabled.");

            harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(start, postfix: new HarmonyMethod(typeof(FermentingWinePicture), nameof(Postfix)));
                harmony.Patch(tryStart,
                    postfix: new HarmonyMethod(typeof(FermentingWinePicture), nameof(TryStartPostfix)));
                ModHook.OnGameLoadedLate += Loaded;
                loadSubscribed = true;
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
            if (harmony == null)
                return;
            try
            {
                if (loadSubscribed)
                {
                    ModHook.OnGameLoadedLate -= Loaded;
                    loadSubscribed = false;
                }
            }
            finally
            {
                harmony.UnpatchAll(Owner);
                if (!loadSubscribed)
                    harmony = null;
            }
        }

        private static void TryStartPostfix(GameItem __0, bool __result, bool __runOriginal)
        {
            // A successful original call already went through StartFermentation, even if our correction failed.
            if (__result && !__runOriginal)
                Postfix(__0);
        }

        private static void Postfix(GameItem __0)
        {
            try
            {
                if (active && ModHelper.IsModRunning(FarmStory))
                    Correct(__0);
            }
            catch (Exception error)
            {
                Faults.ReportWithStack("checking Farm Story after fermentation starts", error);
            }
        }

        private static void Loaded()
        {
            try
            {
                if (!active || !ModHelper.IsModRunning(FarmStory))
                    return;
                // The factory's sprite lookup flag survives restoration of the saved atlas and sprite names.
                foreach (GameItem item in new HashSet<GameItem>(HiddenStashHelper.GetAllOwnedItemsWithStash()))
                    Correct(item);
            }
            catch (Exception error)
            {
                Faults.ReportWithStack("finding fermenting wine bottles after loading", error);
            }
        }

        private static void Correct(GameItem item)
        {
            try
            {
                if (item == null || !item.useSpriteFromMod
                    || (item.identifier != "agri_wine_bottle_fine" && item.identifier != "agri_wine_bottle_luxury")
                    || item.spriteAtlasPath != FermentingAtlas || item.spritePath != FermentingSprite
                    || item.GetTagReadonly(WineState).GetInt() != Fermenting)
                    return;
                Apply(item);
            }
            catch (Exception error)
            {
                Faults.ReportWithStack("checking a fermenting wine bottle's picture", error);
            }
        }

        private static void Apply(GameItem item)
        {
            // The game has already set the grid shape. Roll back only after clearing the lookup flag.
            item.useSpriteFromMod = false;
            string where = "setting a fermenting wine bottle's picture";
            try
            {
                item.SetSprite(FermentingAtlas, FermentingSprite);
                where = "validating a fermenting wine bottle's picture";
                Validate(item);
            }
            catch (Exception error)
            {
                try
                {
                    item.useSpriteFromMod = true;
                    item.SetSprite(FermentingAtlas, FermentingSprite);
                }
                catch (Exception restoreError)
                {
                    // Preserve the saved picture fields even if refreshing them through SetSprite failed.
                    item.useSpriteFromMod = true;
                    item.spriteAtlasPath = FermentingAtlas;
                    item.spritePath = FermentingSprite;
                    error = new AggregateException(error, restoreError);
                }
                Faults.ReportWithStack(where, error);
            }
        }
    }
}

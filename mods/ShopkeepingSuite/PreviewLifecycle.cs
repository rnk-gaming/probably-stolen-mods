using System;
using System.Reflection;
using HarmonyLib;

namespace ShopkeepingSuite
{
    internal static class PreviewLifecycle
    {
        internal static void Enable()
        {
            SuiteMod.Guard("starting search preview", () =>
            {
                CheckSaveShape();
                ModHook.OnGameLoadedInit -= SearchPreview.Loading;
                ModHook.OnGameLoadedLate -= Loaded;
                ModHook.OnNewGameStarted -= NewGame;
                ModHook.OnGameLoadedInit += SearchPreview.Loading;
                ModHook.OnGameLoadedLate += Loaded;
                ModHook.OnNewGameStarted += NewGame;
                if (SuiteRuntime.HasRun())
                {
                    SearchPreview.Loading();
                    SearchPreview.Loaded();
                    InspectionLamp.ShopLoaded();
                }
            });
            InspectionLamp.Enable();
        }

        private static void CheckSaveShape()
        {
            foreach (var specification in new[] {
                ("GetModData", typeof(string), new[] { typeof(string), typeof(string), typeof(string) }),
                ("SetModData", typeof(void), new[] { typeof(string), typeof(string), typeof(string) }) })
            {
                MethodInfo method = AccessTools.Method(typeof(ModHelper), specification.Item1, specification.Item3);
                if (!PaperWindow.Method(method, specification.Item2, true, specification.Item3))
                    throw new InvalidOperationException("Search preview save API differs: " + specification.Item1);
            }
        }

        private static void Loaded()
        {
            SearchPreview.Loaded();
            InspectionLamp.ShopLoaded();
            // The research is registered here, when a game exists; never when the mod is enabled.
            // It also reads whether the research is bought.
            InspectionLamp.SettingsChanged();
        }

        private static void NewGame(string ignored)
        {
            SearchPreview.Loading();
            Loaded();
        }

        internal static void Disable()
        {
            SuiteMod.Guard("stopping search preview", () =>
            {
                ModHook.OnGameLoadedInit -= SearchPreview.Loading;
                ModHook.OnGameLoadedLate -= Loaded;
                ModHook.OnNewGameStarted -= NewGame;
                SearchPreview.Value = false;
                SearchPreview.LoadComplete = false;
            });
            InspectionLamp.Disable();
        }
    }
}

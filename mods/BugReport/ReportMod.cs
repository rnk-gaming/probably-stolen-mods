using System;
using System.Collections;
using System.Collections.Generic;
using LocalMods;
using UnityEngine;
using UnityEngine.UI;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Harness")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace BugReport
{
    public sealed class ReportMod : IMod
    {
        internal const string Id = "rnk.bug-report";
        internal static readonly ErrorWatch Errors = new();
        internal static Cleaner Privacy { get; private set; }
        internal static bool Active { get; private set; }
        private static readonly HashSet<string> Reported = new();
        private static readonly Dictionary<(string Message, string Stack), int> Startup = new();
        private static bool watching, notified;
        private static GameObject notice;

        internal static void Fault(string where, Exception error) => FaultGuard.Report(Reported, where,
            (key, fault) => Debug.LogWarning("[BugReport] " + key + ": " + Details(fault, Privacy)), error);

        internal static string Details(Exception error, Cleaner cleaner) =>
            cleaner?.Clean(error.ToString()) ?? error.GetType().Name;

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, Fault);

        public void Init(ModManifest manifest)
        {
            Guard("privacy", () => Privacy = new Cleaner(Environment.UserName, Environment.MachineName,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            TextTable.Start(Id, Fault);
            Guard("listening for errors", () => Application.logMessageReceived += Logged);
            Guard("key binding", Options.KeyBinding);
        }

        public void OnEnable()
        {
            Active = true;
            Guard("Options", Options.Install);
            Guard("assets hook", () => ModHook.OnModAssetsLoaded += Assets);
        }

        public void OnDisable()
        {
            Active = false;
            watching = false;
            Startup.Clear();
            Guard("log hook", () => Application.logMessageReceived -= Logged);
            Guard("assets hook", () => ModHook.OnModAssetsLoaded -= Assets);
            Guard("stopping", () => ModHelper.StopAllCoroutines(Id));
            Guard("removing button", Options.Unpatch);
            Guard("removing options", () => ModHelper.RemoveGameOptions(Id));
            Guard("closing", ReportWindow.Close);
            Guard("stopping report", Delivery.Stop);
            Guard("removing notice", () => UnityEngine.Object.Destroy(notice));
        }

        private static void Assets(LoadedMod loaded)
        {
            Guard("starting", () =>
            {
                // Our loader entry first exists after OnEnable. The assets hook also runs without sound files.
                if (!Active || watching || loaded?.Manifest?.ID != Id)
                    return;
                Guard("checking translations", () => ReportText.Start(Fault));
                RegisterRunning(Errors, ModLoader.Mods);
                watching = true;
                foreach (var line in Startup)
                    Errors.Record(line.Key.Message, line.Key.Stack, line.Value);
                Startup.Clear();
                if (ModHelper.StartCoroutine(Id, Poll()) == null)
                    throw new InvalidOperationException("Cannot start key polling.");
            });
        }

        internal static void RegisterRunning(ErrorWatch errors, IEnumerable<LoadedMod> mods)
        {
            errors.ClearAliases();
            foreach (LoadedMod mod in mods)
                if (mod?.IsEnabled == true && mod.Manifest != null)
                    Guard("error aliases", () => errors.Register(mod.Manifest.ID, mod.Manifest.Name,
                        mod.Assembly?.GetName().Name));
        }

        private static void Logged(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            try
            {
                if (watching)
                    Errors.Record(message, stack);
                else if (Startup.TryGetValue((message, stack), out int count) || Startup.Count < ErrorWatch.CacheLimit)
                    Startup[(message, stack)] = count + 1;
                else
                    Errors.Total++;
            }
            catch (Exception error) { Fault("counting errors", error); }
        }

        private static IEnumerator Poll()
        {
            while (Active)
            {
                yield return null;
                try
                {
                    if (!notified && Errors.First != null && CustomUIManager.Instance != null && Privacy != null)
                    {
                        notified = true;
                        Notify();
                    }
                    if (Input.GetKeyDown(Options.Key) && !KeyBindHelper.SuppressHotkeys
                        && !StoreUIManager.IsAnyTyping())
                        ReportWindow.Open();
                }
                catch (Exception error) { Fault("window key", error); }
            }
        }

        // A non-interactive line on the overlay works in both scenes without opening a window.
        private static void Notify()
        {
            var ui = CustomUIManager.Instance;
            notice = new GameObject(Id + ".notice", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            UnityEngine.Object.Destroy(notice, 9f);
            var rect = (RectTransform)notice.transform;
            rect.SetParent(ui.GetLayerRoot("overlay"), false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -35f);
            rect.sizeDelta = new Vector2(760f, 60f);
            notice.GetComponent<CanvasGroup>().blocksRaycasts = false;
            notice.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.08f, 0.95f);
            var line = ui.BuildInto(rect).AddLabel("").Last;
            line.text.richText = false;
            line.text.alignment = TMPro.TextAlignmentOptions.Center;
            line.SetTextColor(Color.white).SetFlexible(1, 1)
                .SetText(ReportText.Get(TextKeys.Notice, Privacy.Clean(Errors.First), Options.Shortcut(Options.Key)));
        }
    }
}

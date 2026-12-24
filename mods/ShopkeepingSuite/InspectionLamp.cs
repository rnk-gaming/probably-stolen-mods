using System;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class InspectionLamp
    {
        internal const string ResearchId = SuiteMod.Id + ".inspection_lamp";
        internal const int Cost = 300;
        internal const string ResearchIcon = SuiteMod.Id + ":rnk_suite_inspection_lamp";
        internal static bool Available;
        internal static Func<bool> Verify = InspectionLampShapes.Fits;
        internal static Action Install = () => new Harmony(Shapes.Owner).Patch(InspectionLampShapes.Innate,
            postfix: new HarmonyMethod(typeof(InspectionLamp).GetMethod(nameof(InnatePostfix),
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
        internal static Action Register = () => ModHelper.AddNetworkUpgrade(SuiteMod.Id, ResearchId, Cost,
            // The card's key is frozen in a save, so it is the mod's id and never a translated text.
            SuiteMod.Id, TextTable.Later(TextKeys.LampTitle),
            TextTable.Later(TextKeys.LampDescription), ResearchChanged,
            tab: researchTab, iconKey: ResearchIcon, prerequisites: Array.Empty<string>(),
            subtitleLabel: TextTable.Later(TextKeys.ResearchCard));
        internal static Action RemoveResearch = () => ModHelper.RemoveNetworkUpgrades(SuiteMod.Id);
        internal static Func<bool> Bought = () => ModHelper.IsNetworkUpgradeUnlocked(ResearchId);

        // The game's research routines ask for the player's store, and asking creates one when none exists:
        // at the main menu that faults and clears the game's own main-menu flag. So nothing is registered
        // or asked before a game is loaded or started.
        internal static Func<bool> GameReady = () => PlayerStore.HasInstance;
        internal static Func<object> Scene = () => EmporiumEntry.Instance;
        internal static Func<LampView> Build = LampHolder.Create;
        internal static LampView Current;
        private static object loadedScene;
        private static object scene;
        private static bool registered;
        private static string researchTab = "";
        private static int lastState = -1;
        private static bool bought;

        // Asked when a lamp is first built in a shop: the game's pictures may not be loaded yet when the
        // mod is enabled, and a "no" then would switch the lamp off for the whole session.
        private static bool? pictures;

        internal static void ShopLoaded() => loadedScene = LiveScene();

        private static object LiveScene()
        {
            object next = Scene();
            // The game leaves the destroyed shop in Instance until the next shop wakes up.
            return next is EmporiumEntry shop && shop == null ? null : next;
        }

        private static object ReadyScene()
        {
            if (!SearchPreview.LoadComplete || !GameReady())
                return null;
            // Awake replaces Instance before Start has built the shop or run the load hooks.
            object next = LiveScene();
            return ReferenceEquals(next, loadedScene) ? next : null;
        }

        internal static void Enable()
        {
            try
            {
                Available = Verify();
                if (!Available)
                    throw new InvalidOperationException(
                        "Inspection Lamp holder shape differs; button remains available.");
                researchTab = ResearchTab.Register(SuiteMod.Fault);
                Install();
                ModHook.OnNetworkUpgradeUnlocked -= Unlocked;
                ModHook.OnNetworkUpgradeUnlocked += Unlocked;
                pictures = null;
                SettingsChanged();
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        internal static void SettingsChanged()
        {
            try
            {
                bool wanted = Available && Settings.On("enabled") && Settings.On("inspection_lamp");
                if (wanted && !registered && ReadyScene() != null)
                {
                    Register();
                    registered = true;
                }
                else if (!wanted && registered)
                {
                    RemoveResearch();
                    registered = false;
                }
                if (!wanted)
                    Reset();
                else
                    ResearchChanged();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("updating Inspection Lamp settings; keeping the lamp available", error);
            }
        }

        internal static void Tick()
        {
            try
            {
                if (!Available || !Settings.On("enabled") || !Settings.On("inspection_lamp"))
                    return;
                object next = ReadyScene();
                if (!ReferenceEquals(scene, next))
                {
                    Reset();
                    scene = next;
                    if (pictures == false)
                        pictures = null;
                }
                if (next == null || !bought)
                    return;
                if (pictures == null)
                    pictures = LampPicture.Configure();
                if (pictures == false)
                    return;
                if (Current == null || !Current.Alive())
                {
                    Reset();
                    scene = next;
                    try
                    {
                        Current = Build();
                        if (Current == null)
                            throw new InvalidOperationException("The Inspection Lamp could not be created.");
                    }
                    catch (Exception error)
                    {
                        Fail(error);
                        return;
                    }
                    lastState = -1;
                }
                bool warning = InspectionWarning.Active;
                int state = warning ? 2 : SearchPreview.Value ? 1 : 0;
                if (lastState != state)
                {
                    // A failed picture is retried on the next state change, never every frame.
                    Current.Picture(PictureKey(SearchPreview.Value, warning));
                    lastState = state;
                    Current.Item.shortDescription = TextTable.Get(warning ? TextKeys.LampWarning
                        : SearchPreview.Value ? TextKeys.LampPreview : TextKeys.LampOff);
                }
                Current.Position();
            }
            catch (Exception error)
            {
                SuiteMod.Fault("updating Inspection Lamp; retrying next frame", error);
            }
        }

        internal const string Atlas = "Items/items_sign";
        internal static string PictureKey(bool on, bool warning) => LampPicture.Key(on, warning);
        internal static void ResearchChanged()
        {
            SuiteMod.Guard("reading Inspection Lamp research", () =>
            {
                bought = ReadyScene() != null && Bought();
                Tick();
            });
        }

        private static void Unlocked(string id)
        {
            if (id == ResearchId)
                ResearchChanged();
        }
        internal static bool CanAdd(GameItem item, GameInventory inventory) => false;
        internal static bool CanRemove(GameItem item, GameInventory inventory) => false;
        internal static bool CanActivate(GameItem item, GameInventory inventory, SlotMarker marker)
        {
            try
            {
                return Available && Current != null && ReferenceEquals(Current.Item, item)
                    && Settings.On("enabled") && Settings.On("inspection_lamp") && ReadyScene() != null;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("reading Inspection Lamp activation", error);
                return false;
            }
        }
        internal static void Activate(GameItem item, GameInventory inventory, SlotMarker marker)
        {
            SuiteMod.Guard("activating Inspection Lamp", () =>
            {
                if (!CanActivate(item, inventory, marker))
                    return;
                SearchPreview.Toggle();
                Tick();
            });
        }

        internal static void InnatePostfix(PixelWindow __0, ref bool __result)
        {
            // Reference comparison only: this patch cannot reach game code or throw.
            if (!__result && __0 != null && Current != null && ReferenceEquals(Current.Window, __0))
                __result = true;
        }

        internal static void Reset()
        {
            LampView old = Current;
            Current = null;
            scene = null;
            lastState = -1;
            SuiteMod.Guard("removing Inspection Lamp", () => old?.Destroy());
        }

        internal static void Disable()
        {
            Available = false;
            Reset();
            SuiteMod.Guard("removing Inspection Lamp research", RemoveResearch);
            registered = false;
            bought = false;
            SuiteMod.Guard("removing Inspection Lamp purchase hook",
                () => ModHook.OnNetworkUpgradeUnlocked -= Unlocked);
        }

        private static void Fail(Exception error)
        {
            Disable();
            SuiteMod.Fault("Inspection Lamp unavailable; window button remains available", error);
        }
    }
}

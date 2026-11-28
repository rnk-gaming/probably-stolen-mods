using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static partial class Bridge
    {
        internal static bool Installed;
        // Move the initial place once per game session; afterwards the player may drag
        // the phone anywhere Station Economy allows, including onto the black sides.
        internal static bool Placed;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.Enabled == null || StationEconomyCompatMod.Enabled.Value;
        internal static Func<float> CanvasWidth = () =>
            Screen.height <= 0 ? Rules.PictureWidth : Screen.width * 1080f / Screen.height;
        internal static Func<MethodInfo> FindClamp = () => AccessTools.Method("StationEconomy.PhoneUI:ClampPos");
        internal static Func<FieldInfo> FindPlace = () =>
            AccessTools.Field(AccessTools.TypeByName("StationEconomy.PhoneUI"), "pos");
        private static AccessTools.FieldRef<Vector2> phonePlace;
        private static FieldInfo reflectedPlace;
        internal static Func<FieldInfo, AccessTools.FieldRef<Vector2>> BindPlace =
            LocalMods.CachedFieldReader.Static<Vector2>;

        private static bool ClampFits(MethodInfo clamp) =>
            clamp != null && clamp.IsStatic && !clamp.ContainsGenericParameters
            && clamp.ReturnType == typeof(void) && clamp.GetParameters().Length == 0;

        internal static bool Fits(MethodInfo clamp, FieldInfo place) =>
            ClampFits(clamp) && place != null && place.IsStatic && !place.IsInitOnly
            && place.FieldType == typeof(Vector2);

        private static void TryInstallPlace()
        {
            MethodInfo clamp = null;
            try
            {
                if (Installed)
                    return;
                if (FindPhone() == null)
                    return; // The assets/game hooks retry after Station Economy loads.
                said = true;
                clamp = FindClamp();
                if (!ClampFits(clamp))
                {
                    PhoneShape("place", "ClampPos");
                    return;
                }
                FieldInfo place = FindPlace();
                if (!Fits(clamp, place))
                {
                    PhoneShape("place", "pos");
                    return;
                }
                reflectedPlace = place;
                phonePlace = null;
                phonePlace = LocalMods.CachedFieldReader.Bind(place, BindPlace,
                    error => PhoneFieldFallback("pos", error));
                new Harmony(HarmonyId).Patch(clamp, postfix: new HarmonyMethod(typeof(Bridge), nameof(AfterClamp)));
                Installed = true;
                Log("[Station Economy Compat] keeping Station Economy's phone inside the game's picture.");
            }
            catch (Exception error)
            {
                said = true;
                Installed = false;
                Guard("removing the phone position patch",
                    () => RemovePatch(clamp, AccessTools.Method(typeof(Bridge), nameof(AfterClamp))));
                Fault("installing the phone place", error);
            }
        }

        internal static Vector2 Move(Vector2 place, float canvasWidth) =>
            new Vector2(Rules.Clamp(place.x, canvasWidth), place.y);

        internal static void AfterClamp()
        {
            RaisePhone();
            try
            {
                if (!Installed || Placed)
                    return;
                // Only the initial place is moved. Switching on later must preserve the player's drag.
                if (!On())
                {
                    Placed = true;
                    return;
                }
                Vector2 now = LocalMods.CachedFieldReader.Read(reflectedPlace, phonePlace);
                Vector2 moved = Move(now, CanvasWidth());
                Placed = true;
                if (moved.x != now.x)
                {
                    if (phonePlace == null)
                        reflectedPlace.SetValue(null, moved);
                    else
                        phonePlace() = moved;
                }
            }
            catch (Exception error) { Fault("placing the phone", error); }
        }
    }
}

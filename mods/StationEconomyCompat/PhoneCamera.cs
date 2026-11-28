using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static partial class Bridge
    {
        internal static bool ConvertInstalled;
        internal static Func<bool> OverOn = () =>
            StationEconomyCompatMod.OverSides == null || StationEconomyCompatMod.OverSides.Value;
        // With black sides, the game converts screen-wide layers to a picture-only camera.
        // Only its top layer uses a second camera over the sides. The phone has its own
        // layer, so it would vanish behind the black sides without that second camera.
        internal static Func<Camera> SideCamera = () =>
        {
            Canvas dock = LetterboxManager.DockCanvas;
            return dock == null ? null : dock.worldCamera;
        };
        internal static Func<FieldInfo> FindLayer = () =>
            AccessTools.Field(AccessTools.TypeByName("StationEconomy.PhoneUI"), "canvas");
        internal static Func<MethodInfo> FindConvert = () =>
            AccessTools.Method(typeof(LetterboxManager), "ConvertCanvases");
        private static AccessTools.FieldRef<Canvas> phoneCanvas;
        private static FieldInfo reflectedCanvas;
        internal static Func<FieldInfo, AccessTools.FieldRef<Canvas>> BindLayer =
            LocalMods.CachedFieldReader.Static<Canvas>;
        internal static Func<Canvas> PhoneLayer = () =>
            LocalMods.CachedFieldReader.Read(reflectedCanvas, phoneCanvas);
        internal static Func<Canvas, bool> ByCamera = layer => layer.renderMode == RenderMode.ScreenSpaceCamera;
        internal static Func<Canvas, Camera> CameraOf = layer => layer.worldCamera;
        internal static Action<Canvas, Camera> SetCamera = (layer, camera) => layer.worldCamera = camera;

        private static void TryInstallConvert()
        {
            MethodInfo convert = null;
            try
            {
                if (ConvertInstalled)
                    return;
                if (FindPhone() == null)
                    return;
                said = true;
                FieldInfo layer = FindLayer();
                if (layer == null || !layer.IsStatic || layer.FieldType != typeof(Canvas))
                {
                    PhoneShape("camera", "canvas");
                    return;
                }
                convert = FindConvert();
                if (convert == null || convert.IsStatic || convert.ContainsGenericParameters
                    || convert.ReturnType != typeof(void) || convert.GetParameters().Length != 0)
                {
                    PhoneShape("camera", "ConvertCanvases");
                    return;
                }
                reflectedCanvas = layer;
                phoneCanvas = null;
                phoneCanvas = LocalMods.CachedFieldReader.Bind(layer, BindLayer,
                    error => PhoneFieldFallback("canvas", error));
                // The game repeats the conversion; our postfix follows each conversion.
                new Harmony(HarmonyId).Patch(convert, postfix: new HarmonyMethod(typeof(Bridge), nameof(RaisePhone)));
                ConvertInstalled = true;
                Log("[Station Economy Compat] showing Station Economy's phone over the black sides.");
            }
            catch (Exception error)
            {
                said = true;
                ConvertInstalled = false;
                Guard("removing the phone camera patch",
                    () => RemovePatch(convert, AccessTools.Method(typeof(Bridge), nameof(RaisePhone))));
                Fault("installing the phone camera", error);
            }
        }

        internal static void RaisePhone()
        {
            try
            {
                if (!ConvertInstalled || !OverOn())
                    return;
                Camera side = SideCamera();
                Canvas phone = (object)side == null ? null : PhoneLayer();
                if ((object)side == null || (object)phone == null)
                    return;
                // The top camera draws over the black sides; the ordinary camera draws behind them.
                if (ByCamera(phone) && !ReferenceEquals(CameraOf(phone), side))
                    SetCamera(phone, side);
            }
            catch (Exception error) { Fault("showing the phone over the sides", error); }
        }
    }
}

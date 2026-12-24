using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        internal static bool Method(
            MethodInfo member, Type owner, string name, bool isStatic, Type returns, params Type[] arguments) =>
            MemberShape.DeclaredMethod(member, owner, name, isStatic, returns, arguments);

        internal static bool Member(MemberInfo member, Type value, bool isStatic) =>
            MemberShape.Member(member, value, isStatic);

        // Evaluate gates once for the loaded assembly; hot callbacks only read the cached answers.
        private static readonly Lazy<bool> main = new Lazy<bool>(() => Checked("faucet", CheckMain));
        private static readonly Lazy<bool> tooltip = new Lazy<bool>(() => Checked("faucet tooltips", CheckTooltip));
        private static readonly Lazy<bool> split = new Lazy<bool>(() => Checked("faucet stack drops", CheckSplit));
        private static readonly Lazy<bool> durability = new Lazy<bool>(CheckDurability);
        private static readonly Lazy<bool> saveRetry = new Lazy<bool>(() => Checked("faucet save retry", () =>
            Method(typeof(AutosaveHelper).GetMethod("Tick", Type.EmptyTypes),
                typeof(AutosaveHelper), "Tick", true, typeof(void))));
        private static readonly Lazy<bool> windowSharing = new Lazy<bool>(CheckWindowSharing);
        private static readonly Lazy<Func<string, bool>> saveBagLookup =
            new Lazy<Func<string, bool>>(() => BindSaveBagLookup(FindSaveBagLookup));
        private static readonly Lazy<bool> windowHandler = new Lazy<bool>(() =>
            HandlerFits(() => typeof(PixelWindow).GetProperty("handler", Any)));
        private static readonly Lazy<bool> panelDestroy = new Lazy<bool>(() =>
            HandlerFits(() => typeof(MachineryPanel).GetProperty("handler", Any)));
        internal static bool Fits() => main.Value;
        internal static bool TooltipFits() => tooltip.Value;
        internal static bool SplitFits() => split.Value;
        internal static bool DurabilityFits() => durability.Value;
        internal static bool SaveRetryFits() => saveRetry.Value;
        internal static bool WindowSharingFits() => windowSharing.Value;
        internal static bool WindowHandlerFits() => windowHandler.Value;
        internal static bool PanelDestroyFits() => panelDestroy.Value;
        internal static bool HasSaveBag(string id) => saveBagLookup.Value(id);

        private static bool HandlerFits(Func<PropertyInfo> find)
        {
            try
            {
                return MemberShape.Property(find(), typeof(TreeNodeRender), false, true, true);
            }
            catch (AmbiguousMatchException)
            {
                return false;
            }
        }

        private static bool Checked(string feature, Func<bool> check)
        {
            try
            {
                if (check())
                    return true;
                FaucetMod.Fault("checking " + feature + " shape", new InvalidOperationException(
                    "Game shape differs; only " + feature + " is disabled."));
            }
            catch (Exception error)
            {
                FaucetMod.Fault("checking " + feature + " shape", error);
            }
            return false;
        }

        private static bool CheckMain()
        {
            try
            {
                return CheckTapMethods() && CheckCodecMethods()
                    && CheckSlotMembers() && CheckSaveMembers() && CheckLoadHooks() && CheckLayoutMethods();
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Keep typeof(...) at each reflection lookup: the game's scanner rejects a computed Type lookup.
        private static bool CheckTapMethods() =>
            MemberShape.Method(typeof(GameItemElement).GetMethod("IsDestroyed", Type.EmptyTypes),
                typeof(bool), false, true, Type.EmptyTypes)
            && Method(typeof(EmporiumEntry).GetMethod("ApplyFaucetState", Any, null, new[] { typeof(bool) }, null),
                typeof(EmporiumEntry), "ApplyFaucetState", false, typeof(void), typeof(bool))
            && Method(typeof(GameItem).GetMethod("Target", Any, null, new[] { typeof(GameItem) }, null),
                typeof(GameItem), "Target", false, typeof(void), typeof(GameItem))
            && Method(typeof(WaterHelper).GetMethod("AddWater", new[]
                {
                    typeof(GameItem), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(int), typeof(bool)
                }), typeof(WaterHelper), "AddWater", true, typeof(void),
                typeof(GameItem), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(int), typeof(bool))
            && Method(typeof(WaterHelper).GetMethod("UpdateContainerGoodType", new[] { typeof(GameItem) }),
                typeof(WaterHelper), "UpdateContainerGoodType", true, typeof(void), typeof(GameItem))
            && Method(typeof(EmporiumEntry).GetMethod("IsWaterTapUnlocked", Type.EmptyTypes),
                typeof(EmporiumEntry), "IsWaterTapUnlocked", true, typeof(bool));

        private static bool CheckCodecMethods() =>
            Method(typeof(PlayerStore).GetMethod("EncodeSaveItem", new[]
                {
                    typeof(string), typeof(PixelElement), typeof(PixelWindow)
                }), typeof(PlayerStore), "EncodeSaveItem", false, typeof(string),
                typeof(string), typeof(PixelElement), typeof(PixelWindow))
            && Method(typeof(PlayerStore).GetMethod("DecodeSaveItem", new[] { typeof(string), typeof(GameInventory) }),
                typeof(PlayerStore), "DecodeSaveItem", false, typeof(void), typeof(string), typeof(GameInventory))
            && CheckContentWindowSetter()
            && Method(typeof(GameItem).GetMethod("MayTarget", new[] { typeof(GameItem) }),
                typeof(GameItem), "MayTarget", false, typeof(bool), typeof(GameItem))
            && Method(typeof(GameItem).GetMethod("CanTarget", new[] { typeof(GameItem) }),
                typeof(GameItem), "CanTarget", false, typeof(bool), typeof(GameItem))
            && Method(typeof(GameItem).GetMethod("MayStack", new[] { typeof(GameItem) }),
                typeof(GameItem), "MayStack", false, typeof(bool), typeof(GameItem))
            && Method(typeof(WaterHelper).GetMethod("IsFaucet", new[] { typeof(GameItem) }),
                typeof(WaterHelper), "IsFaucet", true, typeof(bool), typeof(GameItem))
            && Method(typeof(WaterFeatureHelper).GetMethod("InitWaterFeature",
                new[] { typeof(GameItem), typeof(bool) }),
                typeof(WaterFeatureHelper), "InitWaterFeature", true, typeof(void), typeof(GameItem), typeof(bool))
            && Method(typeof(DurabilityHelper).GetMethod("ChangeDurability", new[] { typeof(GameItem), typeof(int) }),
                typeof(DurabilityHelper), "ChangeDurability", true, typeof(void), typeof(GameItem), typeof(int))
            && Method(typeof(GraphUtils).GetMethod("TryAcceptAll", new[]
                {
                    typeof(GraphNodeStorage), typeof(GameItem), typeof(int)
                }), typeof(GraphUtils), "TryAcceptAll", true, typeof(int),
                typeof(GraphNodeStorage), typeof(GameItem), typeof(int))
            && Method(typeof(MachineryIntake).GetMethod("Attach", new[] { typeof(PixelElement) }),
                typeof(MachineryIntake), "Attach", false, typeof(bool), typeof(PixelElement))
            && Method(typeof(PixelWindow).GetMethod("IsVisible", Type.EmptyTypes),
                typeof(PixelWindow), "IsVisible", false, typeof(bool));

        private static MethodInfo FindSaveBagLookup() =>
            typeof(DirectoryMaster).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SingleOrDefault(method => method.Name == "Has" && method.IsGenericMethodDefinition
                    && method.GetGenericArguments().Length == 1 && method.ReturnType == typeof(bool)
                    && MemberShape.Parameters(method, typeof(string)));

        internal static Func<string, bool> BindSaveBagLookup(Func<MethodInfo> find)
        {
            Func<string, bool> lookup = null;
            Checked("faucet save bag lookup", () =>
            {
                var method = find()?.MakeGenericMethod(typeof(GameItem));
                if (!Method(method, typeof(DirectoryMaster), "Has", true, typeof(bool), typeof(string)))
                    return false;
                lookup = (Func<string, bool>)method.CreateDelegate(typeof(Func<string, bool>));
                return true;
            });
            // Without a lookup, let the existing save path try to capture the slots.
            return lookup ?? (_ => true);
        }

        private static bool CheckContentWindowSetter() =>
            Method(typeof(GameItem).GetMethod("SetContentWindow", new[] { typeof(PixelWindow) }),
                typeof(GameItem), "SetContentWindow", false, typeof(GameItem), typeof(PixelWindow));

        private static bool CheckWindowSharing()
        {
            try
            {
                return MemberShape.Property(typeof(PixelWindow).GetProperty("childElement", Any),
                    typeof(PixelElement), false, true, true)
                    && MemberShape.Property(typeof(PixelWindow).GetProperty("openCallback", Any),
                        typeof(Action), false, true, true)
                    && WindowHandlerFits()
                    && PanelDestroyFits()
                    && CheckPanelParent()
                    && MemberShape.Property(typeof(MachineryStack).GetProperty("elements", Any),
                        typeof(IReadOnlyList<PixelElement>), false, true, true)
                    && MemberShape.Property(typeof(MachineryPanelRow).GetProperty("Panels", Any),
                        typeof(IReadOnlyList<MachineryPanel>), false, true, true)
                    && Method(typeof(MachineryPanelRow).GetMethod("Add", new[] { typeof(MachineryPanel) }),
                        typeof(MachineryPanelRow), "Add", false, typeof(MachineryPanelRow), typeof(MachineryPanel))
                    && Method(typeof(MachineryPanelRow).GetMethod("Detach", new[] { typeof(PixelElement) }),
                        typeof(MachineryPanelRow), "Detach", false, typeof(bool), typeof(PixelElement))
                    && CheckContentWindowSetter();
            }
            catch (AmbiguousMatchException)
            {
                return false;
            }
        }

        private static bool CheckPanelParent()
        {
            return MemberShape.Property(typeof(TreeNodeRender).GetProperty("parent", Any),
                typeof(TreeNodeRender), false, true, true)
                && typeof(TreeNodeRender).GetMethods(BindingFlags.Public | BindingFlags.Instance).Any(method =>
                    method.Name == "FindParentElement" && method.IsGenericMethodDefinition
                    && method.GetParameters().Length == 0 && method.GetGenericArguments().Length == 1
                    && method.ReturnType == method.GetGenericArguments()[0]);
        }
    }
}

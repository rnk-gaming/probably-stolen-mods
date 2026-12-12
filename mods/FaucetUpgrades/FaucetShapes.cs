using System;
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
        internal static bool Fits() => main.Value;
        internal static bool TooltipFits() => tooltip.Value;
        internal static bool SplitFits() => split.Value;
        internal static bool DurabilityFits() => durability.Value;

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
            && Method(typeof(PlayerStore).GetMethod("SaveGame", Type.EmptyTypes),
                typeof(PlayerStore), "SaveGame", false, typeof(void))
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
            && Method(typeof(GameItem).GetMethod("SetContentWindow", new[] { typeof(PixelWindow) }),
                typeof(GameItem), "SetContentWindow", false, typeof(GameItem), typeof(PixelWindow))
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
    }
}

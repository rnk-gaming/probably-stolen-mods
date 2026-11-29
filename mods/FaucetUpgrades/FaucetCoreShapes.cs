using System;
using System.Reflection;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> core = new Lazy<bool>(CheckCore);
        internal static bool CoreFits() => core.Value;

        private static bool CheckCore() =>
            WritableCore(typeof(GameItem).GetProperty("mayItemTargetThisFunc", Any),
                typeof(Func<GameItem, GameItem, bool>))
            && WritableCore(typeof(GameItem).GetProperty("canItemTargetThisFunc", Any),
                typeof(Func<GameItem, GameItem, bool>))
            && WritableCore(typeof(GameItem).GetProperty("onItemTargetThisFunc", Any),
                typeof(Action<GameItem, GameItem>))
            && WritableCore(typeof(GameItem).GetProperty("tooltipRichTextFunc", Any),
                typeof(Func<GameItem, GameInventory, SlotMarker, GridShape, TagSystem, RichTextBuilder>));

        private static bool WritableCore(PropertyInfo member, Type value) =>
            MemberShape.Property(member, value, false, publicGetter: true, noIndex: true)
            && MemberShape.Method(member.GetSetMethod(), typeof(void), false, true, value);
    }
}

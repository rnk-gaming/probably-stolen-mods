using System;
using System.Collections.Generic;
using System.Reflection;
using LocalMods;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> stock = new Lazy<bool>(() => Checked("faucet stock", CheckStock));
        internal static bool StockFits() => stock.Value;

        private static bool CheckStock()
        {
            var walk = typeof(GraphUtils).GetMethod("FindAllChildrenType", Any);
            return walk != null && walk.IsStatic && walk.IsGenericMethodDefinition
                && walk.GetGenericArguments().Length == 1
                && MemberShape.Method(walk.MakeGenericMethod(typeof(GameItem)), typeof(List<GameItem>), true, true,
                    typeof(GraphNodeStorage), typeof(Func<GameItem, bool>), typeof(Func<GameItem, bool>))
                && Member((MemberInfo)typeof(EmporiumEntry).GetProperty("Instance", Any)
                    ?? typeof(EmporiumEntry).GetField("Instance", Any), typeof(EmporiumEntry), true)
                && Member((MemberInfo)typeof(EmporiumEntry).GetProperty("invElement", Any)
                    ?? typeof(EmporiumEntry).GetField("invElement", Any), typeof(GameGridInventory), false)
                && Member(typeof(GameItem).GetProperty("parentInventory", Any), typeof(GameInventory), false)
                && Method(typeof(GeneralHelper).GetMethod("IsItemEffectivelyOwned", new[] { typeof(GameItem) }),
                    typeof(GeneralHelper), "IsItemEffectivelyOwned", true, typeof(bool), typeof(GameItem))
                && Method(typeof(GeneralHelper).GetMethod("IsItemLocked", new[] { typeof(GameItem) }),
                    typeof(GeneralHelper), "IsItemLocked", true, typeof(bool), typeof(GameItem))
                && Method(typeof(GameItem).GetMethod("GetCurrentValue", Any),
                    typeof(GameItem), "GetCurrentValue", false, typeof(long),
                    typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long));
        }
    }
}

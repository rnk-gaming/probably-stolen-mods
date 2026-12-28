using System;

namespace Stacking
{
    internal static partial class EngineRules
    {
        // This boundary also lets offline tests supply inventories without Unity.
        internal static Func<GameItem, bool> HasInventory =
            item => GraphUtils.FindChildrenType<GameInventory>(item).Count > 0;

        private sealed class Eligibility
        {
            internal string Reason;
        }

        internal static bool RefusesKind(GameItem item)
        {
            if (Listed(Runtime.Items("excluded_items"), item.identifier) || Refusal(item) != null)
                return true;
            if (OwnKind(item) || Listed(Runtime.Items("extra_items"), item.identifier))
                return false;
            string reason = attached.TryGetValue(item, out Eligibility eligibility) ? eligibility.Reason
                : Rules.IdentifierRefusal(item.identifier);
            return reason != null && reason != "an existing stack rule" && reason != "a failed item check";
        }

        private static Eligibility Assess(GameItem item)
        {
            var result = new Eligibility();
            try
            {
                if (StackCallbackOwners.HasCallbacks(item))
                    result.Reason = "an existing stack rule";
                else if (item.isDebugMenu || item.isCombatBackpack)
                    result.Reason = "a debug item or combat backpack";
                else if (!WeaponStacks.HasSlots(item) && HasInventory(item))
                    result.Reason = "an inventory inside";
                else if (item.state?.dict?.ContainsKey(ConsumableHelper.ALCOHOL_VALUE) == true
                    && !Rules.WineGourd(item.identifier))
                    result.Reason = "liquor";
                else if (item.onToggleSlotItemFunc != null || item.onConfigureSlotItemFunc != null)
                    result.Reason = "use from its slot";
                else if (item.IsTag("SCRATCHER_TAG") || item.IsGameItemType("LOTTERY"))
                    result.Reason = "a lottery item";
                else
                    result.Reason = Rules.IdentifierRefusal(item.identifier);
            }
            catch (Exception)
            {
                // Only general goods depend on this assessment; established exceptions
                // still use their live rules. Report on a later merge attempt only.
                result.Reason = "a failed item check";
            }
            return result;
        }
    }
}

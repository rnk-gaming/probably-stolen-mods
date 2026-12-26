using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using LocalMods;
using UnityEngine;

namespace Stacking
{
    // Stand-alone stack rules and game item wiring; eligibility data is in EngineItems.
    internal static partial class EngineRules
    {
        internal static Action<string> Log = message => Debug.LogWarning(message);
        internal static Action<RichTextBuilder, string> Line = (builder, text) =>
            builder.AddLine(text, true, RenderHandler.ColorPalette.LightYellow);
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly HashSet<string> reportedUnsafe = new HashSet<string>();
        private static readonly HashSet<string> reportedNotYours = new HashSet<string>();
        private static readonly Dictionary<string, string> tagDifferences = new Dictionary<string, string>();
        private static readonly ConditionalWeakTable<GameItem, Eligibility> attached =
            new ConditionalWeakTable<GameItem, Eligibility>();

        internal static void ResetReports()
        {
            reported.Clear();
            reportedUnsafe.Clear();
            reportedNotYours.Clear();
            differenceReports.Clear();
        }

        internal static void Report(string key, string message) =>
            PatchSupport.Report(reported, key, message, Log);

        internal static void Fault(string where, Exception error)
        {
            string text;
            try
            {
                text = error.ToString();
            }
            catch
            {
                text = "(an error that cannot be shown)";
            }
            Report("fault:" + where, where + " failed; the game continues without this part of the mod. " + text);
        }

        internal static bool On => Runtime.Own && Bridge.Switch("enabled");

        // The game asks both items whether they can merge; both must agree.
        internal static bool MayStack(GameItem a, GameItem b)
        {
            try
            {
                if (!On || a == null || b == null || a.identifier != b.identifier || ReferenceEquals(a, b)
                    || !CanStack(a, true) || !CanStack(b, true) || !PackedMaterials.Pair(a, b))
                    return false;
                if (!GeneralHelper.IsItemOwned(a) || !GeneralHelper.IsItemOwned(b))
                {
                    if (reportedNotYours.Add(a.identifier))
                        Report("not yours:" + a.identifier,
                            a.identifier + " did not stack because one of the two items is not yours.");
                    return false;
                }
                // A drop handler may still hold the item to consume next update.
                if (Later.Pending(a) || Later.Pending(b)
                    || DurabilityWear.Separating(a) || DurabilityWear.Separating(b)
                    || OneUnit.Separating(a) || OneUnit.Separating(b) || OneUnit.InUse(a) || OneUnit.InUse(b))
                    return false;
                string difference = Difference(a, b);
                if (difference != null)
                    ReportDifference(a, b, difference);
                else if (GameShape.SellerMarksReady && (Features.PossibleFake(a) || Features.PossibleFake(b)))
                    Report(Rules.FakePaid, Rules.FakeReason);
                else
                    return true;
                return false;
            }
            catch (Exception error)
            {
                Fault("the stacking check", error);
                return false;
            }
        }

        internal static bool BlocksActivation(GameItem item) => OneUnit.InUse(item);

        internal static int MaxFor(GameItem item, GameInventory inventory)
        {
            try
            {
                if (!On || !IsStackable(item) || !HoldsStacks(inventory, item))
                    return 1;
                int limit = Bridge.Setting(PackedMaterials.LimitCategory(item));
                if (!Bridge.IsBackpack(inventory))
                    return Rules.Limit(limit, false, 5);
                bool needs = BackpackUpgrade.Needs(Bridge.Parent(inventory));
                return Rules.BackpackLimit(limit, Bridge.Setting("backpack_max"),
                    needs ? Bridge.Upgrade(Bridge.Parent(inventory)) : 0, needs);
            }
            catch (Exception error)
            {
                Fault("the stack size check", error);
                return 1;
            }
        }

        internal static bool HoldsStacks(GameInventory inventory, GameItem item)
        {
            if (!(inventory is GameGridInventory))
                return false;
            if (Runtime.ShopGrid(inventory))
                return true;
            GameItem owner = Bridge.Parent(inventory);
            if (owner == null || !Bridge.Owned(owner))
                return false;
            if (PackedMaterials.ToolHoldsPack(inventory, owner, item))
                return true;
            if (Bridge.IsTaggedPlace(inventory) || Bridge.Backpack(owner)
                || Rules.ExtraPlace(owner.identifier) != null)
                return Bridge.Extra(inventory);
            return StorageIds.Contains(owner.identifier) || Rules.StorageBay(owner.identifier);
        }

        // The game's derived modifiedState is not saved. Compare the source state and
        // anything that keeping only one item would otherwise lose.
        internal static string Difference(GameItem a, GameItem b)
            => UnitState.Difference(new UnitState(a, false), new UnitState(b, false));

        // Types are a set: duplicate names and order do not distinguish goods.
        internal static bool SameTypes(List<string> left, List<string> right)
            => CompareTypes(left, right, false);

        internal static bool SameBottleTypes(List<string> left, List<string> right)
            => CompareTypes(left, right, true);

        private static bool CompareTypes(List<string> left, List<string> right, bool emptyBottles)
        {
            if (left != null)
                foreach (string type in left)
                    if ((!emptyBottles || !Rules.BottleTypeKey(type)) && (right == null || !right.Contains(type)))
                        return false;
            if (right != null)
                foreach (string type in right)
                    if ((!emptyBottles || !Rules.BottleTypeKey(type)) && (left == null || !left.Contains(type)))
                        return false;
            return true;
        }

        internal static string TagDifference(in UnitState a, in UnitState b, ref EmptyBottlePair bottles)
        {
            TagSystem left = a.State, right = b.State;
            if (left == null || left.dict == null)
                return null;
            foreach (KeyValuePair<string, TagState> pair in left.dict)
            {
                TagState mine = pair.Value;
                if (mine == null || !mine.IsEnabled() || IgnoredTags.Contains(pair.Key))
                    continue;
                // Goods that have cooled off keep their heat switched on, at 0.
                if (Rules.EmptyStolenMark(Bridge.Switch("ignore_empty_stolen_mark"), pair.Key, true,
                    Bridge.Stolen(left), Bridge.Stolen(right)))
                    continue;
                // Agri Expansion's stock-list note stays switched on; owned goods need not match in it.
                bool ignoreSeller = Bridge.Switch("ignore_visit_stamp");
                if (Rules.SourceNote(ignoreSeller, pair.Key, true, Bridge.OwnedTags(left), Bridge.OwnedTags(right)))
                    continue;
                if (Rules.SellerKey(pair.Key) && GameShape.SellerMarksReady
                    && Rules.SellerNote(ignoreSeller, pair.Key, true, a.NeedsSeller, b.NeedsSeller))
                    continue;
                if (pair.Key == Rules.StatedWear && Bridge.Switch("ignore_stated_wear")
                    && Bridge.SameWear(left, right, true))
                    continue;
                TagState theirs = ComparisonTag(right, pair.Key);
                if (theirs == null)
                {
                    if (!bottles.IgnoreTag(pair.Key))
                        return TagReason(pair.Key);
                }
                else if ((mine.GetString() != theirs.GetString() || mine.GetInt() != theirs.GetInt()
                    || mine.GetLong() != theirs.GetLong() || mine.GetBool() != theirs.GetBool()
                    || !mine.GetFloat().Equals(theirs.GetFloat()) || !mine.GetDouble().Equals(theirs.GetDouble()))
                    && !bottles.IgnoreTag(pair.Key))
                    return TagReason(pair.Key);
            }
            return null;
        }

        internal static TagState ComparisonTag(TagSystem state, string key)
        {
            if (state?.dict != null && state.dict.TryGetValue(key, out TagState tag)
                && tag != null && tag.IsEnabled())
                return tag;
            return null;
        }

        private static string TagReason(string key)
        {
            if (!tagDifferences.TryGetValue(key, out string reason))
            {
                reason = "the tag " + key;
                tagDifferences.Add(key, reason);
            }
            return reason;
        }

        // Read the factory's rules before adding ours. A live item is assessed once;
        // settings and mutable state are still checked each time the callbacks run.
        internal static void Attach(GameItem item, string identifier)
        {
            if (!Runtime.Own || item == null || identifier == null)
                return;
            if (attached.TryGetValue(item, out _))
                return;
            Eligibility eligibility = Assess(item);
            attached.Add(item, eligibility);
            // Every item keeps our additive callbacks, including foreign and refused
            // goods, so the extra list can enable our rule live. A refused callback
            // answers no merge and capacity one; the game combines rules by OR and max.
            item.mayStackItemFunc += MayStack;
            item.maxSlotAmountItemFunc += (unit, inventory, slot) => MaxFor(unit, inventory);
        }

        // Splitting recreates an item from the directory; carry its changed state over.
        internal static void CopyUnit(GameItem from, GameItem to)
            => new UnitState(from, false).Apply(to, true);

        // TagSystem.Clone shares tag objects. Selling a split unit would otherwise
        // switch off ownership on the stack too, because the game mutates tags in place.
        internal static TagSystem OwnTags(TagSystem source)
        {
            TagSystem copy = new TagSystem();
            foreach (KeyValuePair<string, TagState> pair in source.dict)
                copy.dict[pair.Key] = pair.Value == null ? null : pair.Value.Clone();
            return copy;
        }

        internal static long Times(long value, int count)
        {
            if (count <= 1 || value <= 0)
                return value;
            if (value > long.MaxValue / count)
            {
                Report("overflow", "a stack's value was too large to multiply; the value of one unit is shown.");
                return value;
            }
            return value * count;
        }

        internal static string UseHint(GameItem item)
        {
            string hint = TextTable.Get(IsCard(item) ? TextKeys.TooltipCard : TextKeys.TooltipUse);
            bool requests = Bridge.Switch("requests_take_units"), barters = Bridge.Switch("barters_take_units");
            if (!Bridge.Switch("requests_refuse_stacks") || (requests && barters))
                return hint;
            return hint + " " + TextTable.Get(requests ? TextKeys.TooltipBarters
                : barters ? TextKeys.TooltipRequestsOnly : TextKeys.TooltipRequests);
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!Runtime.Own || builder == null || !IsStack(item))
                return;
            Line(builder, TextTable.Get(TextKeys.TooltipCount, item.unitCount));
            Line(builder, UseHint(item));
        }
    }
}

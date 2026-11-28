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
        private static readonly HashSet<(string Id, string Difference)> reportedDifferences =
            new HashSet<(string Id, string Difference)>();
        private static readonly Dictionary<string, string> tagDifferences = new Dictionary<string, string>();
        private static readonly ConditionalWeakTable<GameItem, object> attached =
            new ConditionalWeakTable<GameItem, object>();

        internal static void ResetReports()
        {
            reported.Clear();
            reportedUnsafe.Clear();
            reportedDifferences.Clear();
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
                if (!On || !IsStackable(a) || !IsStackable(b) || ReferenceEquals(a, b))
                    return false;
                if (a.identifier != b.identifier)
                    return false;
                if (!GeneralHelper.IsItemOwned(a) || !GeneralHelper.IsItemOwned(b))
                    return false;
                // A dialog or a drop handler may still hold the item to consume later.
                if (JustActivated(a) || JustActivated(b) || Later.Pending(a) || Later.Pending(b))
                    return false;
                string difference = Difference(a, b);
                if (difference == null)
                    return true;
                if (reportedDifferences.Add((a.identifier, difference)))
                    Report("differs:" + a.identifier + ":" + difference,
                        a.identifier + " did not stack because the two items differ in " + difference + ".");
                return false;
            }
            catch (Exception error)
            {
                Fault("the stacking check", error);
                return false;
            }
        }

        private sealed class Stamp
        {
            internal long At;
        }

        private static readonly ConditionalWeakTable<GameItem, Stamp> activated =
            new ConditionalWeakTable<GameItem, Stamp>();
        private static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        internal const long ActivationHoldMs = 120000;

        internal static void NoteActivation(GameItem item)
        {
            if (!HasState(item))
                return;
            activated.GetOrCreateValue(item).At = clock.ElapsedMilliseconds;
        }

        internal static bool JustActivated(GameItem item) =>
            item != null && activated.TryGetValue(item, out Stamp stamp)
                && clock.ElapsedMilliseconds - stamp.At < ActivationHoldMs;

        internal static bool BlocksActivation(GameItem item) =>
            (IsStack(item) && !ActivatesAsOne(item)) || OneUnit.InUse(item);

        internal static bool ActivatesAsOne(GameItem item) => IsStack(item) && UsedAtOnce.Contains(item.identifier);

        internal static int MaxFor(GameItem item, GameInventory inventory)
        {
            try
            {
                if (!On || !IsStackable(item) || !HoldsStacks(inventory))
                    return 1;
                int limit = Bridge.Setting(Rules.Category(item.itemTypes));
                if (!Bridge.IsBackpack(inventory))
                    return Rules.Limit(limit, false, 5);
                bool needs = Bridge.Switch("backpack_needs_upgrade");
                return Rules.BackpackLimit(limit, Bridge.Setting("backpack_max"),
                    needs ? Bridge.Upgrade(Bridge.Parent(inventory)) : 0, needs);
            }
            catch (Exception error)
            {
                Fault("the stack size check", error);
                return 1;
            }
        }

        internal static bool HoldsStacks(GameInventory inventory)
        {
            if (!(inventory is GameGridInventory))
                return false;
            if (Runtime.ShopGrid(inventory))
                return true;
            GameItem owner = Bridge.Parent(inventory);
            if (owner == null || !Bridge.Owned(owner))
                return false;
            if (Bridge.Backpack(owner) || Rules.ExtraPlace(owner.identifier) != null)
                return Bridge.Extra(inventory);
            return StorageIds.Contains(owner.identifier);
        }

        // The game's derived modifiedState is not saved. Compare the source state and
        // anything that keeping only one item would otherwise lose.
        internal static string Difference(GameItem a, GameItem b)
        {
            if (a.contentWindow != null || b.contentWindow != null)
                return "contents";
            if (!SameTypes(a.itemTypes, b.itemTypes))
                return "item types";
            if (!Features.Same(a.itemFeatures, b.itemFeatures))
                return "price features";
            if (a.name != b.name)
                return "name";
            if (a.customText != b.customText)
                return "custom text";
            if (a.shortDescription != b.shortDescription)
                return "description";
            if (a.spritePath != b.spritePath)
                return "appearance";
            if (a.unitValue != b.unitValue || a.unitBaseValue != b.unitBaseValue
                || a.lateUnitValue != b.lateUnitValue || a.backupUnitValue != b.backupUnitValue)
                return "value";
            return TagDifference(a.state, b.state) ?? TagDifference(b.state, a.state);
        }

        // Types are a set: duplicate names and order do not distinguish goods.
        private static bool SameTypes(List<string> left, List<string> right)
        {
            if (left != null)
                foreach (string type in left)
                    if (right == null || !right.Contains(type))
                        return false;
            if (right != null)
                foreach (string type in right)
                    if (left == null || !left.Contains(type))
                        return false;
            return true;
        }

        private static string TagDifference(TagSystem left, TagSystem right)
        {
            if (left == null || left.dict == null)
                return null;
            foreach (KeyValuePair<string, TagState> pair in left.dict)
            {
                TagState mine = pair.Value;
                if (mine == null || !mine.IsEnabled() || IgnoredTags.Contains(pair.Key))
                    continue;
                if (pair.Key == Rules.StatedWear && Bridge.Switch("ignore_stated_wear")
                    && Bridge.SameWear(left, right, true))
                    continue;
                TagState theirs = null;
                if (right != null && right.dict != null)
                    right.dict.TryGetValue(pair.Key, out theirs);
                if (theirs == null || !theirs.IsEnabled())
                    return TagReason(pair.Key);
                if (mine.GetString() != theirs.GetString() || mine.GetInt() != theirs.GetInt()
                    || mine.GetLong() != theirs.GetLong() || mine.GetBool() != theirs.GetBool()
                    || !mine.GetFloat().Equals(theirs.GetFloat()) || !mine.GetDouble().Equals(theirs.GetDouble()))
                    return TagReason(pair.Key);
            }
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

        // Creation callbacks are additive: the game accepts any stacking yes and uses
        // the largest slot capacity. Each live item gets our callbacks only once.
        internal static void Attach(GameItem item, string identifier)
        {
            if (!Runtime.Own || item == null || identifier == null || !IsStackable(item))
                return;
            if (attached.TryGetValue(item, out _))
                return;
            attached.Add(item, null);
            item.mayStackItemFunc += MayStack;
            item.maxSlotAmountItemFunc += (unit, inventory, slot) => MaxFor(unit, inventory);
        }

        // Splitting recreates an item from the directory; carry its changed state over.
        internal static void CopyUnit(GameItem from, GameItem to)
        {
            TagSystem state = from.state == null ? null : OwnTags(from.state);
            TagSystem modified = from.modifiedState == null ? null : OwnTags(from.modifiedState);
            List<string> types = from.itemTypes == null ? null : new List<string>(from.itemTypes);
            if (state != null)
                to.state = state;
            if (modified != null)
                to.modifiedState = modified;
            to.itemTypes = types;
            to.name = from.name;
            to.customText = from.customText;
            to.shortDescription = from.shortDescription;
            // The picture is looked up by this flag, so a changed flag needs the picture set again too.
            bool source = to.useSpriteFromMod != from.useSpriteFromMod;
            to.useSpriteFromMod = from.useSpriteFromMod;
            if (source || to.spritePath != from.spritePath || to.spriteAtlasPath != from.spriteAtlasPath)
                to.SetSprite(from.spriteAtlasPath, from.spritePath);
            to.unitValue = from.unitValue;
            to.unitBaseValue = from.unitBaseValue;
            to.lateUnitValue = from.lateUnitValue;
            to.backupUnitValue = from.backupUnitValue;
            to.itemFeatures = Features.CopiesFor(from.itemFeatures, to);
        }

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

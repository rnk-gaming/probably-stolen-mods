using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Economy asks about one tag at a time; remember its pair only for that comparison.
    internal static partial class Bridge
    {
        internal static Func<MethodInfo> FindCosmetic = () => AccessTools.Method("StationEconomy.Stacking:Cosmetic");
        internal static Func<MethodInfo> FindSameTags = () => AccessTools.Method("StationEconomy.Stacking:SameTags");
        internal static bool StampInstalled, PairInstalled;
        internal static Func<object, bool> EconomyCosmetic;
        internal static Func<TagSystem, bool> Stolen = tags => tags != null && tags.IsTag(Rules.StolenMark);
        internal static Func<TagSystem, bool> OwnedTags = tags => tags != null && tags.IsTag("IS_OWNED_TAG");
        internal static Func<TagSystem, string, bool> TagOn = (tags, key) => tags != null && tags.IsTag(key);
        internal static Func<TagSystem, string> Source = tags =>
        {
            if (tags?.dict == null || !tags.dict.TryGetValue(Rules.SourceId, out TagState tag) || tag == null)
                return null;
            return Rules.NamedSource(tags.IsTag(Rules.SourceId), tag.GetString());
        };
        internal static Func<TagSystem, bool> EmptyBottle = IsEmptyBottle;

        private static bool IsEmptyBottle(TagSystem tags)
        {
            if (tags?.dict == null || !tags.IsTag(Rules.LiquidContainer) || tags.IsTag("WINE_CONTAINER_TAG"))
                return false;
            // Read live amounts without constructing an iterator on every comparison.
            foreach (var tag in tags.dict)
                if (tag.Key != null && tag.Value != null
                    && tag.Key.StartsWith(Rules.PartPrefix, StringComparison.Ordinal) && tag.Value.GetInt() != 0)
                    return false;
            return true;
        }

        // Economy counts even switched-off tags; the own engine compares enabled tags.
        internal static bool SameWear(TagSystem a, TagSystem b, bool enabledOnly) =>
            Rules.HonestWear(Rules.StatedWear,
                WearInt(a, Rules.RealWear, enabledOnly), WearInt(b, Rules.RealWear, enabledOnly),
                WearInt(a, Rules.StatedWear, enabledOnly), WearInt(b, Rules.StatedWear, enabledOnly));

        private static int? WearInt(TagSystem tags, string key, bool enabledOnly) =>
            tags?.dict != null && tags.dict.TryGetValue(key, out TagState tag)
                && tag != null && (!enabledOnly || tag.IsEnabled()) ? tag.GetInt() : (int?)null;

        [ThreadStatic] private static int pairEmpty; // 0 not asked, 1 both empty, 2 not.
        [ThreadStatic] private static TagSystem pairA, pairB;
        [ThreadStatic] private static bool pairKnown;
        [ThreadStatic] private static (GameItem A, GameItem B) sellerItems;
        private static bool sellerInstalled;

        internal struct Pair
        {
            internal TagSystem A, B;
            internal bool Known;
            internal int Empty;
        }

        private static bool BothEmpty()
        {
            if (pairEmpty == 0)
                pairEmpty = EmptyBottle(pairA) && EmptyBottle(pairB) ? 1 : 2;
            return pairEmpty == 1;
        }

        internal static bool CosmeticFits(MethodInfo method) =>
            PatchSupport.MethodFits(method, typeof(bool), true, false, typeof(object));

        // A changed optional part must not disconnect the remaining bridge.
        private static void InstallStamp(Harmony harmony)
        {
            MethodInfo cosmetic = null, cosmeticPostfix = null;
            try
            {
                cosmetic = FindCosmetic();
                if (!CosmeticFits(cosmetic))
                {
                    Reject("stamp shape", "Station Economy's test for tags that do not matter is laid out differently; "
                        + "Probably a Farm Story's visit stamp still keeps goods apart.");
                    return;
                }
                cosmeticPostfix = AccessTools.Method(typeof(Bridge), nameof(CosmeticPostfix));
                harmony.Patch(cosmetic, postfix: new HarmonyMethod(cosmeticPostfix));
                EconomyCosmetic = (Func<object, bool>)cosmetic.CreateDelegate(typeof(Func<object, bool>));
                StampInstalled = true;
            }
            catch (Exception error)
            {
                StampInstalled = false;
                EconomyCosmetic = null;
                Remove(harmony, cosmetic, cosmeticPostfix);
                Fault("ignoring the visit stamp", error);
                return;
            }
            InstallPair(harmony);
        }

        private static void InstallPair(Harmony harmony)
        {
            MethodInfo same = null, samePrefix = null, sameFinalizer = null;
            try
            {
                same = FindSameTags();
                if (!SameTagsFits(same))
                {
                    Reject("pair shape", "Station Economy's comparison of two items' tags is laid out differently; "
                        + "an empty stolen mark still keeps goods apart.");
                    return;
                }
                samePrefix = AccessTools.Method(typeof(Bridge), nameof(SameTagsPrefix));
                sameFinalizer = AccessTools.Method(typeof(Bridge), nameof(SameTagsFinalizer));
                harmony.Patch(same, prefix: new HarmonyMethod(samePrefix), finalizer: new HarmonyMethod(sameFinalizer));
                PairInstalled = true;
            }
            catch (Exception error)
            {
                PairInstalled = false;
                Remove(harmony, same, samePrefix);
                Remove(harmony, same, sameFinalizer);
                Fault("ignoring an empty stolen mark", error);
            }
        }

        internal static bool SameTagsFits(MethodInfo method) =>
            PatchSupport.MethodFits(method, typeof(bool), true, false, typeof(TagSystem), typeof(TagSystem));

        // SameTags has no item references. Only Identical can tell us whose features to check.
        private static void InstallSellerItems(Harmony harmony)
        {
            MethodInfo target = null, prefix = null, postfix = null, final = null;
            try
            {
                if (!GameShape.SellerMarksReady)
                    return;
                target = AppraisalGuard.FindIdentical();
                if (!AppraisalGuard.Fits(AppraisalGuard.FindType(), target))
                {
                    Reject("seller comparison", "Station Economy's item comparison has changed. "
                        + "Seller and price marks still keep goods apart, and possible fakes can stack.");
                    return;
                }
                prefix = AccessTools.Method(typeof(Bridge), nameof(SellerPrefix));
                postfix = AccessTools.Method(typeof(Bridge), nameof(SellerPostfix));
                final = AccessTools.Method(typeof(Bridge), nameof(SellerFinalizer));
                harmony.Patch(target, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix),
                    finalizer: new HarmonyMethod(final));
                sellerInstalled = true;
            }
            catch (Exception error)
            {
                sellerInstalled = false;
                Remove(harmony, target, prefix);
                Remove(harmony, target, postfix);
                Remove(harmony, target, final);
                Fault("connecting seller marks to Station Economy", error);
            }
        }

        private static void SellerPrefix(GameItem __0, GameItem __1, out (GameItem, GameItem) __state)
        {
            __state = sellerItems;
            sellerItems = (__0, __1);
        }

        private static void SellerPostfix(GameItem __0, GameItem __1, ref bool __result)
        {
            try
            {
                if (__result && sellerInstalled && Active && Switch("enabled")
                    && (Features.PossibleFake(__0) || Features.PossibleFake(__1)))
                {
                    __result = false;
                    Report(Rules.FakePaid, Rules.FakeReason);
                }
            }
            catch (Exception error) { Fault("keeping possible fakes apart", error); }
        }

        private static void SellerFinalizer((GameItem, GameItem) __state) => sellerItems = __state;

        private static bool IgnoreSellerNote(string key)
        {
            var (a, b) = sellerItems;
            if (!sellerInstalled || a == null || b == null || !Switch("enabled") || !Switch("ignore_visit_stamp"))
                return false;
            // A nested tag comparison can concern other items. Never borrow the outer pair's answer.
            bool same = ReferenceEquals(pairA, a.state) && ReferenceEquals(pairB, b.state)
                || ReferenceEquals(pairA, b.state) && ReferenceEquals(pairB, a.state);
            return Rules.SellerNote(true, key, same,
                Features.NeedsSeller(a.state, a.modifiedState, a.itemFeatures),
                Features.NeedsSeller(b.state, b.modifiedState, b.itemFeatures));
        }

        // A comparison can nest inside another. Its finalizer restores the outer pair
        // without catching the other mod's own exception.
        private static void SameTagsPrefix(TagSystem __0, TagSystem __1, out Pair __state)
        {
            __state = new Pair { A = pairA, B = pairB, Known = pairKnown, Empty = pairEmpty };
            pairA = __0;
            pairB = __1;
            pairKnown = true;
            pairEmpty = 0;
        }

        private static void SameTagsFinalizer(Pair __state)
        {
            pairA = __state.A;
            pairB = __state.B;
            pairKnown = __state.Known;
            pairEmpty = __state.Empty;
        }

        // Reuse the feed's live context for diagnostic reads after Identical has returned.
        internal static void DescribeEconomyTags(GameItem a, GameItem b,
            System.Collections.Generic.List<(string Text, string Key)> lines)
        {
            SellerPrefix(a, b, out var sellers);
            SameTagsPrefix(a.state, b.state, out Pair pair);
            try
            { StackRefusalDetail.EconomyTags(a, b, lines); }
            finally
            {
                SameTagsFinalizer(pair);
                SellerFinalizer(sellers);
            }
        }

        private static void CosmeticPostfix(object __0, ref bool __result)
        {
            if (__result || !StampInstalled || !Active || !(__0 is string key))
                return;
            try
            {
                if (key == Rules.PinTag)
                {
                    __result = sweepDepth == 0 && Switch("enabled");
                    return;
                }
                if (Rules.FittedMark(key))
                    __result = Switch("enabled");
                else if (key == Rules.VisitStamp)
                    __result = Rules.Cosmetic(false, Switch("enabled") && Switch("ignore_visit_stamp"), key);
                else if (key == Rules.SourceTable)
                    __result = PairInstalled && Rules.SourceNote(Switch("enabled") && Switch("ignore_visit_stamp"),
                        key, pairKnown, OwnedTags(pairA), OwnedTags(pairB));
                else if (PairInstalled && pairKnown && Rules.SellerKey(key))
                    __result = IgnoreSellerNote(key);
                else if (PairInstalled && pairKnown && Rules.StolenKey(key))
                    __result = Rules.EmptyStolenMark(Switch("enabled") && Switch("ignore_empty_stolen_mark"),
                        key, true, Stolen(pairA), Stolen(pairB));
                else if (PairInstalled && pairKnown && Rules.BottleStateKey(key))
                    __result = Switch("enabled") && Switch("ignore_empty_bottle_state")
                        && (!Rules.BottleTypeKey(key) || TagOn(pairA, key) || TagOn(pairB, key))
                        && Rules.EmptyBottleState(true, key, true, BothEmpty(), BothEmpty());
                else if (PairInstalled && pairKnown && Rules.SourceKey(key))
                    __result = Rules.PhoneOrderMark(Switch("enabled") && Switch("ignore_phone_order_mark"),
                        true, Source(pairA), Source(pairB));
                else if (PairInstalled && pairKnown && key == Rules.StatedWear)
                    __result = Switch("enabled") && Switch("ignore_stated_wear") && SameWear(pairA, pairB, false);

                if (!__result && PairInstalled && pairKnown
                    && Rules.IgnoreSwitchedOffTag(key, Rules.StoredTag(pairA, key), Rules.StoredTag(pairB, key)))
                    __result = Switch("enabled");
            }
            catch (Exception error)
            {
                Fault("judging a tag that may not matter", error);
            }
        }
    }
}

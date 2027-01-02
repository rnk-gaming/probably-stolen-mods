using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal sealed partial class UnitSites
    {
        private const string Gifts = "Vanilla Food Expansion story gifts";
        private const string Donations = "Farm Story Flower donations";
        internal static Func<string, bool> QuestRunning = id => ModHelper.IsModRunning(id);
        internal static Func<Type> FindStory = () =>
            QuestType(AccessTools.TypeByName("VfePatch27.QuestStory"), "VfePatch27");
        internal static Func<Type> FindFlower = () =>
            QuestType(AccessTools.TypeByName("AgriExpansion.Flower"), "AgriExpansion");
        internal static Func<List<GameItem>> QuestItems = () => EmporiumEntry.Instance.GetAllItems();
        private static Func<string, GameItem> heldGift;
        [ThreadStatic] private static bool originalGift;

        private static Type QuestType(Type type, string assembly) =>
            type?.Assembly.GetName().Name == assembly ? type : null;

        private static MethodInfo QuestMethod(Type type, string name) =>
            type != null && type.IsAbstract && type.IsSealed && !type.IsGenericType
                ? type.GetTypeInfo().GetDeclaredMethod(name) : null;

        internal static void InstallQuests()
        {
            Install(Gifts, sites =>
            {
                if (QuestRunning("visual_probe_20261031_three"))
                    sites.StoryGifts(FindStory());
            });
            if (Runtime.Mode == StackMode.Economy)
                Install(Donations, sites =>
                {
                    if (QuestRunning("agri_expansion"))
                        sites.FlowerDonations(FindFlower());
                });
        }

        private void StoryGifts(Type type)
        {
            MethodInfo held = QuestMethod(type, "Held");
            MethodInfo consume = QuestMethod(type, "Consume");
            bool byId = MemberShape.Method(consume, typeof(bool), true, false, typeof(string));
            bool byItem = MemberShape.Method(consume, typeof(bool), true, false, typeof(GameItem));
            if (!MemberShape.Method(held, typeof(GameItem), true, false, typeof(string))
                || !(byId || byItem || MemberShape.Method(consume, typeof(void), true, false, typeof(GameItem))))
            {
                Bridge.Reject(Gifts, "QuestStory.Held or Consume has changed. Split off single gifts first.");
                return;
            }
            // Never offer a stack until its destructive consumer is protected.
            if (byId)
            {
                heldGift = (Func<string, GameItem>)held.CreateDelegate(typeof(Func<string, GameItem>));
                Wrap(consume, Hook(nameof(GiveById)), Hook(nameof(EndGift)));
            }
            else
                Wrap(consume, Hook(byItem ? nameof(GiveItem) : nameof(GiveWithoutResult)));
            Wrap(held, null, postfix: Hook(nameof(FindGift)));
        }

        private static bool GiftStack(GameItem item) => EngineRules.IsStack(item) && Bridge.Owned(item);

        private static void FindGift(string __0, ref GameItem __result)
        {
            try
            {
                if (__result != null || originalGift || !Live(Gifts) || !Enabled || string.IsNullOrEmpty(__0))
                    return;
                foreach (GameItem item in QuestItems())
                    if (item?.identifier == __0 && GiftStack(item))
                    {
                        __result = item;
                        return;
                    }
            }
            catch (Exception error) { Bridge.Fault("finding a story gift", error); }
        }

        private static bool GiveById(string __0, ref bool __result, out bool __state)
        {
            __state = originalGift;
            // If our lookup fails, the original Consume must see only its own single-item answer.
            bool enabled = false;
            try
            { enabled = Live(Gifts) && Enabled; }
            catch (Exception error) { Bridge.Fault("checking story gifts", error); }
            // This call belongs to the other mod. Its exceptions must reach the caller.
            if (enabled && !GiveItem(heldGift(__0), ref __result))
                return false;
            originalGift = true;
            return true;
        }

        private static void EndGift(bool __state) => originalGift = __state;

        private static bool GiveItem(GameItem __0, ref bool __result)
        {
            if (GiveWithoutResult(__0))
                return true;
            __result = true;
            return false;
        }

        private static bool GiveWithoutResult(GameItem __0)
        {
            try
            {
                if (Live(Gifts) && Enabled && GiftStack(__0))
                    return !OneUnit.Take(__0, 1, destroyIfUnchanged: false);
            }
            catch (Exception error) { Bridge.Fault("taking a story gift", error); }
            return true;
        }

        private void FlowerDonations(Type type)
        {
            MethodInfo give = QuestMethod(type, "Give");
            if (!MemberShape.Method(give, typeof(void), true, false, typeof(GameItem), typeof(GameItem))
                || !give.IsPrivate)
            {
                Bridge.Reject(Donations, "Flower.Give has changed. Donate single items to Flower.");
                return;
            }
            Wrap(give, Hook(nameof(BeforeDonation)), final: Hook(nameof(AfterDonation)));
        }

        [ThreadStatic] private static Donation donation;

        private sealed class Donation
        {
            internal Donation Outer;
            internal GameItem Source;
            internal int Count, Reserved;
            internal bool Spent;
        }

        private static void BeforeDonation(GameItem __0, out Donation __state)
        {
            __state = null;
            try
            {
                if (!Live(Donations) || !Bridge.InEconomy || !UnitCandidate.IsStack(__0))
                    return;
                int count = __0.unitCount;
                donation = __state = new Donation { Outer = donation, Source = __0, Count = count };
                int offered = WholeStack.Offered(__0, count);
                if (offered == count)
                    return;
                try
                { RestGuard.SetCount(__0, offered); }
                finally
                {
                    // A setter can throw after storing the smaller count.
                    if (__0.unitCount == offered)
                        __state.Reserved = count - offered;
                }
            }
            catch (Exception error) { Bridge.Fault("counting a Flower donation", error); }
        }

        // Destruction spends everything Flower saw. Only a partial drag needs to keep the item in its slot.
        internal static bool KeepDonationRemainder(GameItem item)
        {
            if (donation == null || !ReferenceEquals(donation.Source, item))
                return false;
            donation.Spent = true;
            return donation.Reserved > 0;
        }

        private static void AfterDonation(Donation __state)
        {
            if (__state == null)
                return;
            donation = __state.Outer;
            try
            {
                GameItem source = __state.Source;
                bool partial = __state.Reserved > 0;
                bool spent = __state.Spent || (!partial && RestGuard.Gone(source));
                int left = __state.Reserved + (spent ? 0 : source.unitCount);
                // Discard Economy's snapshot before restoring the count or redrawing can fail.
                if (left < __state.Count)
                    TargetFrames.ForgetConsumedStack(source);
                if (partial)
                    RestGuard.RestoreCount(source, left);
                if (left > 0 && left < __state.Count)
                    PaidPrice.KeepShare(source, __state.Count);
                if (partial)
                    Runtime.Redraw(source);
            }
            catch (Exception error) { Bridge.Fault("settling a Flower donation", error); }
        }
    }
}

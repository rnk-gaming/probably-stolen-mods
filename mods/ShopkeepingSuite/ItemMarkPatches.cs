using System;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static partial class Marks
    {
        internal static void Postfix(GameItem __0, ref Color? __result)
        {
            try
            {
                if (__0 == null || !Settings.On("enabled") || !Settings.On("marks_data")
                || (!Settings.On("mark_same_kind") && !Settings.On("mark_risk") && !Settings.On("mark_inspection")
                    && !Settings.On("mark_wanted")))
                {
                    RememberOriginal(__0, __result.HasValue);
                    return;
                }

                if (OutsideShop && !Rules.WantedOutside(Buyer, Settings.RuleEnabled)
                    || Hidden || !Settings.On("ownership_data"))
                {
                    RememberOriginal(__0, __result.HasValue);
                    return;
                }

                if (!SearchPreview.Value && sorting.Count == 0 && (Client == null || !Settings.On("customer_data")))
                {
                    if (!Settings.On("mark_risk") || Owned(__0))
                    {
                        RememberOriginal(__0, __result.HasValue);
                        return;
                    }
                }

                if (__result.HasValue)
                {
                    Drawn native = drawn.GetOrCreateValue(__0);
                    native.Engine = true;
                    native.Kind = MarkKind.None;
                    native.Revision++;
                    return;
                }

                ApplyMark(__0, ref __result);
            }
            catch (Exception error)
            {
                // The game will draw its original answer. Do not remember our failed
                // prediction as though it reached the screen.
                try
                {
                    if (__0 != null)
                    {
                        Drawn state = drawn.GetOrCreateValue(__0);
                        state.Engine = __result.HasValue;
                        state.Kind = MarkKind.None;
                        state.Revision++;
                    }
                }
                catch (Exception)
                {
                }

                SuiteMod.Fault("item mark", error);
            }
        }

        // Keep the game's own animal mark, but draw our marks separately with shapes.
        internal static void ColourPostfix(GameItem __0, ref Color? __result)
        {
            bool native = __result.HasValue;
            Postfix(__0, ref __result);
            if (!native)
                __result = null;
        }

        internal static Action<GameItem, int, int> DrawVisual = MarkArt.Draw;
        internal static void Paint(GameItemElement __instance)
        {
            Prices.Paint(__instance);
            try
            {
                int size = MarkArt.Size(Settings.Size());
                PaintChip(__instance, size);
                int kind = __instance != null && drawn.TryGetValue(__instance, out Drawn state) && !state.Engine
                && !Hidden && Settings.On("enabled") && Settings.On("marks_data")
                    ? (int)state.Kind : 0;
                DrawVisual(__instance, kind, size);
            }
            catch (Exception error)
            {
                try
                {
                    MarkArt.Hide(__instance);
                }
                catch (Exception)
                {
                }

                SuiteMod.Fault("drawing mark shape", error);
            }
        }

        private static void PaintChip(GameItem item, int size)
        {
            try
            {
                if (item == null)
                    return;
                bool? chip = ChipOwned.Paint(item, size);
                if (chip == true)
                {
                    Drawn state = drawn.GetOrCreateValue(item);
                    state.Chip = true;
                    state.Size = size;
                }
                else if (chip == false && drawn.TryGetValue(item, out Drawn previous))
                    previous.Chip = false;
            }
            catch (Exception error)
            {
                ChipOwned.Fault(error);
            }
        }

        private static void RememberOriginal(GameItem item, bool engine)
        {
            // Keep an existing drawing truthful on the allocation-free early path.
            if (item != null && drawn.TryGetValue(item, out Drawn state))
            {
                state.Engine = engine;
                state.Kind = MarkKind.None;
                state.Revision++;
            }
        }

        private static void ApplyMark(GameItem __0, ref Color? __result)
        {
            MarkKind kind = Rules.Mark(ReadFacts(__0, false), Settings.RuleEnabled);
            Color? next = kind == MarkKind.None ? (Color?)null : Colour((int)kind);
            Drawn state;
            if (kind == MarkKind.None)
            {
                if (!drawn.TryGetValue(__0, out state))
                    return;
            }
            else
                state = drawn.GetOrCreateValue(__0);
            state.Engine = false;
            state.Kind = kind;
            state.Revision++;
            __result = next;
        }
    }
}

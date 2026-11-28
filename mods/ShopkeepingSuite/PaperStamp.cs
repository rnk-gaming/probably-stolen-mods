using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ShopkeepingSuite
{
    internal static partial class PaperWindow
    {
        private sealed class StampRect
        {
            internal UnityEngine.RectTransform Rect;
            internal UnityEngine.Vector2 Pivot;
            internal UnityEngine.Vector3 Position;
            internal UnityEngine.Quaternion Rotation;
            internal void Restore()
            {
                if (Rect != null)
                {
                    Rect.pivot = Pivot;
                    Rect.localPosition = Position;
                    Rect.localRotation = Rotation;
                }
            }
        }

        private sealed class StampTurn
        {
            private readonly PaperUI paper;
            private readonly ConditionalWeakTable<UnityEngine.RectTransform,
                StampRect> original = new ConditionalWeakTable<UnityEngine.RectTransform, StampRect>();
            private readonly List<StampRect> active = new List<StampRect>();
            internal StampTurn(PaperUI paper)
            {
                this.paper = paper;
            }

            internal void PageShown() => active.Clear();
            internal void Upright()
            {
                foreach (StampRect saved in active)
                {
                    try
                    {
                        saved.Restore();
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            internal void Rotate(string id, float angle)
            {
                if (!canRotate || !hasElement(paper, id))
                    return;
                CustomUIElement element = getElement(paper, id);
                if (element == null)
                    return;
                UnityEngine.RectTransform rect = getRect(element);
                if (rect == null)
                    return;
                float width = rect.rect.width, height = rect.rect.height;
                if (!PaperRules.CanTurn(width, height, rect.anchorMin == rect.anchorMax))
                    return;
                StampRect saved = original.GetValue(rect, r => new StampRect
                {
                    Rect = r,
                    Pivot = r.pivot,
                    Position = r.localPosition,
                    Rotation = r.localRotation
                });
                if (!active.Contains(saved))
                    active.Add(saved);
                // Derive every position from the upright rectangle, so a repeated
                // PageShown on the same engine object cannot accumulate an offset.
                float[] shift = PaperRules.CentreShift(width, height, saved.Pivot.x, saved.Pivot.y);
                var position = saved.Position + saved.Rotation * new UnityEngine.Vector3(shift[0], shift[1], 0);
                if (id == ClosedLabelId)
                {
                    float[] stamp = PaperRules.StampGeometry();
                    position += new UnityEngine.Vector3((stamp[5] - PaperRules.StampCentreX) * width / PaperRules.
                        StampWidth, -(stamp[6] - (PaperRules.StampCentreY
                        + PaperRules.LetteringBelow)) * height / PaperRules.LetteringHeight, 0);
                }

                rect.pivot = new UnityEngine.Vector2(.5f, .5f);
                rect.localPosition = position;
                var rotation = UnityEngine.Quaternion.Euler(0, 0, angle);
                if (rect.localRotation != rotation)
                    rect.localRotation = rotation;
            }
        }
    }
}

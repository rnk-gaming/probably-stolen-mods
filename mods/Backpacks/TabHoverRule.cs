namespace Backpacks
{
    // Independent of Unity: one selection per hover, tolerating one missed frame.
    internal sealed class TabHoverRule
    {
        private object strip;
        private int index = -1;
        private double since;
        private bool chosen;
        private int missingFrames;
        internal bool Tick(double now, bool dragging, object target, int page, int selected)
        {
            if (!dragging)
            {
                Reset();
                return false;
            }
            if (target == null || page < 0)
            {
                if (++missingFrames >= 2)
                    Reset();
                return false;
            }
            missingFrames = 0;
            if (!ReferenceEquals(strip, target) || index != page || now < since)
            {
                strip = target;
                index = page;
                since = now;
                chosen = false;
            }
            if (chosen || page == selected || now < since + 0.35)
                return false;
            chosen = true;
            return true;
        }
        internal void Reset()
        {
            strip = null;
            index = -1;
            chosen = false;
            missingFrames = 0;
        }
    }
}

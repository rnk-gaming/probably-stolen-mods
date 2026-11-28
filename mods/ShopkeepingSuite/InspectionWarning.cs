namespace ShopkeepingSuite
{
    // The mark queue already visits the shop after arrivals, moves and its one-second poll.
    // Publish only a completed batch; the frame path reads this answer without walking items.
    internal static class InspectionWarning
    {
        private static bool found, pending, collecting;
        internal static bool Eligible => Marks.Security && Marks.Client != null && !Marks.OutsideShop
            && !Marks.ShutterClosed && Settings.On("enabled") && Settings.On("mark_inspection")
            && Settings.On("ownership_data") && Settings.On("customer_data");
        internal static bool Active => Eligible && found;

        internal static void Begin()
        {
            pending = false;
            collecting = true;
        }
        internal static void Abort() => collecting = false;

        internal static void Observe(GameItem item)
        {
            if (pending || !Eligible || !Marks.Owned(item))
                return;
            InspectionAnswer answer = InspectionSearch.Get(item, Marks.Client, true);
            pending = answer.Found || answer.Holds > 0;
        }

        internal static void Complete()
        {
            if (collecting)
                found = pending;
            collecting = false;
        }
        internal static void Reset() => found = pending = collecting = false;
    }
}

namespace Stacking
{
    // Default game operations. Each guard keeps its own replaceable delegate so an
    // offline test can isolate a transaction without changing another guard's seam.
    internal static class ItemAccess
    {
        internal static int Count(GameItem item) => item.unitCount;
        internal static void SetCount(GameItem item, int count) => item.unitCount = count;
        internal static bool Gone(GameItem item) => item is GameItemElement element && element.IsDestroyed();
        internal static void Destroy(GameItem item) => item.Destroy();
        internal static void Redraw(GameItem item) => item.Validate();
        internal static void RedrawCurrent(GameItem item) => Runtime.Redraw(item);
    }
}

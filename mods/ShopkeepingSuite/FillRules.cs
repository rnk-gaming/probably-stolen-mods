namespace ShopkeepingSuite
{
    internal enum FillAction { Stop, FillInPlace, SplitOne }

    internal static class FillRules
    {
        internal static FillAction Next(int count, bool targetEmpty) => targetEmpty || count < 1 ? FillAction.Stop
            : count == 1 ? FillAction.FillInPlace : FillAction.SplitOne;
    }
}

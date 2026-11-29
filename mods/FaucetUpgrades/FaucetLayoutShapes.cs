namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static bool CheckLayoutMethods() =>
            Method(typeof(GridPixelElement).GetMethod("GetElement", new[] { typeof(int), typeof(int) }),
                typeof(GridPixelElement), "GetElement", false, typeof(PixelElement), typeof(int), typeof(int))
            && Method(typeof(GridPixelElement).GetMethod("Detach", new[] { typeof(PixelElement) }),
                typeof(GridPixelElement), "Detach", false, typeof(bool), typeof(PixelElement))
            && Method(typeof(GridPixelElement).GetMethod("AttachPos",
                new[] { typeof(PixelElement), typeof(int), typeof(int) }),
                typeof(GridPixelElement), "AttachPos", false, typeof(bool),
                typeof(PixelElement), typeof(int), typeof(int))
            && Method(typeof(MachineryStack).GetMethod("Detach", new[] { typeof(PixelElement) }),
                typeof(MachineryStack), "Detach", false, typeof(bool), typeof(PixelElement))
            && Method(typeof(MachineryStack).GetMethod("Add", new[] { typeof(PixelElement) }),
                typeof(MachineryStack), "Add", false, typeof(MachineryStack), typeof(PixelElement));
    }
}

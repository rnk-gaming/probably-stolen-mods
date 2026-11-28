namespace ShopkeepingSuite
{
    internal static class FillDrop
    {
        internal sealed class Scope
        {
            internal GameItem Source, Target;
            internal Scope Previous;
        }

        [System.ThreadStatic]
        private static Scope active;

        internal static bool Prefix(GameItem __instance, GameItem __0, out Scope __state)
        {
            __state = null;
            for (Scope scope = active; scope != null; scope = scope.Previous)
                if (ReferenceEquals(scope.Source, __instance) && ReferenceEquals(scope.Target, __0))
                    return false;
            bool original = ContainerFill.Handle(__instance, __0, out bool attempted);
            if (attempted)
            {
                __state = new Scope { Source = __instance, Target = __0, Previous = active };
                active = __state;
            }
            return original;
        }

        // Stacking's finalizer may call Target again. Keep the drop's limit until all its calls have returned.
        internal static void Finalizer(Scope __state)
        {
            if (__state != null)
                active = __state.Previous;
        }
    }
}

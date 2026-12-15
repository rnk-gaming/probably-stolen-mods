using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Stacking
{
    internal static class StackCallbackOwners
    {
        internal static bool HasCallbacks(GameItem item) =>
            item.mayStackItemFunc != null || item.maxSlotAmountItemFunc != null;

        private sealed class Owners
        {
            internal Assembly[] Foreign;
        }

        // Delegates are immutable. Weak keys let discarded items and their callbacks go.
        private static readonly ConditionalWeakTable<Delegate, Owners> callbackOwners =
            new ConditionalWeakTable<Delegate, Owners>();

        internal static Assembly[] Foreign(Delegate callbacks)
        {
            if (callbacks == null)
                return Array.Empty<Assembly>();
            if (!callbackOwners.TryGetValue(callbacks, out Owners owners))
                owners = callbackOwners.GetValue(callbacks, Find);
            return owners.Foreign;
        }

        private static Owners Find(Delegate callbacks)
        {
            var assemblies = new List<Assembly>();
            foreach (Delegate callback in callbacks.GetInvocationList())
            {
                Assembly assembly = callback.Method.Module.Assembly;
                if (assembly != typeof(StackCallbackOwners).Assembly && !assemblies.Contains(assembly))
                    assemblies.Add(assembly);
            }
            return new Owners { Foreign = assemblies.ToArray() };
        }
    }
}

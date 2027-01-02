using System;
using System.Reflection;

namespace ShopkeepingSuite
{
    internal sealed class Target
    {
        internal string Feature, Name;
        internal MethodInfo Method, Patch, Finalizer;
        internal Type Returns;
        internal bool Static;
        internal bool Prefix;
        internal bool SearchTraversal;
        internal Type[] Arguments;
    }

    internal sealed class PriceField
    {
        internal string Name;
        internal FieldInfo Field;
        internal Type Type;
    }
}

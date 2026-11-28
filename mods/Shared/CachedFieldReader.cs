using System;
using System.Reflection;
using HarmonyLib;

namespace LocalMods
{
    // Binding follows the mod's shape gate; these delegates always read the live field value.
    internal static class CachedFieldReader
    {
        internal static Func<TInstance, TValue> Instance<TInstance, TValue>(FieldInfo field)
            where TInstance : class
        {
            AccessTools.FieldRef<TInstance, TValue> read = AccessTools.FieldRefAccess<TInstance, TValue>(field);
            return instance => read(instance);
        }

        internal static AccessTools.FieldRef<T> Static<T>(FieldInfo field) =>
            AccessTools.StaticFieldRefAccess<T>(field);

        // Only binding faults select reflection. A later read fault still belongs to the caller's patch guard.
        internal static TReader Bind<TReader>(FieldInfo field, Func<FieldInfo, TReader> bind,
            Action<Exception> report) where TReader : class
        {
            try
            {
                return bind(field);
            }
            catch (Exception error)
            {
                try
                {
                    report(error);
                }
                catch (Exception)
                {
                }
                return null;
            }
        }

        internal static T Read<T>(FieldInfo field, AccessTools.FieldRef<T> read) =>
            read == null ? (T)field.GetValue(null) : read();
    }
}

using System;
using System.Collections.Generic;

namespace LocalMods
{
    // Callers own the keys and their lifetime, message wording and gameplay side effects.
    internal static class FaultGuard
    {
        internal static void Report(ref bool reported, string key, Action<string, Exception> write, Exception error)
        {
            try
            {
                if (reported)
                    return;
                reported = true;
                write?.Invoke(key, error);
            }
            catch (Exception)
            {
            }
        }

        internal static void Report(HashSet<string> reported, string key,
            Action<string, Exception> write, Exception error)
        {
            try
            {
                if (reported.Add(key))
                    write?.Invoke(key, error);
            }
            catch (Exception)
            {
                // A failed logger must never escape into a game callback.
            }
        }

        internal static void Report(HashSet<string> reported, string key, string message,
            Action<string> log, string prefix = "")
        {
            try
            {
                if (reported.Add(key))
                    log?.Invoke(prefix + message);
            }
            catch (Exception)
            {
            }
        }

        internal static void Run(string where, Action action, Action<string, Exception> fault)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                Notify(fault, where, error);
            }
        }

        internal static T Run<T>(string where, Func<T> read, T fallback, Action<string, Exception> fault)
        {
            try
            {
                return read();
            }
            catch (Exception error)
            {
                Notify(fault, where, error);
                return fallback;
            }
        }

        // Arguments keep repeated tooltip and inventory callbacks free of captured closures.
        internal static void Run<T>(string where, T value, Action<T> action, Action<string, Exception> fault)
        {
            try
            {
                action(value);
            }
            catch (Exception error)
            {
                Notify(fault, where, error);
            }
        }

        internal static void Run<TFirst, TSecond>(string where, TFirst first, TSecond second,
            Action<TFirst, TSecond> action, Action<string, Exception> fault)
        {
            try
            {
                action(first, second);
            }
            catch (Exception error)
            {
                Notify(fault, where, error);
            }
        }

        private static void Notify(Action<string, Exception> fault, string where, Exception error)
        {
            try
            {
                fault?.Invoke(where, error);
            }
            catch (Exception)
            {
                // Preserve the guard's fallback even when reporting itself fails.
            }
        }
    }
}

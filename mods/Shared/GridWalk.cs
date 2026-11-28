using System;
using System.Collections.Generic;

namespace LocalMods
{
    internal static class GridWalk
    {
        // A visited set bounds cyclic graphs; stopping at items keeps nested containers separate.
        internal static List<T> Pages<T>(T root, Func<T, IEnumerable<T>> children,
            Func<T, bool> item, Func<T, bool> grid) where T : class
        {
            var result = new List<T>();
            var queue = new Queue<T>();
            var seen = new HashSet<T>();
            if (root != null)
                queue.Enqueue(root);
            while (queue.Count > 0)
            {
                T node = queue.Dequeue();
                if (node == null || !seen.Add(node) || item(node))
                    continue;
                if (grid(node))
                {
                    result.Add(node);
                    continue;
                }
                IEnumerable<T> next = children(node);
                if (next != null)
                    foreach (T child in next)
                        queue.Enqueue(child);
            }
            return result;
        }
    }
}

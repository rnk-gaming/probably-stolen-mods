using System;
using System.Collections.Generic;

namespace Perks
{
    // Item contents can change between price previews. Reuse scratch space, not answers.
    // A separate leased buffer also keeps nested calls and different threads independent.
    internal sealed class ContentWalk
    {
        [ThreadStatic] private static ContentWalk available;
        private ContentWalk next;
        private readonly HashSet<GraphNodeStorage> seen = new HashSet<GraphNodeStorage>();
        private readonly Stack<GraphNodeStorage> pending = new Stack<GraphNodeStorage>();

        internal static bool ContainsItem(GameItem item)
        {
            ContentWalk walk = available ?? new ContentWalk();
            available = walk.next;
            walk.next = null;
            try
            { return walk.Search(item); }
            finally
            {
                // Clear even on early success or a failed child read; retain no game objects.
                walk.seen.Clear();
                walk.pending.Clear();
                walk.next = available;
                available = walk;
            }
        }

        private bool Search(GameItem item)
        {
            PushChildren(item);
            while (pending.Count > 0)
            {
                GraphNodeStorage node = pending.Pop();
                if (node == null || !seen.Add(node))
                    continue;
                if (node is GameItem)
                    return true;
                PushChildren(node);
            }
            return false;
        }

        private void PushChildren(GraphNodeStorage node)
        {
            if (node.children != null)
                foreach (GraphNodeStorage child in node.children)
                    pending.Push(child);
        }
    }
}

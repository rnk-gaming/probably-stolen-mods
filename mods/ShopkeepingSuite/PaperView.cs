using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    // Replaceable engine boundary; the window controller can be exercised without Unity.
    internal sealed class PaperView
    {
        internal Func<bool> Alive, Visible;
        internal Func<int> Current;
        internal Action<int> Select;
        internal Action<string, string> Text;
        internal Action<string, bool> Visibility = (_, __) =>
        {
        };
        internal Action<string, float> Rotate = (_, __) =>
        {
        };
        internal Action Upright = () =>
        {
        };
        internal Action Close;
        internal readonly Dictionary<(int Tab, int Part, string Id), string> ShownText = new Dictionary<(int, int,
            string), string>();
        private readonly Dictionary<(int Tab, int Part, string Id), bool> shownVisibility = new Dictionary<(int,
            int, string), bool>();
        private readonly HashSet<string> turned = new HashSet<string>();
        private int turnTab = -1, turnPart = -1;
        internal void PageShown()
        {
            turnTab = turnPart = -1;
            turned.Clear();
            ShownText.Clear();
            shownVisibility.Clear();
        }

        internal void TurnOnce(WindowPage page, string id, float angle)
        {
            ObservePage(page);
            if (turned.Contains(id))
                return;
            Rotate(id, angle);
            turned.Add(id);
        }

        internal void ObservePage(WindowPage page)
        {
            if (turnTab == page.Tab && turnPart == page.Part)
                return;
            turned.Clear();
            turnTab = page.Tab;
            turnPart = page.Part;
        }

        internal void SetVisible(WindowPage page, string id, bool visible)
        {
            var key = (page.Tab, page.Part, id);
            if (shownVisibility.TryGetValue(key, out bool shown) && shown == visible)
                return;
            Visibility(id, visible);
            shownVisibility[key] = visible;
        }

        internal void SetText(WindowPage page, string id, string text)
        {
            var key = (page.Tab, page.Part, id);
            if (ShownText.TryGetValue(key, out string shown) && shown == text)
                return;
            Text(id, text);
            ShownText[key] = text;
        }
    }
}

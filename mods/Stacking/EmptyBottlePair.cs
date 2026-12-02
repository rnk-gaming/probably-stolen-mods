namespace Stacking
{
    // One lazy answer per comparison, shared by types, features and tags. Ordinary
    // equal items do not need to read the liquid amounts or these settings.
    internal struct EmptyBottlePair
    {
        private readonly TagSystem first, second;
        private int empty;

        internal EmptyBottlePair(TagSystem first, TagSystem second)
        {
            this.first = first;
            this.second = second;
            empty = 0;
        }

        internal bool Ignore
        {
            get
            {
                if (empty == 0)
                    empty = Bridge.Switch("enabled") && Bridge.Switch("ignore_empty_bottle_state")
                        && Bridge.EmptyBottle(first) && Bridge.EmptyBottle(second) ? 1 : 2;
                return empty == 1;
            }
        }

        internal bool IgnoreTag(string key) => Rules.BottleStateKey(key)
            && Rules.EmptyBottleState(true, key, true, Ignore, Ignore);
    }
}

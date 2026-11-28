using System;

namespace LocalMods
{
    // Object seams keep offline stand-ins independent of Unity.
    internal static class NoteBuilder
    {
        internal static Func<string, object> Create = id => DirectoryMaster.Item(id);
        internal static Action<object, string, string, string> Initialise = (item, title, body, signature) =>
            IntelHelper.InitTutorialPage((GameItem)item, title, body, signature);
        internal static Action<object, string> Name = (item, title) => ((GameItem)item).name = title;
        internal static Func<object, bool> Place = item =>
            PlayerStore.Instance.TryAddDirectSellingItemToTable((GameItem)item, true);
        // An unplaced page is destroyed just as the game destroys other unplaced items.
        internal static Action<object> Discard = item =>
            GraphUtils.DestroyIfUnplaced((GameItem)item, "Off the Books note not placed");

        internal static bool Deliver(string title, string body, string signature)
        {
            object item = Create("tutorial_page");
            if (item == null)
                throw new InvalidOperationException("The tutorial page is unavailable.");
            try
            {
                Initialise(item, title, body, signature);
                Name(item, title);
            }
            catch
            {
                try
                {
                    Discard(item);
                }
                catch (Exception)
                {
                }
                throw;
            }
            return Place(item);
        }
    }
}

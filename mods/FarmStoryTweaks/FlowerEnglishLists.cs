using System;
using System.Collections.Generic;
using System.Reflection;

namespace FarmStoryTweaks
{
    internal sealed class FlowerEnglishLists
    {
        private readonly List<(string[] Live, string[] Chinese, string[] English)> lists =
            new List<(string[], string[], string[])>();
        private readonly HashSet<FieldInfo> translatedFields = new HashSet<FieldInfo>();
        private bool english;

        internal FlowerEnglishLists(IEnumerable<FieldInfo> fields, Dictionary<string, string> answers)
        {
            foreach (FieldInfo field in fields)
            {
                if (!(field.GetValue(null) is string[] live))
                    throw new InvalidOperationException("Farm Story list is missing: " + field.Name + ".");
                string[] chinese = (string[])live.Clone();
                string[] translated = (string[])chinese.Clone();
                bool changed = false;
                for (int i = 0; i < chinese.Length; i++)
                    if (chinese[i] != null && answers.TryGetValue(chinese[i], out string answer))
                    {
                        translated[i] = answer;
                        changed = true;
                    }
                if (changed)
                {
                    lists.Add((live, chinese, translated));
                    translatedFields.Add(field);
                }
            }
        }

        internal bool Contains(FieldInfo field) => translatedFields.Contains(field);

        internal void Restore() => Synchronise(false);

        internal void Synchronise(bool useEnglish)
        {
            if (english == useEnglish)
                return;
            english = useEnglish;
            foreach (var list in lists)
                Array.Copy(useEnglish ? list.English : list.Chinese, list.Live, list.Live.Length);
        }
    }
}

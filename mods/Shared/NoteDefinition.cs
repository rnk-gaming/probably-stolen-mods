using System;
using System.Collections.Generic;

namespace LocalMods
{
    internal sealed class NoteRecord
    {
        internal readonly int Count, LastDay;
        internal bool Delivered => Count > 0;

        internal NoteRecord(int count = 0, int lastDay = -1)
        {
            Count = count;
            LastDay = lastDay;
        }
    }

    internal sealed class NoteContext
    {
        internal readonly int Day;
        private readonly Dictionary<string, NoteRecord> records;

        internal NoteContext(int day, Dictionary<string, NoteRecord> records)
        {
            Day = day;
            this.records = records;
        }

        internal NoteRecord Record(string id) =>
            records.TryGetValue(id, out NoteRecord record) ? record : new NoteRecord();
    }

    internal sealed class NotePlan
    {
        internal readonly object[] BodyArguments;
        internal readonly string[] RecordIds;

        // Additional ids let several conflicts share one physical note.
        internal NotePlan(object[] bodyArguments = null, params string[] recordIds)
        {
            BodyArguments = bodyArguments ?? Array.Empty<object>();
            RecordIds = recordIds ?? Array.Empty<string>();
        }
    }

    internal sealed class NoteDefinition
    {
        internal readonly string Id, TitleKey, BodyKey;
        internal readonly Func<NoteContext, NotePlan> Due;

        // Put a news version in Id and test Delivered so an update's note arrives once.
        internal NoteDefinition(string id, string titleKey, string bodyKey, Func<NoteContext, NotePlan> due)
        {
            Id = id;
            TitleKey = titleKey;
            BodyKey = bodyKey;
            Due = due;
        }
    }
}

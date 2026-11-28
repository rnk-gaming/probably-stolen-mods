using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace LocalMods
{
    // Registrations belong to this assembly; records belong to the current save.
    // Records are never cached across callbacks, so save switches need no reset.
    internal static class Notes
    {
        internal const string DataKey = "counter_notes_v1";
        internal static Func<bool> CounterReady = () =>
            PlayerStore.Instance != null && PlayerStore.Instance.currentClientInstance == null;
        internal static Func<int> Today = () => StoreStation.GetDayCounter();
        internal static Func<string, string> Text = key => TextTable.Get(key);
        internal static Func<string, string, string> Read = (mod, key) => ModHelper.GetModData(mod, key, "");
        internal static Action<string, string, string> Write = (mod, key, value) =>
            ModHelper.SetModData(mod, key, value);
        internal static Action<Action> Subscribe = Add;
        internal static Action<Action> Unsubscribe = Remove;
        private static readonly Dictionary<string, NoteDefinition> definitions =
            new Dictionary<string, NoteDefinition>(StringComparer.Ordinal);
        private static string modId, signatureKey;
        private static Action<string, Exception> report;
        private static bool active, stopped, delivering;
        private static readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);

        internal static bool Start(string owner, string signature, Action<string, Exception> faults)
        {
            try
            {
                report = faults;
                if (string.IsNullOrEmpty(owner) || string.IsNullOrEmpty(signature))
                    throw new ArgumentException("Notes need an owner and a signature key.");
                modId = owner;
                signatureKey = signature;
                return true;
            }
            catch (Exception error)
            {
                Fault("start", error);
                return false;
            }
        }

        internal static void Register(NoteDefinition note)
        {
            try
            {
                if (note == null || string.IsNullOrEmpty(note.Id) || note.Due == null)
                    throw new ArgumentException("A note needs an id and a due rule.");
                definitions[note.Id] = note;
            }
            catch (Exception error) { Fault(note?.Id ?? "registration", error); }
        }

        internal static void Enable()
        {
            try
            {
                active = true;
                Unsubscribe(Opened);
                Subscribe(Opened);
            }
            catch (Exception error) { Fault("subscription", error); }
        }

        internal static void Disable()
        {
            active = false;
            try
            { Unsubscribe(Opened); }
            catch (Exception error) { Fault("subscription", error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Add(Action opened) => ModHook.OnShutterOpenedLate += opened;
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Remove(Action opened) => ModHook.OnShutterOpenedLate -= opened;

        internal static string Word(string key)
        {
            string text = Text(key);
            if (string.IsNullOrEmpty(text) || text == key)
                throw new InvalidOperationException("Missing note text: " + key);
            return text;
        }

        private static void Opened()
        {
            if (!active || stopped || delivering)
                return;
            delivering = true;
            try
            {
                if (!CounterReady())
                    return;
                int day = Today();
                if (day < 0)
                    return;
                foreach (NoteDefinition note in new List<NoteDefinition>(definitions.Values))
                    if (!Deliver(note, day))
                        return;
            }
            catch (Exception error) { Fault("counter notes", error); }
            finally { delivering = false; }
        }

        private static bool Deliver(NoteDefinition note, int day)
        {
            try
            {
                string previous = Read(modId, DataKey);
                // Read afresh after damage so another save can still work; never overwrite the damaged record.
                Dictionary<string, NoteRecord> records;
                try
                {
                    records = NoteRecords.Parse(previous);
                }
                catch (Exception error)
                {
                    Fault(note.Id, error);
                    return false;
                }
                var context = new NoteContext(day, records);
                if (context.Record(note.Id).LastDay == day)
                    return true;
                NotePlan plan = note.Due(context);
                return plan == null || Commit(note, day, previous, records, context, plan);
            }
            catch (Exception error)
            {
                Fault(note.Id, error);
                return true;
            }
        }

        private static bool Commit(NoteDefinition note, int day, string previous,
            Dictionary<string, NoteRecord> records, NoteContext context, NotePlan plan)
        {
            var ids = new HashSet<string>(plan.RecordIds, StringComparer.Ordinal) { note.Id };
            foreach (string id in ids)
            {
                if (string.IsNullOrEmpty(id))
                    throw new ArgumentException("Empty note record id.");
                records[id] = new NoteRecord(checked(context.Record(id).Count + 1), day);
            }
            string saved = NoteRecords.Serialise(records);
            string title = Word(note.TitleKey);
            string body = string.Format(CultureInfo.InvariantCulture, Word(note.BodyKey), plan.BodyArguments);
            string signature = Word(signatureKey);
            try
            {
                // Commit first: an uncertain write or placement must never repeat physical notes without a bound.
                Write(modId, DataKey, saved);
                if (!NoteBuilder.Deliver(title, body, signature))
                    throw new InvalidOperationException("The counter refused the note.");
                return true;
            }
            catch (Exception error)
            {
                stopped = true;
                try
                {
                    Write(modId, DataKey, previous);
                }
                catch (Exception)
                {
                    // Best effort; never retry delivery this session.
                }
                Fault(note.Id, error);
                return false;
            }
        }

        internal static void Fault(string id, Exception error) => FaultGuard.Report(reported, id, report, error);
    }
}

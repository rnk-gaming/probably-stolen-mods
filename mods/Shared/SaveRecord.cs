// Shared source: each consuming mod has its own copy. No hooks are installed here.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace LocalMods
{
    // SR|<version> LF <payload>. The payload belongs to the consuming mod.
    // The caller creates a fresh token object on EVERY load, including an earlier day
    // of the same save. A save-slot number or game runID is not a load token.
    internal sealed class SaveRecord<T> where T : class
    {
        internal Func<bool> HasInstance = () => PlayerStore.HasInstance;
        // Wiring must explicitly signal that mod data for this load is available.
        internal Func<bool> LoadFinished = () => false;
        internal Func<string, string, string> Get = (mod, key) => ModHelper.GetModData(mod, key, null);
        internal Action<string, string, string> Set = (mod, key, value) => ModHelper.SetModData(mod, key, value);
        internal T State { get; private set; }
        internal string Raw { get; private set; }
        internal bool Ready { get; private set; }
        internal bool Frozen { get; private set; }
        internal bool WriteFailed { get; private set; }
        private readonly string owner;
        private readonly int version;
        private readonly Func<T> empty;
        private readonly Func<string, int, T> decode;
        private readonly Func<T, string> encode;
        private readonly Action<string, Exception> report;
        private readonly HashSet<string> reported = new HashSet<string>();
        private object run;
        private bool reading, writing;
        internal SaveRecord(string owner, int version, Func<T> empty, Func<string, T> decode,
            Func<T, string> encode, Action<string, Exception> report)
            : this(owner, version, empty, (text, found) => decode(text), encode, report) { }
        internal SaveRecord(string owner, int version, Func<T> empty, Func<string, int, T> decode,
            Func<T, string> encode, Action<string, Exception> report)
        {
            this.owner = owner;
            this.version = version;
            this.empty = empty;
            this.decode = decode;
            this.encode = encode;
            this.report = report;
        }
        internal void BeginRun(object token)
        {
            if (token != null && ReferenceEquals(run, token))
                return;
            run = token;
            State = null;
            Raw = null;
            Ready = Frozen = WriteFailed = false;
            reported.Clear();
        }
        private bool Current(object token) => token != null && ReferenceEquals(run, token);
        private void Fault(string where, Exception error) => FaultGuard.Report(reported, where, report, error);
        internal bool ReadRun(object token)
        {
            if (!Current(token) || Frozen || reading || writing)
                return false;
            if (Ready)
                return true;
            reading = true;
            try
            {
                if (!HasInstance() || !LoadFinished() || !Current(token))
                    return false;
                string raw = Get(owner, "state");
                if (!Current(token))
                    return false;
                Raw = raw;
                if (!TryDecode(token, raw, out T candidate))
                    return false;
                if (!Current(token))
                    return false;
                State = candidate;
                Ready = true;
                return true;
            }
            catch (Exception error)
            {
                if (Current(token))
                    Fault("reading mod data", error);
                return false;
            }
            finally { reading = false; }
        }
        internal bool WriteRun(object token)
        {
            if (!Current(token) || !Ready || Frozen || reading || writing || State == null)
                return false;
            writing = true;
            try
            {
                if (!HasInstance() || !LoadFinished() || !Current(token))
                    return false;
                T state = State;
                string raw = "SR|" + version.ToString(CultureInfo.InvariantCulture) + "\n" + encode(state);
                if (!Current(token) || !Ready || Frozen || !ReferenceEquals(state, State))
                    return false;
                string current = Get(owner, "state");
                if (!Current(token) || !Ready || Frozen || !ReferenceEquals(state, State))
                    return false;
                if (!string.Equals(current, Raw, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The stored record changed without a new load token; refusing stale state.");
                Set(owner, "state", raw);
                if (!Current(token))
                    return false;
                Raw = raw;
                WriteFailed = false;
                return true;
            }
            catch (Exception error)
            {
                if (Current(token))
                {
                    WriteFailed = true;
                    Fault("writing mod data", error);
                }
                return false;
            }
            finally { writing = false; }
        }
        private bool TryDecode(object token, string raw, out T candidate)
        {
            candidate = null;
            try
            {
                if (string.IsNullOrEmpty(raw))
                    candidate = empty();
                else
                {
                    int end = raw.IndexOf('\n');
                    if (end < 0 || !raw.StartsWith("SR|", StringComparison.Ordinal)
                        || !int.TryParse(raw.Substring(3, end - 3), NumberStyles.None,
                            CultureInfo.InvariantCulture, out int found)
                        || found < 1 || found > version)
                        throw new FormatException("Unknown or unreadable save record version; preserving it.");
                    candidate = decode(raw.Substring(end + 1), found);
                }
                if (candidate == null)
                    throw new FormatException("The decoded record is empty.");
                return true;
            }
            catch (Exception error)
            {
                if (Current(token))
                {
                    Frozen = true;
                    Fault("reading record", error);
                }
                return false;
            }
        }
    }
}

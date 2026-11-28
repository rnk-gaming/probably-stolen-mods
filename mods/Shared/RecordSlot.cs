using System;

namespace LocalMods
{
    // A blocked item remains opaque until it can be decoded without changing the slot.
    internal sealed class RecordSlot
    {
        private string encoded;
        internal string Encoded
        {
            get => encoded;
            set
            {
                if (encoded != value)
                {
                    encoded = value;
                    WearCarry = 0;
                    Probed = false;
                    Blocked = false;
                    reported = false;
                }
            }
        }
        internal decimal WearCarry;
        internal bool Blocked, Probed;
        private bool reported;

        internal RecordSlot(string encoded)
        {
            Encoded = encoded;
        }

        internal void Probe(Func<string, bool> decode, Action<string, Exception> report)
        {
            try
            {
                string original = Encoded;
                if (original == null)
                    throw new FormatException("Null slot item.");
                bool readable = decode(original);
                Probed = Encoded == original;
                Blocked = !readable || !Probed;
                if (Blocked)
                    throw new FormatException("Slot item could not be decoded.");
                reported = false;
            }
            catch (Exception error)
            {
                Blocked = true;
                Probed = true;
                FaultGuard.Report(ref reported, "blocked slot", report, error);
            }
        }
    }
}

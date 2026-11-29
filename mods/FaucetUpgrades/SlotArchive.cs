using System;
using System.Collections.Generic;
using LocalMods;

namespace FaucetUpgrades
{
    // The callbacks isolate the game codec and placement. Capture publishes only a complete slot snapshot.
    internal sealed class SlotArchive
    {
        internal Func<SlotPort, string> Encode;
        internal Func<SlotPort, string, bool> Decode;
        internal Func<SlotPort, bool> Place;
        internal readonly Dictionary<string, SlotPort> Ports = new Dictionary<string, SlotPort>(StringComparer.Ordinal);
        internal readonly HashSet<string> Failed = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, GameItem> identities =
            new Dictionary<string, GameItem>(StringComparer.Ordinal);
        internal bool Restoring, FailedCapture;

        internal void Forget(string key)
        {
            identities.Remove(key);
        }

        internal void Restore(FaucetState state)
        {
            Restoring = true;
            try
            {
                foreach (var pair in new List<KeyValuePair<string, RecordSlot>>(state.Slots))
                {
                    if (pair.Value == null)
                        continue;
                    if (!Ports.TryGetValue(pair.Key, out var port))
                    {
                        pair.Value.Probe(_ => false, FaucetMod.Fault);
                        continue;
                    }
                    pair.Value.Probe(text => Decode(port, text) && port.Read() != null, FaucetMod.Fault);
                    if (pair.Value.Blocked)
                        Failed.Add(pair.Key);
                    else
                    {
                        Failed.Remove(pair.Key);
                        identities[pair.Key] = port.Read();
                    }
                }
            }
            finally
            {
                Restoring = false;
            }
        }

        internal bool Capture(FaucetState state)
        {
            if (Restoring || state == null)
                return false;
            try
            {
                var live = new Dictionary<string, GameItem>(StringComparer.Ordinal);
                var next = Snapshot(state, live);
                Publish(state, next);
                foreach (var pair in live)
                    identities[pair.Key] = pair.Value;
                FailedCapture = false;
                return true;
            }
            catch (Exception error)
            {
                FailedCapture = true;
                FaucetMod.Fault("capturing faucet slots", error);
                return false;
            }
        }

        private Dictionary<string, RecordSlot> Snapshot(FaucetState state, Dictionary<string, GameItem> live)
        {
            var next = new Dictionary<string, RecordSlot>(StringComparer.Ordinal);
            foreach (var pair in Ports)
            {
                var item = pair.Value.Read();
                live.Add(pair.Key, item);
                state.Slots.TryGetValue(pair.Key, out var old);
                // A detached but live item must still capture later wear and contents on every save.
                bool detachedItem = pair.Value.AttachmentFailed && item != null
                    && identities.TryGetValue(pair.Key, out var captured) && ReferenceEquals(captured, item);
                if (Failed.Contains(pair.Key) || old != null && (!old.Probed || old.Blocked && !detachedItem))
                {
                    if (item != null)
                        throw new InvalidOperationException(
                            "A blocked slot also contains a live item; preserving its record.");
                    continue;
                }
                if (item == null)
                {
                    next.Add(pair.Key, null);
                    continue;
                }
                string text = Encode(pair.Value);
                if (string.IsNullOrEmpty(text))
                    throw new InvalidOperationException("The slot encoder returned no bag.");
                decimal carry = old != null && identities.TryGetValue(pair.Key, out var previous)
                    && ReferenceEquals(previous, item) ? old.WearCarry : 0;
                next.Add(pair.Key, new RecordSlot(text)
                {
                    Probed = true,
                    Blocked = pair.Value.AttachmentFailed,
                    WearCarry = carry
                });
            }
            return next;
        }

        private static void Publish(FaucetState state, Dictionary<string, RecordSlot> next)
        {
            // All codecs succeeded before any part of the saved snapshot changes.
            foreach (var pair in next)
                if (pair.Value == null)
                    state.Slots.Remove(pair.Key);
                else
                {
                    state.Slots[pair.Key] = pair.Value;
                    // A live replacement repairs a rejected slot field; a missing item never does.
                    state.RepairField("slot." + RecordText.Escape(pair.Key));
                }
        }

        internal int TakeOut(FaucetState state)
        {
            if (!Capture(state))
                return 0;
            return state.TakeEverythingOut((key, text) =>
            {
                if (!Ports.TryGetValue(key, out var port) || port.Read() == null)
                    return false;
                bool placed = Place(port);
                // Acknowledgement is insufficient: the item must have left its live slot.
                if (!placed || port.Read() != null)
                    return false;
                // Deliberate removal clears the item's quarantined wear as well as its slot field.
                state.RepairField("slot." + RecordText.Escape(key));
                state.RepairField("wear." + RecordText.Escape(key));
                return true;
            }, FaucetMod.Fault);
        }
    }
}

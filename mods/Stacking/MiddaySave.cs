using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static class MiddaySave
    {
        private static Action<string, string> setBlock;
        private static Func<string, bool> clearBlock;
        internal static bool Connected => setBlock != null;
        internal static Func<MethodInfo> FindTick = () => AccessTools.Method("AutosaveHelper:Tick", Type.EmptyTypes);

        internal static void Install()
        {
            if (Connected)
                return;
            try
            {
                Type type = AccessTools.TypeByName("AutosaveHelper");
                if (type == null)
                    return;
                var tick = FindTick();
                var set = AccessTools.DeclaredMethod(type, "SetModBlock", new[] { typeof(string), typeof(string) });
                var clear = AccessTools.DeclaredMethod(type, "ClearModBlock", new[] { typeof(string) });
                if (!PatchSupport.MethodFits(tick, typeof(void), true, true)
                    || !PatchSupport.MethodFits(set, typeof(void), true, true, typeof(string), typeof(string))
                    || !PatchSupport.MethodFits(clear, typeof(bool), true, true, typeof(string)))
                    throw new InvalidOperationException("Unexpected autosave shape.");
                var setSaveBlock = (Action<string, string>)set.CreateDelegate(typeof(Action<string, string>));
                var clearSaveBlock = (Func<string, bool>)clear.CreateDelegate(typeof(Func<string, bool>));
                new Harmony(Bridge.HarmonyId).Patch(tick, prefix: new HarmonyMethod(typeof(MiddaySave), nameof(Tick)));
                clearBlock = clearSaveBlock;
                setBlock = setSaveBlock;
            }
            catch (Exception error) { Bridge.Fault("connecting midday save protection", error); }
        }

        // Stop accepting new blocks. A later reset can retry clearing an old block.
        internal static void Disconnect() => setBlock = null;

        private static void Tick()
        {
            Later.Expire();
            PackedMaterials.RetryHeld();
        }

        internal static void Update(string id, string reason, bool needed, ref bool blocked)
        {
            if (needed == blocked || (needed && !Connected))
                return;
            try
            {
                if (needed)
                    setBlock(id, TextTable.Get(reason));
                else
                    clearBlock(id);
                blocked = needed;
            }
            catch (Exception error) { Bridge.Fault("updating the midday save block for " + id, error); }
        }
    }
}

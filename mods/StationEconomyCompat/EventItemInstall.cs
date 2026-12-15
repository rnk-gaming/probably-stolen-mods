using System;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static partial class EventItemPatches
    {
        internal static bool shapeSaid;
        internal static Func<Type> FindCrises = () => AccessTools.TypeByName("StationEconomy.Crises5");
        internal static Func<Type, EventItemShape> FindShape = ReadShape;

        internal static void TryInstall()
        {
            EventItemShape shape = null;
            try
            {
                if (!Active || Installed)
                    return;
                Type crises = FindCrises();
                if (crises == null)
                    return; // The asset and game hooks retry after Station Economy loads.
                shape = FindShape(crises);
                if (!Fits(shape))
                {
                    Bridge.SayShape(ref shapeSaid,
                        "[Station Economy Compat] Station Economy's event items have changed shape; "
                        + "this part is left off.");
                    return;
                }
                Loose = (Func<GameItem, bool>)Delegate.CreateDelegate(typeof(Func<GameItem, bool>), shape.Loose);
                TheirHave = (Func<Func<GameItem, bool>, int>)Delegate.CreateDelegate(
                    typeof(Func<Func<GameItem, bool>, int>), shape.Have);
                var harmony = new Harmony(Bridge.HarmonyId);
                harmony.Patch(shape.Take, prefix: Patch(nameof(TakePrefix)));
                harmony.Patch(shape.Have, postfix: Patch(nameof(HavePostfix)));
                Installed = true;
                Bridge.Log("[Station Economy Compat] events take one item from a stack for each item asked for.");
            }
            catch (Exception error)
            {
                Installed = false;
                Remove(shape);
                Bridge.Fault("installing event item corrections", error);
            }
        }

        private static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(EventItemPatches), name);

        private static void Remove(EventItemShape shape)
        {
            if (shape == null)
                return;
            Remove(shape.Take, nameof(TakePrefix));
            Remove(shape.Have, nameof(HavePostfix));
        }

        private static void Remove(MethodInfo target, string name) =>
            Bridge.Guard("removing an event item patch",
                () => Bridge.RemovePatch(target, AccessTools.Method(typeof(EventItemPatches), name)));

        internal static void Disable()
        {
            Active = false;
            Installed = false;
        }
    }
}

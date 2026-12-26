using System;
using System.Linq;

namespace AutoBottler
{
    internal sealed partial class BottlerInventory
    {
        private const string Capacity = "LIQUID_CONTAINER_CAPACITY";

        internal override int Volume(GameItem container) => container == null ? 0
            : Liquid.Liquids.Sum(liquid => Read(container, liquid.currentPart));

        internal override void Pour(GameItem from, GameItem to)
        {
            int capacity = Read(to, Capacity);
            if (capacity <= BottlerRun.FillVolume)
            {
                BottlerCalls.Transfer(from, to);
                return;
            }

            // The game's two-argument transfer fills to capacity, including in a larger modded bottle.
            Exception transferFault = null;
            try
            {
                Write(to, Capacity, BottlerRun.FillVolume);
                BottlerCalls.Transfer(from, to);
            }
            catch (Exception error)
            {
                transferFault = error;
                throw;
            }
            finally
            {
                try
                {
                    Write(to, Capacity, capacity);
                    BottlerCalls.RefreshLiquid(to);
                }
                catch (Exception error) when (transferFault != null)
                {
                    throw new BottlingFaults(new[] { transferFault, error });
                }
            }
        }
    }
}

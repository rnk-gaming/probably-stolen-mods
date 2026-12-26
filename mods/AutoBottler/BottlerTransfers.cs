namespace AutoBottler
{
    internal sealed partial class BottlerInventory
    {
        internal override bool FitsBottles(GameItem bottle) => BottlerCalls.CanAccept(Bottles, bottle);

        internal override bool FitsOutput(GameItem bottle)
        {
            var previous = outputAdmission;
            outputAdmission = bottle;
            try
            {
                return BottlerCalls.CanAccept(Output, bottle);
            }
            finally
            {
                outputAdmission = previous;
            }
        }

        protected override bool TryMove(GameInventory destination, GameItem item)
        {
            if (destination == null)
                return false;
            if (item.parentInventory == destination)
                return true;
            var previous = outputAdmission;
            if (destination == Output)
                outputAdmission = item;
            try
            {
                return BottlerCalls.CanAccept(destination, item) && BottlerCalls.Accept(destination, item) == 0;
            }
            finally
            {
                outputAdmission = previous;
            }
        }

        protected override bool ReturnToSource(GameInventory source, GameItem item)
        {
            var previous = bottleReturn;
            try
            {
                if (source == Bottles)
                    bottleReturn = item;
                return Move(source, item);
            }
            finally
            {
                bottleReturn = previous;
            }
        }

        protected override void Overflow(GameItem item) => BottlerCalls.Overflow(item);
        internal override void Destroy(GameItem item) => BottlerCalls.Destroy(item);
    }
}

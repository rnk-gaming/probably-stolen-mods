using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed class FaucetInstruction
    {
        internal const int UniqueId = -27103;
        internal static Func<bool> Fits = FaucetShapes.InstructionFits;
        internal static Func<GameItem> Create = () => DirectoryMaster.Item("postit");
        internal static Action<GameItem> Own = item => GeneralHelper.SetItemOwned(item, true);
        internal static Action<GameItem> Remove = item => item.Destroy();
        internal static Func<GameSlotInventory, GameItem, bool> Place = (slot, item) => slot.UncheckedAccept(item);
        internal GameItem Item { get; private set; }
        internal GameSlotInventory Slot { get; private set; }

        internal MachineryPanel Attach()
        {
            try
            {
                if (!Fits())
                    throw new InvalidOperationException("Instruction item shape differs; the note is omitted.");
                return AttachChecked();
            }
            catch (Exception error)
            {
                FaucetMod.Fault("creating faucet instruction", error);
                FaucetRuntime.Guard("discarding faucet instruction", Destroy);
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private MachineryPanel AttachChecked()
        {
            Item = Create();
            if (!(Item is GameItemElement))
                throw new InvalidOperationException("The postit instruction item is unavailable.");
            Wire(Item);
            Slot = new GameSlotInventory();
            Slot.mayInventoryAddItemFunc = (item, inventory) => false;
            Slot.mayInventoryRemoveItemFunc = (item, inventory) => false;
            if (!Place(Slot, Item))
                throw new InvalidOperationException("The instruction could not enter its holder.");
            return MachineHelper.NotePanel(Slot);
        }

        internal static void Wire(GameItem item)
        {
            Own(item);
            item.uniqueId = UniqueId;
            item.name = TextTable.Get(TextKeys.InstructionName);
            item.shortDescription = TextTable.Get(TextKeys.InstructionBody);
            item.flavorText = TextTable.Get(TextKeys.InstructionTip);
            item.SetGameItemType("DOCUMENT");
            item.ModifyTag("IMPORTANT_TAG", tag => tag.Enable());
            item.SetValue(0);
        }

        internal void Destroy()
        {
            var item = Item;
            Forget();
            if (item != null)
                Remove(item);
        }

        internal void Forget()
        {
            Item = null;
            Slot = null;
        }
    }

    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> instruction = new Lazy<bool>(() =>
            WritableCore(typeof(GameItem).GetProperty("uniqueId", Any), typeof(int))
            && WritableCore(typeof(GameItem).GetProperty("name", Any), typeof(string))
            && WritableCore(typeof(GameItem).GetProperty("shortDescription", Any), typeof(string))
            && WritableCore(typeof(GameItem).GetProperty("flavorText", Any), typeof(string))
            && Method(typeof(GameItem).GetMethod("SetGameItemType", new[] { typeof(string) }),
                typeof(GameItem), "SetGameItemType", false, typeof(void), typeof(string))
            && Method(typeof(GameItem).GetMethod("SetValue", new[] { typeof(long) }),
                typeof(GameItem), "SetValue", false, typeof(GameItem), typeof(long))
            && Method(typeof(MachineHelper).GetMethod("NotePanel", new[] { typeof(GameSlotInventory) }),
                typeof(MachineHelper), "NotePanel", true, typeof(MachineryPanel), typeof(GameSlotInventory)));

        internal static bool InstructionFits() => instruction.Value;
    }
}

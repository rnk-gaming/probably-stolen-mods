using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed class FaucetCore
    {
        internal const string Identifier = FaucetMod.Id + ".core";
        internal const int UniqueId = -27102;
        internal static Func<bool> Fits = FaucetShapes.CoreFits;
        internal static Func<GameItem> Create = () => ItemDirectory.CreateEmptyItem(Identifier);
        internal static Action<GameItem> Own = item => GeneralHelper.SetItemOwned(item, true);
        internal static Action<GameItem> Remove = item => item.Destroy();
        internal static Func<GameSlotInventory, GameItem, bool> Place = (slot, item) => slot.UncheckedAccept(item);
        internal static Action<GameItem> Picture = item =>
        {
            var sprite = FaucetPictures.Find("rnk_faucet_core");
            if ((object)sprite == null)
                throw new InvalidOperationException("Missing rnk_faucet_core.png; keeping the game's placeholder.");
            item.SetSpriteAndShapeFromMod(FaucetMod.Id, "rnk_faucet_core");
        };
        internal GameItem Item { get; private set; }
        private readonly FaucetSession session;
        private readonly Func<GameItem, GameItem, bool> accepts;
        private readonly Action<GameItem, GameItem> drop;

        internal FaucetCore(FaucetSession session)
        {
            this.session = session;
            accepts = (source, target) => session.CanPayUpgrade(source);
            drop = (source, target) => FaucetRuntime.Guard("dropping faucet core material", () =>
            {
                var frame = Material.Enter();
                try
                {
                    session.Upgrade(source);
                }
                finally
                {
                    Material.Leave(frame);
                }
            });
        }

        internal bool Attach(GameSlotInventory slot)
        {
            if (!Fits())
            {
                Fallback();
                return false;
            }
            return AttachChecked(slot);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool AttachChecked(GameSlotInventory slot)
        {
            try
            {
                Item = Create();
                if (!(Item is GameItemElement))
                    throw new InvalidOperationException("Faucet Core could not be created.");
                Wire(Item);
                slot.mayInventoryAddItemFunc = (item, inventory) => false;
                slot.mayInventoryRemoveItemFunc = (item, inventory) => false;
                if (!Place(slot, Item))
                    throw new InvalidOperationException("Faucet Core could not enter its holder.");
                return true;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("creating faucet core; using the material drop slot", error);
                Destroy();
                return false;
            }
        }

        internal void Wire(GameItem item)
        {
            Own(item);
            item.uniqueId = UniqueId;
            item.name = TextTable.Get(TextKeys.CoreName);
            item.shortDescription = TextTable.Get(TextKeys.CoreTip);
            item.mayItemTargetThisFunc += accepts;
            item.canItemTargetThisFunc += accepts;
            item.onItemTargetThisFunc += drop;
            var original = item.tooltipRichTextFunc;
            item.tooltipRichTextFunc = (target, inventory, marker, shape, tags) =>
            {
                var builder = original?.Invoke(target, inventory, marker, shape, tags);
                bool needsHeading = builder == null;
                builder ??= new RichTextBuilder();
                FaucetRuntime.Guard("faucet core tooltip", () =>
                {
                    if (needsHeading)
                    {
                        FaucetText.Line(builder, TextTable.Get(TextKeys.CoreName));
                        FaucetText.Line(builder, TextTable.Get(TextKeys.CoreTip));
                    }
                    foreach (string line in session.UpgradeLines())
                        FaucetText.Line(builder, line);
                });
                return builder;
            };
            try
            {
                Picture(item);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("faucet core picture", error);
            }
        }

        internal void Destroy()
        {
            var item = Item;
            Item = null;
            if (item != null)
                Remove(item);
        }

        private static void Fallback() => FaucetMod.Fault("faucet core shape", new InvalidOperationException(
            "Core delegates or tooltip differ; using the material drop slot without a core."));
    }
}

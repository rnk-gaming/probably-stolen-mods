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
        private Func<GameItem, GameInventory, SlotMarker, GridShape, TagSystem, RichTextBuilder>
            originalTooltip, tooltip;

        internal FaucetCore(FaucetSession session)
        {
            this.session = session;
            // OtherAllows must see foreign handlers without counting our pack admission as one.
            accepts = (source, target) => session.CanPayUpgrade(source)
                || (!FaucetMayTargetPatch.Suppress && CompactedMaterial.CanTarget(source, target));
            drop = (source, target) => FaucetRuntime.Guard("dropping faucet core material", () =>
            {
                // The compactor pays through temporary loose units, including the tray's source route.
                if (CompactedMaterial.Kind(source) != null)
                    return;
                var frame = Material.Enter();
                try
                {
                    if (session.Upgrade(source))
                        DropEnding.Used(source, target);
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
            originalTooltip = item.tooltipRichTextFunc;
            tooltip = (target, inventory, marker, shape, tags) =>
            {
                var builder = originalTooltip?.Invoke(target, inventory, marker, shape, tags);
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
            item.tooltipRichTextFunc = tooltip;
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
            Forget();
            if (item != null)
                Remove(item);
        }

        internal void Forget()
        {
            var item = Item;
            Item = null;
            if (item == null)
                return;
            // These are managed delegates; removing them never touches an item's Unity parts.
            item.mayItemTargetThisFunc -= accepts;
            item.canItemTargetThisFunc -= accepts;
            item.onItemTargetThisFunc -= drop;
            if (ReferenceEquals(item.tooltipRichTextFunc, tooltip))
                item.tooltipRichTextFunc = originalTooltip;
        }

        private static void Fallback() => FaucetMod.Fault("faucet core shape", new InvalidOperationException(
            "Core delegates or tooltip differ; using the material drop slot without a core."));
    }
}

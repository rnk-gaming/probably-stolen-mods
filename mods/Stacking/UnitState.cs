using System.Collections.Generic;

namespace Stacking
{
    // A view for merge comparisons, or an owned snapshot for a use. Neither creates
    // an item through the directory; only a real remainder needs a new game item.
    internal readonly struct UnitState
    {
        internal readonly TagSystem State;
        private readonly TagSystem modified;
        private readonly List<string> types;
        private readonly List<ItemFeature> features;
        internal readonly bool Contents;
        private readonly bool modSprite;
        private readonly string name, text, description, sprite, atlas;
        private readonly long value, baseValue, lateValue, backupValue;
        private readonly GridShape shape;
        internal bool NeedsSeller => Features.NeedsSeller(State, modified, features);

        internal UnitState(GameItem item, bool own)
        {
            State = own && item.state != null ? EngineRules.OwnTags(item.state) : item.state;
            modified = own && item.modifiedState != null ? EngineRules.OwnTags(item.modifiedState) : item.modifiedState;
            types = own && item.itemTypes != null ? new List<string>(item.itemTypes) : item.itemTypes;
            features = own ? Features.Copies(item.itemFeatures) : item.itemFeatures;
            Contents = item.contentWindow != null && (!WeaponStacks.IsWeapon(item) || !WeaponStacks.SlotsEmpty(item));
            name = item.name;
            text = item.customText;
            description = item.shortDescription;
            sprite = item.spritePath;
            atlas = item.spriteAtlasPath;
            modSprite = item.useSpriteFromMod;
            shape = own ? item.shape?.Clone() : item.shape;
            value = item.unitValue;
            baseValue = item.unitBaseValue;
            lateValue = item.lateUnitValue;
            backupValue = item.backupUnitValue;
        }

        internal static string Difference(UnitState a, UnitState b)
        {
            if (a.Contents || b.Contents)
                return "contents";
            var bottles = new EmptyBottlePair(a.State, b.State);
            if (a.TypesDiffer(b, ref bottles))
                return "item types";
            if (a.FeaturesDiffer(b, ref bottles))
                return "price features";
            if (a.name != b.name)
                return "name";
            if (a.text != b.text)
                return "custom text";
            if (a.description != b.description)
                return "description";
            if (a.AppearanceDiffers(b))
                return "appearance";
            if (a.value != b.value || a.baseValue != b.baseValue
                || a.lateValue != b.lateValue || a.backupValue != b.backupValue)
                return "value";
            return EngineRules.TagDifference(a, b, ref bottles)
                ?? EngineRules.TagDifference(b, a, ref bottles);
        }

        internal bool TypesDiffer(in UnitState other, ref EmptyBottlePair bottles) =>
            !EngineRules.SameTypes(types, other.types)
            && (!bottles.Ignore || !EngineRules.SameBottleTypes(types, other.types));

        internal bool FeaturesDiffer(in UnitState other, ref EmptyBottlePair bottles) =>
            !Features.Same(features, other.features)
            && (!bottles.Ignore || !Features.SameBottleFeatures(features, other.features));

        internal bool AppearanceDiffers(in UnitState other) =>
            sprite != other.sprite || !SplitLook.SameShape(shape, other.shape);

        internal void Apply(GameItem item, bool keepMissing = false)
        {
            if (State != null || !keepMissing)
                item.state = State == null ? null : EngineRules.OwnTags(State);
            if (modified != null || !keepMissing)
                item.modifiedState = modified == null ? null : EngineRules.OwnTags(modified);
            item.itemTypes = types == null ? null : new List<string>(types);
            item.itemFeatures = Features.CopiesFor(features, item);
            item.name = name;
            item.customText = text;
            item.shortDescription = description;
            item.unitValue = value;
            item.unitBaseValue = baseValue;
            item.lateUnitValue = lateValue;
            item.backupUnitValue = backupValue;
            // Last: the game validates the item when its shape is set, and a fault there costs only the look.
            SplitLook.Apply(item, modSprite, atlas, sprite, shape);
        }
    }
}

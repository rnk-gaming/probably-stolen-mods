using System;
using System.Collections.Generic;
using System.Reflection;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        internal static Func<PropertyInfo> PriceInstance = () => typeof(StoreStation).GetProperty("Instance",
        BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        internal static List<PriceField> PriceFields()
        {
            PriceField Field(string name, FieldInfo field, Type type) => new PriceField
            {
                Name = name,
                Field = field,
                Type = type
            };
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            return new List<PriceField>
            {
                Field("StoreStation.storeEventManager", typeof(StoreStation).GetField("storeEventManager", flags),
                typeof(StoreEventManager)),
                Field("StoreEvent.displayName", typeof(StoreEvent).GetField("displayName", flags), typeof(string)),
                Field("StoreEvent.identifier", typeof(StoreEvent).GetField("identifier", flags), typeof(string)),
                Field("StoreEvent.isHidden", typeof(StoreEvent).GetField("isHidden", flags), typeof(bool)),
                Field("StoreEvent.negociationDatas", typeof(StoreEvent).GetField("negociationDatas", flags),
                    typeof(List<NegociationData>)),
                Field("NegociationData.itemType", typeof(NegociationData).GetField("itemType", flags), typeof(string)),
                Field("NegociationData.value", typeof(NegociationData).GetField("value", flags), typeof(int)),
                Field("NegociationData.reason", typeof(NegociationData).GetField("reason", flags), typeof(string))
            };
        }

        internal static string MissingPriceFields(List<PriceField> fields)
        {
            foreach (PriceField field in fields)
            {
                string missing = MissingPublicTabletField(field.Field, field.Type);
                if (missing != null)
                    return field.Name + " " + missing;
            }

            return null;
        }

        internal static string MissingPrice()
        {
            PropertyInfo instance = PriceInstance();
            MethodInfo getter = instance?.GetGetMethod();
            if (instance == null || instance.PropertyType != typeof(StoreStation) || getter == null
                || !getter.IsStatic || instance.GetIndexParameters().Length != 0)
                return "StoreStation.Instance property type/public getter/static";
            return MissingPriceFields(PriceFields());
        }
    }
}

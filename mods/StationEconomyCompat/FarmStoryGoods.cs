using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class FarmStoryGoods
    {
        private static readonly (string Key, string Upgrade, string[] Goods)[] Sellers =
        {
            ("SE_R_WINE", "agri_expansion.BULK_BREWING", new[] { "agri_brewing_terminal",
                "agri_wine_chip_barrel", "agri_wine_chip_fine", "agri_wine_chip_luxury", "agri_wine_chip_cellar" }),
            ("SE_R_RANCHER", "agri_expansion.LIVESTOCK", new[] { FarmStoryAnimals.Grainbird,
                FarmStoryAnimals.Shorthog, FarmStoryAnimals.Fleecebeast,
                "agri_harvest_shears", "agri_livestock_milker" })
        };
        private static readonly ConditionalWeakTable<object, Ownership> Owners = new();

        internal static Func<Shape> FindShape = ReadShape;
        internal static Func<string, bool> ItemExists = DirectoryMaster.Has<GameItem>;
        internal static Func<bool> HasSave = () => PlayerStore.HasInstance;
        internal static Func<string, bool> IsUnlocked = NetworkUpgrade.IsUnlocked;
        internal static volatile bool Active;
        private static Shape shape;
        private static bool shapeSaid, sellsPatched;
        private static int availabilityFaultSaid, sellsPatchFaultSaid;

        private sealed class Ownership
        {
            internal readonly object Contact;
            internal readonly string Upgrade;

            internal Ownership(object contact, string upgrade)
            {
                Contact = contact;
                Upgrade = upgrade;
            }
        }

        internal sealed class Shape
        {
            internal Type Phone, Contact, Product;
            internal FieldInfo Contacts, Key, Products, Id;
            internal ConstructorInfo NewProduct;
            internal MethodInfo Sells, MakeItem;
        }

        internal static void TryInstall()
        {
            if (!Active || shapeSaid || sellsPatchFaultSaid != 0)
                return;
            try
            {
                shape ??= FindCompatibleShape();
                if (shape != null)
                    AddGoods(shape);
            }
            catch (Exception error)
            {
                Bridge.Fault("installing Farm Story goods", error);
            }
        }

        private static Shape FindCompatibleShape()
        {
            try
            {
                Shape found = FindShape();
                if (found.Phone == null && Bridge.FindPhone() == null)
                    return null;
                if (Fits(found))
                    return found;
            }
            catch (AmbiguousMatchException)
            {
                // An ambiguous member cannot provide the expected shape.
            }
            Bridge.SayShape(ref shapeSaid, "[Station Economy Compat] Station Economy's Farm Story goods API has changed"
                + " shape; this part is left off.");
            return null;
        }

        // Literal external type names let the game's scanner identify the lookups.
        private static Shape ReadShape()
        {
            Type phone = AccessTools.TypeByName("StationEconomy.Phone");
            Type contact = AccessTools.TypeByName("StationEconomy.Phone+Contact");
            Type product = AccessTools.TypeByName("StationEconomy.Phone+Product");
            MethodInfo makeItem = null;
            try
            {
                if (phone != null)
                    makeItem = AccessTools.DeclaredMethod(phone, "MakeItem", new[] { typeof(string), typeof(bool) });
            }
            catch (AmbiguousMatchException)
            {
                // An ambiguous factory excludes livestock only.
            }
            return new Shape
            {
                Phone = phone,
                Contact = contact,
                Product = product,
                Contacts = phone == null ? null : AccessTools.DeclaredField(phone, "Contacts"),
                Key = contact == null ? null : AccessTools.DeclaredField(contact, "Key"),
                Products = contact == null ? null : AccessTools.DeclaredField(contact, "Products"),
                Id = product == null ? null : AccessTools.DeclaredField(product, "Id"),
                NewProduct = product?.GetConstructor(BindingFlags.Public | BindingFlags.Instance
                    | BindingFlags.ExactBinding, null, new[] { typeof(string), typeof(int) }, null),
                Sells = phone == null || contact == null || product == null ? null : AccessTools.DeclaredMethod(phone,
                    "Sells", new[] { contact, product }),
                MakeItem = makeItem
            };
        }

        private static bool Fits(Shape found)
        {
            Type phone = found.Phone;
            return IsStaticClass(phone) && phone.IsVisible && PublicNestedClass(found.Contact, phone)
                && PublicNestedClass(found.Product, phone)
                && PublicField(found.Contacts, typeof(List<>).MakeGenericType(found.Contact), true)
                && PublicField(found.Key, typeof(string))
                && PublicField(found.Products, found.Product.MakeArrayType()) && !found.Products.IsInitOnly
                && PublicField(found.Id, typeof(string))
                && found.NewProduct != null
                && MemberShape.DeclaredMethod(found.Sells, phone, "Sells", true, typeof(bool),
                    found.Contact, found.Product);
        }

        internal static bool IsStaticClass(Type type) =>
            type != null && type.IsClass && type.IsAbstract && type.IsSealed && !type.ContainsGenericParameters;

        private static bool PublicNestedClass(Type type, Type owner) => type != null && type.IsNestedPublic
            && type.DeclaringType == owner && type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters;

        private static bool PublicField(FieldInfo field, Type type, bool isStatic = false) =>
            field?.IsPublic == true && MemberShape.Field(field, type, isStatic);

        private static void AddGoods(Shape found)
        {
            if (!(found.Contacts.GetValue(null) is IList contacts))
                return;
            foreach (var seller in Sellers)
            {
                foreach (object contact in contacts)
                {
                    if (contact == null || (string)found.Key.GetValue(contact) != seller.Key)
                        continue;
                    Bridge.Guard("installing Farm Story goods at " + seller.Key,
                        () => AddToContact(found, contact, seller.Upgrade, seller.Goods));
                    break;
                }
                if (sellsPatchFaultSaid != 0)
                    return;
            }
        }

        private static void AddToContact(Shape found, object contact, string upgrade, string[] goods)
        {
            var products = (object[])found.Products.GetValue(contact) ?? Array.Empty<object>();
            List<(string Id, object Product)> added = null;
            foreach (string id in goods)
            {
                if (HasProduct(found, products, id) || !ItemExists(id)
                    || FarmStoryAnimals.IsAnimal(id) && !FarmStoryAnimals.CanConfigure(found))
                    continue;
                added ??= new List<(string, object)>(goods.Length);
                added.Add((id, found.NewProduct.Invoke(new object[] { id, 1 })));
            }
            if (added == null || !TryPatch(found.Sells, typeof(FarmStoryGoods), nameof(AfterSells),
                ref sellsPatched, ref sellsPatchFaultSaid,
                "patching Sells for Farm Story goods. This part is left off"))
                return;

            bool animals = added.Exists(stock => FarmStoryAnimals.IsAnimal(stock.Id));
            if (animals && !FarmStoryAnimals.PatchFactory(found.MakeItem))
                added.RemoveAll(stock => FarmStoryAnimals.IsAnimal(stock.Id));
            if (added.Count == 0)
                return;

            var updated = (object[])Array.CreateInstance(found.Product, products.Length + added.Count);
            products.CopyTo(updated, 0);
            var owner = new Ownership(contact, upgrade);
            for (int i = 0; i < added.Count; i++)
            {
                object product = added[i].Product;
                Owners.Add(product, owner);
                updated[products.Length + i] = product;
            }
            // Publish after the patches are ready so the added goods have their availability and setup rules.
            found.Products.SetValue(contact, updated);
            foreach (var stock in added)
                if (FarmStoryAnimals.IsAnimal(stock.Id))
                    FarmStoryAnimals.Track(stock.Id);
        }

        private static bool HasProduct(Shape found, object[] products, string id)
        {
            foreach (object product in products)
            {
                if (product != null && (string)found.Id.GetValue(product) == id)
                    return true;
            }
            return false;
        }

        internal static bool TryPatch(MethodInfo target, Type owner, string name, ref bool patched, ref int faultSaid,
            string message)
        {
            if (patched)
                return true;
            // Added goods and pending orders outlive the loader's unpatch on disable.
            Harmony harmony = null;
            HarmonyMethod postfix = null;
            try
            {
                harmony = new Harmony(Bridge.HarmonyId + ".farm-story-goods");
                postfix = new HarmonyMethod(owner, name);
                harmony.Patch(target, postfix: postfix);
                patched = true;
                return true;
            }
            catch (Exception error)
            {
                try
                {
                    if (postfix?.method != null)
                        harmony.Unpatch(target, postfix.method);
                }
                catch (Exception cleanupError)
                {
                    error = new AggregateException(error, cleanupError);
                }
                Bridge.ReportFaultOnce(ref faultSaid, message, error);
                return false;
            }
        }

        private static void AfterSells(object __0, object __1, ref bool __result)
        {
            if (!__result || __1 == null)
                return;
            bool ours = false;
            try
            {
                ours = Owners.TryGetValue(__1, out Ownership owner) && ReferenceEquals(owner.Contact, __0);
                if (ours && (!Active || !HasSave() || !IsUnlocked(owner.Upgrade)))
                    __result = false;
            }
            catch (Exception error)
            {
                if (ours)
                    __result = false;
                Bridge.ReportFaultOnce(ref availabilityFaultSaid, "checking Farm Story goods availability", error);
            }
        }
    }
}

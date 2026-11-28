using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    internal static class BeerCaseSprite
    {
        private const string Owner = "mod.rnk.storage-upgrades.beer-case-picture";
        internal static bool Active;
        internal static Func<GameInventory, int> Count = inventory => inventory.childItems.Count;
        internal static Action<GameItem, string, string> SetPicture =
            (item, atlas, picture) => item.SetSpriteAndShape(atlas, picture);
        private static readonly Lazy<(MethodInfo Update, MethodInfo Setter)> pictureMethods =
            new Lazy<(MethodInfo Update, MethodInfo Setter)>(FindPictureMethods);
        private static readonly string[] Pictures =
        {
            "beer_case_0", "beer_case_1", "beer_case_2", "beer_case_3", "beer_case_4",
            "beer_case_5", "beer_case_6", "beer_case_7", "beer_case_8"
        };

        private static bool Signature(MethodInfo method, Type owner, string name, Type result, params Type[] arguments)
            => MemberShape.Method(method, result, false, false, arguments)
                && method.DeclaringType == owner && method.Name == name;

        internal static bool Fits(MethodInfo update, MethodInfo setPicture)
            => Signature(update, typeof(ContainerItemDirectory), "UpdateBeerCaseSprite", typeof(void),
                typeof(GameItem), typeof(GameInventory))
                && update.IsPrivate
                && Signature(setPicture, typeof(GameItem), "SetSpriteAndShape", typeof(GameItem),
                    typeof(string), typeof(string))
                && setPicture.IsPublic;

        internal static void Install()
        {
            Active = false;
            Storage.Guard("Red Imp Beer Case picture patch", () =>
            {
                (MethodInfo update, MethodInfo setter) = pictureMethods.Value;
                if (!Fits(update, setter))
                    throw new InvalidOperationException("the Red Imp Beer Case picture methods have a different shape; "
                        + "no picture patch applied");
                PatchChecked(update);
                Active = true;
            });
        }

        private static (MethodInfo Update, MethodInfo Setter) FindPictureMethods()
        {
            MethodInfo update = typeof(ContainerItemDirectory).GetMethod("UpdateBeerCaseSprite",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null,
                new[] { typeof(GameItem), typeof(GameInventory) }, null);
            MethodInfo setter = typeof(GameItem).GetMethod("SetSpriteAndShape",
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null,
                new[] { typeof(string), typeof(string) }, null);
            return (update, setter);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PatchChecked(MethodInfo update)
        {
            if (Harmony.GetPatchInfo(update)?.Owners.Contains(Owner) == true)
                return;
            new Harmony(Owner).Patch(update, prefix: new HarmonyMethod(typeof(BeerCaseSprite), nameof(Prefix)));
        }

        internal static void Disable()
        {
            Active = false;
            Storage.Guard("removing Red Imp Beer Case picture patch", () => new Harmony(Owner).UnpatchAll(Owner));
        }
        internal static bool Prefix(GameItem __0, GameInventory __1)
        {
            try
            {
                if (!Active || __0 == null || __1 == null || __0.identifier != "beerCase")
                    return true;
                // Use the actual grid, including while a save is being filled. Tags and
                // the join switch do not say how many bottles an existing case holds.
                int[][] grids = Storage.Sizes(__0);
                if (grids == null || grids.Length != 1 || grids[0] == null || grids[0].Length != 2
                    || grids[0][0] <= 0 || grids[0][1] <= 0)
                    return true;
                long area = (long)grids[0][0] * grids[0][1];
                if (area % 4 != 0 || area / 4 > int.MaxValue)
                    return true;
                int capacity = (int)(area / 4);
                int count = Count(__1);
                if (count < 0)
                    return true;
                // A base case with up to eight bottles is the game's own business. More
                // than eight in a grid that reads as a base case (a save still being
                // filled) would ask for a picture that does not exist: show it full.
                if (capacity <= 8 && count <= 8)
                    return true;
                if (capacity < 8)
                    capacity = 8;
                SetPicture(__0, "Items/beer_case", Pictures[StorageRules.BeerPictureIndex(count, capacity)]);
                return false;
            }
            catch (Exception error)
            {
                Storage.Fault("Red Imp Beer Case picture", error);
                return true;
            }
        }
    }
}

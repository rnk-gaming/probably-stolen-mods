using System;
using System.Collections.Generic;
using UnityEngine;

namespace FaucetUpgrades
{
    internal sealed class FaucetAddon
    {
        internal readonly string Picture;
        internal readonly int X, Y, Priority, Level;
        internal readonly bool MayExtend;

        internal FaucetAddon(string picture, int x, int y, int priority, int level, bool mayExtend = false)
        {
            Picture = picture;
            X = x;
            Y = y;
            Priority = priority;
            Level = level;
            MayExtend = mayExtend;
        }
    }

    internal sealed class FaucetPictures
    {
        // The table counts down from the 160 x 80 top left; flagged parts may reach outside it.
        internal static readonly FaucetAddon[] Layout =
        {
            new FaucetAddon("rnk_faucet_drain_pipe", 54, 68, 0, 1, true),
            new FaucetAddon("rnk_faucet_prefilter_housing", 22, 38, 10, 1),
            // Two filter housings each, in a row along the base's side. The second pair stands further
            // back, so it has the lower priority and the first pair is drawn over it.
            new FaucetAddon("rnk_faucet_filter_rack_1", 96, 35, 21, 2),
            new FaucetAddon("rnk_faucet_filter_rack_2", 110, 29, 20, 4),
            new FaucetAddon("rnk_faucet_uv_chamber", 55, 21, 30, 3, true),
            new FaucetAddon("rnk_faucet_lamp", 55, 44, 40, 1)
        };
        internal static Func<string, Sprite> Find = key =>
        {
            var mod = ModLoader.Mods?.Find(m => m?.Manifest?.ID == FaucetMod.Id);
            return mod != null && mod.Sprites.TryGetValue(key, out var sprite) ? sprite : null;
        };
        internal static Action<GameItem> Redraw = item => ((GameItemElement)item).HandleInnateModSprite();
        internal static Func<Sprite, Vector2> Size = sprite => new Vector2(sprite.rect.width, sprite.rect.height);
        internal static bool Fits(FaucetAddon part, float width, float height) => width > 0 && height > 0
            && (part.MayExtend || part.X >= 0 && part.Y >= 0 && part.X + width <= 160 && part.Y + height <= 80);
        private List<ItemSpriteModifier> ready = new List<ItemSpriteModifier>();
        private readonly Func<GameItem, List<ItemSpriteModifier>> callback;
        private readonly GameItem faucet;
        private int level = -1;
        private Lamp lamp;
        private bool shown;
        internal int Rebuilds;

        internal FaucetPictures(GameItem faucet)
        {
            this.faucet = faucet;
            // Drawing reads this reference only; all lookup, allocation and fault handling happen on refresh.
            callback = _ => ready;
        }

        internal void Attach()
        {
            if (!FaucetShapes.PictureFits())
                return;
            var existing = faucet.getItemSpriteModifierForItemFunc;
            if (existing != null && !ReferenceEquals(existing, callback))
                throw new InvalidOperationException("A foreign faucet picture function is already attached.");
            faucet.getItemSpriteModifierForItemFunc = callback;
        }

        internal bool Update(int nextLevel, Lamp nextLamp, bool show)
        {
            if (nextLevel == level && nextLamp == lamp && show == shown)
                return false;
            var next = new List<ItemSpriteModifier>();
            if (show)
            {
                var sprites = Load();
                foreach (var part in Layout)
                    if (part.Level <= nextLevel && sprites.TryGetValue(part.Picture, out var sprite))
                        Add(next, part, nextLamp, sprite);
            }
            ready = next;
            level = nextLevel;
            lamp = nextLamp;
            shown = show;
            Rebuilds++;
            return true;
        }

        private static Dictionary<string, Sprite> Load()
        {
            var sprites = new Dictionary<string, Sprite>();
            var missing = new HashSet<string>();
            foreach (var part in Layout)
            {
                if (sprites.ContainsKey(part.Picture) || missing.Contains(part.Picture + ".png"))
                    continue;
                try
                {
                    var sprite = Find(part.Picture);
                    if ((object)sprite != null)
                        sprites.Add(part.Picture, sprite);
                    else
                        missing.Add(part.Picture + ".png");
                }
                catch (Exception)
                {
                    missing.Add(part.Picture + ".png");
                }
            }
            if (missing.Count > 0)
                FaucetMod.Fault("missing faucet pictures", new InvalidOperationException(string.Join(", ", missing)));
            return sprites;
        }

        private static void Add(List<ItemSpriteModifier> list, FaucetAddon part, Lamp lamp, Sprite sprite)
        {
            try
            {
                var size = Size(sprite);
                if (!Fits(part, size.x, size.y))
                    throw new InvalidOperationException("Add-on would exceed the faucet's 160 x 80 picture.");
                Color colour = part.Picture == "rnk_faucet_lamp" ? Tint(lamp) : Color.white;
                // The game counts from the picture's top left with y upwards, so below the top is negative
                // (its own Recharger lamps use -8). The table counts down from the top, as a drawing does.
                list.Add(new ItemSpriteModifier(sprite, new Vector2(part.X, -part.Y), priority: part.Priority,
                    color: colour));
            }
            catch (Exception error)
            {
                FaucetMod.Fault("faucet add-on " + part.Picture, error);
            }
        }

        internal static Color Tint(Lamp lamp) => lamp == Lamp.Red ? new Color(1f, .15f, .1f)
            : lamp == Lamp.Amber ? new Color(1f, .65f, .1f)
            : lamp == Lamp.Green ? new Color(.15f, 1f, .2f) : new Color(.2f, .2f, .2f);

        internal List<ItemSpriteModifier> Read() => ready;

        internal void Refresh(int level, Lamp lamp, bool show)
        {
            if (!FaucetShapes.PictureFits())
                return;
            Attach();
            if (Update(level, lamp, show))
                Redraw(faucet);
        }

        internal void Detach()
        {
            if (FaucetShapes.PictureFits() && ReferenceEquals(faucet.getItemSpriteModifierForItemFunc, callback))
            {
                faucet.getItemSpriteModifierForItemFunc = null;
                Redraw(faucet);
            }
        }

        internal void Forget()
        {
            // The callback is a managed field; removing it needs no live sprite or element.
            if (FaucetShapes.PictureFits() && ReferenceEquals(faucet.getItemSpriteModifierForItemFunc, callback))
                faucet.getItemSpriteModifierForItemFunc = null;
            ready.Clear();
            level = -1;
            lamp = default;
            shown = false;
        }
    }
}

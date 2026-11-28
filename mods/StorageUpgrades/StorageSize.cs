using System;

namespace LocalMods
{
    // A value pair avoids temporary arrays while deciding targets and tooltip sizes.
    internal readonly struct StorageSize
    {
        internal readonly int Width, Height;
        internal bool Exists => Width > 0 && Height > 0;

        internal StorageSize(int width, int height)
        {
            Width = width;
            Height = height;
        }

        internal StorageSize AtLeast(StorageSize other)
            => new StorageSize(Math.Max(Width, other.Width), Math.Max(Height, other.Height));

        internal int[] ToArray() => Exists ? new[] { Width, Height } : null;

        internal static bool Valid(int[] size)
            => size != null && size.Length == 2 && size[0] > 0 && size[1] > 0;
    }
}

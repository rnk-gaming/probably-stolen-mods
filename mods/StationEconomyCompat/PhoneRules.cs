using System;

namespace StationEconomyCompat
{
    // Station Economy places its screen-wide phone from the full screen width. Above
    // 16:9 that puts it beside the game's centred picture, where it cannot be seen.
    internal static class Rules
    {
        // Station Economy lays out a 400-unit phone on a layer 1080 units high.
        // The game's centred 16:9 picture is 1920 units wide in that coordinate system.
        internal const float PictureWidth = 1920f, PhoneWidth = 400f, Margin = 10f;
        // Text laid out for Chinese is longer in English and cut with dots; let it shrink first.
        internal const int LeastShare = 50, MostShare = 100, DefaultShare = 65;

        internal static float Limit(float canvasWidth)
        {
            if (float.IsNaN(canvasWidth) || canvasWidth <= PictureWidth)
                return float.PositiveInfinity;
            return PictureWidth / 2f - PhoneWidth / 2f - Margin;
        }

        internal static float Smallest(float size, int sharePercent)
        {
            if (float.IsNaN(size) || float.IsInfinity(size) || size <= 0f)
                return size;
            int share = Math.Max(LeastShare, Math.Min(MostShare, sharePercent));
            return size * share / 100f;
        }

        internal static float Clamp(float x, float canvasWidth)
        {
            float limit = Limit(canvasWidth);
            if (float.IsPositiveInfinity(limit))
                return x;
            if (float.IsNaN(x))
                return 0f;
            return Math.Max(-limit, Math.Min(limit, x));
        }
    }
}

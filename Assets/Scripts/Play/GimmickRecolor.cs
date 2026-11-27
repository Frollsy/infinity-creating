using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Custom Gimmicks' deterministic replacement for the callback's shared irandom(255).
    /// Hash the callback source order so seek and replay return the same colour.
    /// </summary>
    public static class GimmickRecolor
    {
        public const int DefaultHue = 0;

        public static int HueAt(VsmTimeline timeline, double timeMs)
        {
            VsmEvent e = timeline?.LatestEventAt("recolor", timeMs);
            if (e == null) return DefaultHue;
            uint seed = unchecked((uint)e.Order * 65537u + 0x524543);
            return Math.Min(255, (int)Math.Floor(
                BackgroundParticleField.Hash(seed) * 256f));
        }

        public static Color TintColor(int hue)
            => Color.HSVToRGB(Mathf.Clamp(hue, 0, 255) / 255f, 1f, 1f, false);

        /// <summary>
        /// CPU reference for _filter_colourise. The shader applies the same duotone mapping to
        /// every source sample before the rest of the custom main post-process.
        /// </summary>
        public static Color Colorise(Color source, Color tint, float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            if (intensity <= 0f) return source;
            float tintLuma = Luma(tint);
            float sourceLuma = Luma(source);
            Color mapped;
            if (sourceLuma < tintLuma)
            {
                float amount = tintLuma > 0.00001f
                    ? sourceLuma / tintLuma : 0f;
                mapped = Color.Lerp(Color.black, tint, amount);
            }
            else if (sourceLuma < 1f)
            {
                float denominator = Mathf.Max(0.00001f, 1f - tintLuma);
                mapped = Color.Lerp(tint, Color.white,
                    (sourceLuma - tintLuma) / denominator);
            }
            else
            {
                mapped = Color.white;
            }
            mapped.a = source.a;
            return Color.Lerp(source, mapped, intensity);
        }

        static float Luma(Color color)
            => color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
    }
}

using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    public readonly struct GimmickColoriseState
    {
        public readonly bool Enabled;
        public readonly float Intensity;
        public readonly Color Tint;

        public GimmickColoriseState(bool enabled, float intensity, Color tint)
        {
            Enabled = enabled;
            Intensity = float.IsFinite(intensity) ? intensity : 0f;
            Tint = tint;
        }
    }

    /// <summary>
    /// Custom Gimmicks' independently configured tintLayer. Unlike fx_red, its color does not
    /// depend on recolor and its intensity is intentionally allowed outside 0..1.
    /// </summary>
    public static class GimmickColorise
    {
        public const int DefaultRgb = 16777215;
        public const float DefaultAlpha = 1f;
        public const float DefaultIntensity = 0f;

        public static GimmickColoriseState Sample(
            VsmTimeline timeline, double timeMs, ModValueStore store = null)
        {
            if (timeline == null) return default;
            int rgb = (int)Math.Round(ModRead.At(store, timeline,
                "fx_colorise_col_rgb", timeMs, DefaultRgb));
            float alpha = (float)ModRead.At(store, timeline,
                "fx_colorise_col_alpha", timeMs, DefaultAlpha);
            float intensity = (float)ModRead.At(store, timeline,
                "fx_colorise_intensity", timeMs, DefaultIntensity);
            return new GimmickColoriseState(
                float.IsFinite(intensity) && Math.Abs(intensity) > 0.000001f,
                intensity, TintColor(rgb, alpha));
        }

        public static Color TintColor(int rgb, float alpha)
        {
            rgb = Math.Clamp(rgb, 0, DefaultRgb);
            return new Color(
                ((rgb >> 16) & 0xff) / 255f,
                ((rgb >> 8) & 0xff) / 255f,
                (rgb & 0xff) / 255f,
                Mathf.Clamp01(alpha));
        }

        /// <summary>
        /// CPU equivalent of _filter_colourise_shader. The original shader deliberately keeps
        /// source alpha, so g_TintCol.a is exposed but does not alter the composited alpha.
        /// </summary>
        public static Color Apply(Color source, Color tint, float intensity)
        {
            if (!float.IsFinite(intensity) || Math.Abs(intensity) <= 0.000001f)
                return source;
            float tintLuma = Luma(tint);
            float sourceLuma = Luma(source);
            Color mapped;
            if (sourceLuma < tintLuma)
            {
                float amount = tintLuma > 0.00001f
                    ? sourceLuma / tintLuma : 0f;
                mapped = Color.Lerp(Color.black, tint, Mathf.Clamp01(amount));
            }
            else if (sourceLuma < 1f)
            {
                float denominator = Mathf.Max(0.00001f, 1f - tintLuma);
                mapped = Color.Lerp(tint, Color.white,
                    Mathf.Clamp01((sourceLuma - tintLuma) / denominator));
            }
            else
            {
                mapped = Color.white;
            }
            mapped.a = source.a;
            return new Color(
                source.r + (mapped.r - source.r) * intensity,
                source.g + (mapped.g - source.g) * intensity,
                source.b + (mapped.b - source.b) * intensity,
                source.a);
        }

        static float Luma(Color color)
            => color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
    }
}

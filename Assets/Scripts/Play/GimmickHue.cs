using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    public readonly struct GimmickHueState
    {
        public readonly bool Enabled;
        public readonly float HueShift;
        public readonly float Saturation;

        public GimmickHueState(bool enabled, float hueShift, float saturation)
        {
            Enabled = enabled;
            HueShift = hueShift;
            Saturation = saturation;
        }
    }

    /// <summary>
    /// Xor's Filters "Hue & Saturation" shader used by Custom Gimmicks' FX_hue layer.
    /// HueShift is a fraction of one full turn; saturation is intentionally unclamped.
    /// </summary>
    public static class GimmickHue
    {
        public const float DefaultHueShift = 0f;
        public const float DefaultSaturation = 1f;
        public const float Tau = 6.283185f;

        public static GimmickHueState Sample(VsmTimeline timeline, double timeMs,
            ModValueStore store = null)
        {
            if (timeline == null) return default;
            float hue = (float)ModRead.At(store, timeline,
                "fx_hue_hue", timeMs, DefaultHueShift);
            float saturation = (float)ModRead.At(store, timeline,
                "fx_hue_saturation", timeMs, DefaultSaturation);
            if (!float.IsFinite(hue)) hue = DefaultHueShift;
            if (!float.IsFinite(saturation)) saturation = DefaultSaturation;
            bool enabled = Mathf.Abs(hue) > 0.000001f
                || Mathf.Abs(saturation - 1f) > 0.000001f;
            return new GimmickHueState(enabled, hue, saturation);
        }

        public static Color Apply(Color source, float hueShift, float saturation)
        {
            float y = source.r * 0.299f
                + source.g * 0.587f + source.b * 0.114f;
            float i = source.r * 0.596f
                - source.g * 0.275f - source.b * 0.321f;
            float q = source.r * 0.212f
                - source.g * 0.523f + source.b * 0.311f;

            float angle = hueShift * Tau;
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            float rotatedI = (i * cosine - q * sine) * saturation;
            float rotatedQ = (i * sine + q * cosine) * saturation;

            return new Color(
                y + 0.956f * rotatedI + 0.621f * rotatedQ,
                y - 0.272f * rotatedI - 0.647f * rotatedQ,
                y - 1.107f * rotatedI + 1.704f * rotatedQ,
                source.a);
        }
    }
}

using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Constants from obj_optimized_glow_141. The original renders five progressively larger
    /// disk blurs and combines them with the framebuffer using bm_max.
    /// </summary>
    public static class GimmickGlow
    {
        public const int PassCount = 5;
        public const int Samples = 36;
        public const float ReferenceWidth = 320f;
        public const int SurfaceWidth = 320;
        public const int SurfaceHeight = 180;
        public const double UpdateIntervalMs = 1000.0 / 60.0;
        public const float CompositeExponent = 0.68f;
        public const float CompositeGain = 1.20f;
        public const float CompositeThreshold = 0.012f;
        public const float CompositeStrength = 0.90f;
        public const float IntensityExponent = 0.55f;
        const float IntensityEpsilon = 0.0001f;

        public static float Radius(int pass)
        {
            switch (pass)
            {
                case 0: return 2.6905670699651423f;
                case 1: return -7.239151157980811f;
                case 2: return 19.477421720163196f;
                case 3: return -52.40530948809492f;
                case 4: return 141f;
                default: throw new ArgumentOutOfRangeException(nameof(pass));
            }
        }

        public static float SampleIntensity(VsmTimeline timeline, double timeMs,
            ModValueStore store = null)
            => (float)ModRead.At(store, timeline, "fx_glow", timeMs, 0.0);

        public static bool IsVisible(float intensity)
            => Math.Abs(intensity) > IntensityEpsilon;

        /// <summary>
        /// Low chart values are common (0.1 and 0.2), so a linear multiplier made them nearly
        /// invisible. This curve keeps zero off and reaches the same ceiling at one.
        /// </summary>
        public static float ResponseIntensity(float intensity)
        {
            intensity = Math.Clamp(intensity, 0f, 1f);
            return (float)Math.Pow(intensity, IntensityExponent);
        }

        /// <summary>
        /// The widest two passes carry the whole-screen average. Keeping them low preserves
        /// silhouettes and text while the three local passes still produce a strong halo.
        /// </summary>
        public static float PassWeight(int pass)
        {
            switch (pass)
            {
                case 0: return 1.00f;
                case 1: return 0.92f;
                case 2: return 0.72f;
                case 3: return 0.38f;
                case 4: return 0.18f;
                default: throw new ArgumentOutOfRangeException(nameof(pass));
            }
        }

        /// <summary>
        /// Soft response for the already blurred passes. The sub-linear curve lifts the dim
        /// spill that makes the original glow read clearly, while the gain lets bright cores
        /// bloom toward the tint without lifting black pixels.
        /// </summary>
        public static float LiftLuma(float luma)
        {
            luma = Math.Clamp(luma, 0f, 1f);
            float aboveFloor = Math.Max(0f, luma - CompositeThreshold)
                / (1f - CompositeThreshold);
            return Math.Clamp(
                (float)Math.Pow(aboveFloor, CompositeExponent) * CompositeGain,
                0f, 1f);
        }

        public static float LumaScale(float luma)
        {
            luma = Math.Clamp(luma, 0f, 1f);
            return luma <= IntensityEpsilon ? 0f : LiftLuma(luma) / luma;
        }

        /// <summary>Screen keeps the sharp source beneath the halo instead of replacing it.</summary>
        public static float ScreenComposite(float source, float glow)
        {
            source = Math.Clamp(source, 0f, 1f);
            glow = Math.Clamp(glow * CompositeStrength, 0f, 1f);
            return 1f - (1f - source) * (1f - glow);
        }

        public static bool ShouldUpdate(double previousTimeMs, double currentTimeMs,
            float previousIntensity, float currentIntensity)
        {
            if (double.IsNegativeInfinity(previousTimeMs)) return true;
            return Math.Abs(currentTimeMs - previousTimeMs) >= UpdateIntervalMs
                || Math.Abs(currentIntensity - previousIntensity) > IntensityEpsilon;
        }
    }
}

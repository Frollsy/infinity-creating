using System;

namespace InfinityCreating.Play
{
    public static class DistortedFateGimmick
    {
        public const int DefaultColor = 16777215;
        public const double SideBurstSeconds = 0.75;

        public static float SideLineX(double value, bool right)
        {
            float amount = Math.Clamp((float)value, 0f, 1f);
            return right ? 320f - amount * 114f : -1f + amount * 114f;
        }

        public static bool GridBounds(double topValue, double bottomValue,
            out float top, out float bottom)
        {
            top = (float)Math.Clamp(double.IsFinite(topValue) ? topValue : 0.0,
                0.0, 180.0);
            bottom = (float)Math.Clamp(double.IsFinite(bottomValue) ? bottomValue : 0.0,
                0.0, 180.0);
            return bottom > top + 0.001f;
        }

        public static float SideBurstProgress(double ageMs)
        {
            if (!double.IsFinite(ageMs) || ageMs <= 0) return 0f;
            if (ageMs >= SideBurstSeconds * 1000.0) return 1f;
            return (float)ModEasing.Eval("outCirc", ageMs / (SideBurstSeconds * 1000.0));
        }

        public static float SideBurstX(bool right, double ageMs)
        {
            float p = SideBurstProgress(ageMs);
            return right ? 319f + (229f - 319f) * p : 90f * p;
        }

        public static float SideBurstAlpha(double ageMs)
            => 1f - SideBurstProgress(ageMs);
    }
}
